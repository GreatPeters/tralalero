using UnityEngine;

namespace IndianOceanAssets.ShooterSurvival
{
    public class WeaponScript : MonoBehaviour
    {
        private const string PlayerDefaultAttVariableKey = "playerDefaultAtt";
        private const string VisiblePlayerVisualName = "Original";
        private const string VisiblePlayerMouthName = "headend";
        private const string VisiblePlayerMuzzleName = "ProjectileMuzzle";
        private const float VisiblePlayerMuzzleForwardOffset = 0.35f;
        public BulletKind bulletKind;

        [Header("Runtime")]
        [SerializeField] public float damage;                   // Weapon damage value
        [SerializeField] public float fireRate;                 // Weapon fire rate
        public int bulletCount = 1;
        public float originalFireRate;            // Original fire rate value, used for buffs
        //public float origi

        [Header("Dependancies")]
        [SerializeField] private WeaponSO weaponSO;             //Weapon's ScriptableObject for weapon stats

        [Tooltip("Assign only one transform if you intend to fire a single bullet at a time")]
        [SerializeField] private Transform[] bulletPositions;           // Position from where the bullet will be shot

        private AudioSource audioSource;
        private Rigidbody weaponRB;
        private PlayerScript playerScript;
        private BulletPooler bulletPooler;
        private float previousFireRate;                         // To track if the fire rate has changed
        private Animator parentAnimator;
        private bool isShooting = true;
        private ExtraHelpBuffScript extraHelpBuffScript;
        private bool subscribedToStats;
        private Transform playerProjectileMuzzle;
        private Transform visiblePlayerMouth;
        private readonly WeaponFireCooldown playerShotCooldown = new();
        private float runAttackFlat, runAttackPercent;
        public float PureAttack => GetBaseDamage() + (UpgradeStatManager.S?.GetFlatStat(UpgradeStatManager.UpgradeType.ATT) ?? 0f)
            + runAttackFlat;
        public float PermanentAttackPercent => UpgradeStatManager.S?.PlayerAttackPercent ?? 0f;

        public float ResolvedPlayerAttack(bool includeRunBoosts)
        {
            float temporary = includeRunBoosts && playerScript != null
                ? playerScript.WeaponMode.ActiveBoostPercent + (Chapter45ResponseRewards.CurrentDamageMultiplier(playerScript) - 1f) * 100f
                : 0f;
            return DeviceCheatSession.ResolveAttack(CombineAttack(PureAttack, PermanentAttackPercent + runAttackPercent, temporary));
        }

        public static float CombineAttack(float pure, float percent, float temporaryPercent)
            => Mathf.Max(0, pure * (1f + (percent + temporaryPercent) / 100f));

        public void AddRunAttack(float value, bool isPercent)
        {
            if (isPercent) runAttackPercent += value; else runAttackFlat += value;
            damage = CombineAttack(PureAttack, PermanentAttackPercent + runAttackPercent, 0f);
        }

        public bool UsesPlayerWeaponMode => bulletKind == BulletKind.Water && playerScript != null && extraHelpBuffScript == null;
        public float EffectiveFireRate => fireRate * (UsesPlayerWeaponMode ? playerScript.WeaponMode.FireRateMultiplier : 1f);
        public float ProjectileRangeMultiplier => UsesPlayerWeaponMode ? playerScript.WeaponMode.RangeMultiplier : 1f;

        // Firing and purchases share the same usable contiguous authored muzzle range.
        public int ProjectileCapacity
        {
            get
            {
                if (bulletPositions == null) return 0;
                int count = 0;
                while (count < bulletPositions.Length && bulletPositions[count] != null) count++;
                return count;
            }
        }

        public int TotalProjectilesSpawned { get; private set; }
        public Vector3 LastProjectileSpawnPosition { get; private set; }
        public Vector3 LastVisibleMouthPositionAtSpawn { get; private set; }


        private void Awake()
        {
            playerScript = GetComponentInParent<PlayerScript>();
            extraHelpBuffScript = GetComponentInParent<ExtraHelpBuffScript>();
            CacheVisiblePlayerMuzzle();
            audioSource = GetComponent<AudioSource>();
            damage = GetBaseDamage();                                        // Set damage from config or weapon SO
            fireRate = GetBaseFireRate();
            bulletCount = GetBaseBulletCount();

            weaponRB = GetComponent<Rigidbody>();
            weaponRB.useGravity = false;

            originalFireRate = fireRate;
            ApplyUpgradeStats();
        }

        void OnEnable()
        {
            SubscribeToStatChanges();

            if (bulletKind == BulletKind.Water)
            {
                RestartShooting();
            }
            else if (bulletKind == BulletKind.Bomb)
            {
                Invoke("RestartShooting", 1f);
            }

            parentAnimator = GetComponentInParent<Animator>();
            ApplyUpgradeStats();
        }

        private void OnDisable()
        {
            CancelInvoke("ShootBullet");

            UnsubscribeFromStatChanges();
        }


        private void Start()
        {
            SubscribeToStatChanges();
            bulletPooler = FindFirstObjectByType<BulletPooler>().GetComponent<BulletPooler>();
            previousFireRate = fireRate;                            // Store the initial fire rate
        }


        private void FixedUpdate()
        {
            SubscribeToStatChanges();

            if (!UsesPlayerWeaponMode && fireRate != previousFireRate)
            {
                RestartShooting();                      // Restart shooting with the new fire rate
                previousFireRate = fireRate;
            }

            if (weaponRB != null)
            {
                bool isDead = false;

                if (playerScript != null)
                {
                    isDead = playerScript.currentHealth == 0;                   // Check if the player is dead
                }
                else if (extraHelpBuffScript != null)
                {
                    isDead = extraHelpBuffScript.currentHealth <= 0;            // Check if the Extra Help Buff is dead
                }

                if (isDead)
                {
                    isShooting = false;                                         // Stop shooting if dead
                    CancelInvoke("ShootBullet");

                    // weaponRB.useGravity = true;
                    // weaponRB.isKinematic = false;
                }

                //Debug.Log(isDead);
            }

            if (UsesPlayerWeaponMode && CanAdvancePlayerShotClock() &&
                playerShotCooldown.Advance(Time.fixedDeltaTime, EffectiveFireRate))
                ShootBullet();
        }

        private bool CanAdvancePlayerShotClock()
        {
            return isShooting && TimeManager.isGameRunning && TimeManager.timeFactor > 0f &&
                gameObject.activeInHierarchy && playerScript.canShoot &&
                Chapter45Director.For(playerScript)?.IsTransferring != true;
        }


        // Restart shooting by canceling previous invocations and setting up a new interval.
        private void RestartShooting()
        {
            CancelInvoke("ShootBullet");

            if (UsesPlayerWeaponMode)
            {
                playerShotCooldown.Reset();
                return;
            }

            if (fireRate > 0)
            {
                float shootInterval = 1f / fireRate;                  // Calculate the time interval between shots
                InvokeRepeating("ShootBullet", 0f, shootInterval);
            }
        }

        // Hnadle Bullet shooting
        private void ShootBullet()
        {
            //Debug.Log(isShooting + " isShooting");
            //Debug.Log(TimeManager.isGameRunning + " TimeManager.isGameRunning");

            if (isShooting && TimeManager.isGameRunning && TimeManager.timeFactor > 0f && gameObject.activeInHierarchy)
            {
                if (extraHelpBuffScript != null && extraHelpBuffScript.helpType == HelpType.Boombardino)
                    damage = extraHelpBuffScript.ResolveProjectileDamage();
                if (playerScript != null && !playerScript.canShoot) return;
                var liftOwner = playerScript != null ? playerScript : extraHelpBuffScript != null ? extraHelpBuffScript.Owner : null;
                if (Chapter45Director.For(liftOwner)?.IsTransferring == true) return;

                int count = Mathf.Min(bulletCount, ProjectileCapacity);
                bool playerVolley = playerScript != null && extraHelpBuffScript == null;
                if (playerVolley && playerScript.currentHealth <= 0f) return;
                bool launched = false;
                float equipmentAttack = playerVolley ? playerScript.EquipmentShotAttackMultiplier : 1f;
                float volleyDamage = playerVolley ? ResolvedPlayerAttack(true) : damage;
                for (int i = 0; i < count; i++)
                {
                    Transform bulletPos = bulletPositions[i];
                    if (!TryResolveProjectileAim(bulletPos, out Vector3 spawnPosition, out Vector3 direction)) continue;
                    var aimOwner = playerScript != null ? playerScript : extraHelpBuffScript != null ? extraHelpBuffScript.Owner : null;
                    parentAnimator.SetTrigger("WeaponShoot");

                    // 종류 지정 꺼내기 (새 API)
                    GameObject bullet = bulletPooler.Get(bulletKind, transform);
                    if (bullet != null)
                    {
                        GameAudioService.PlayAt(bulletKind == BulletKind.Bomb ? GameSound.Missile : GameSound.Shot, spawnPosition);
                        LastProjectileSpawnPosition = spawnPosition;
                        LastVisibleMouthPositionAtSpawn = visiblePlayerMouth != null
                            ? visiblePlayerMouth.position
                            : Vector3.positiveInfinity;
                        bullet.transform.parent = null;
                        bullet.transform.position = spawnPosition;
                        bullet.transform.rotation = BuildProjectileRotation(direction);
                        var projectile=bulletPooler.Projectile(bullet);
                        projectile.SetDirection(direction, aimOwner,
                                volleyDamage,
                                playerScript != null && extraHelpBuffScript == null,
                                ProjectileRangeMultiplier);
                        projectile.ProjectileKind = bulletKind;
                        // Holdout uses a high quarter view; enlarge and trail shots so the player sees them.
                        ProjectileEmphasis.Apply(bullet, aimOwner != null && aimOwner.HoldoutAim != null);
                        float growthScale = bulletKind == BulletKind.Water && playerScript != null && extraHelpBuffScript == null
                            ? playerScript.CombatGrowth.ProjectileScale : 1f;
                        ProjectileVisualGrowth.Apply(bullet, growthScale);
                        ProjectileDirectHitGrowth.Apply(bullet, growthScale);
                        TotalProjectilesSpawned++; // Count a successfully initialized shot, not just a rental.
                        launched = true;
                    }
                }
                if (launched && playerVolley && equipmentAttack > 1f) playerScript.SpendEquipmentShotHealth();
            }
        }

        // Query the live shot calculation, not the previous shot or the player's travel heading.
        public bool TryGetPrimaryShotDirection(out Vector3 direction)
        {
            direction = transform.forward;
            return playerScript != null && extraHelpBuffScript == null && ProjectileCapacity > 0 &&
                TryResolveProjectileAim(bulletPositions[0], out _, out direction);
        }

        private bool TryResolveProjectileAim(Transform authoredMuzzle, out Vector3 spawnPosition, out Vector3 direction)
        {
            if (extraHelpBuffScript != null && extraHelpBuffScript.helpType == HelpType.Boombardino)
            {
                // Align before reading the muzzle position, including shots between Update/LateUpdate.
                bool hasAim = extraHelpBuffScript.TryAlignWithOwnerAim(out direction);
                spawnPosition = ResolveProjectileSpawnPosition(authoredMuzzle);
                return hasAim;
            }

            spawnPosition = ResolveProjectileSpawnPosition(authoredMuzzle);
            direction = authoredMuzzle.up.normalized;
            var aimOwner = playerScript != null ? playerScript : extraHelpBuffScript != null ? extraHelpBuffScript.Owner : null;
            if (aimOwner != null && aimOwner.HasStationaryAim)
                return aimOwner.TryStationaryAim(spawnPosition, out direction);
            if (Chapter45Director.For(aimOwner) is Chapter45Director chapterAim)
                direction = chapterAim.AimAtRoleHeight(spawnPosition, direction);
            return true;
        }

        private Vector3 ResolveProjectileSpawnPosition(Transform authoredMuzzle)
        {
            if (authoredMuzzle == null)
                return transform.position;

            if (playerScript == null || extraHelpBuffScript != null)
                return authoredMuzzle.position;

            if (playerProjectileMuzzle == null)
                CacheVisiblePlayerMuzzle();

            if (playerProjectileMuzzle != null)
                return playerProjectileMuzzle.position;

            if (visiblePlayerMouth != null)
            {
                return visiblePlayerMouth.position +
                    playerScript.transform.forward.normalized *
                    VisiblePlayerMuzzleForwardOffset;
            }

            return authoredMuzzle.position;
        }

        private void CacheVisiblePlayerMuzzle()
        {
            if (playerScript == null || extraHelpBuffScript != null)
                return;

            Transform visibleVisual = null;
            foreach (Transform child in playerScript.transform)
            {
                if (child.name != VisiblePlayerVisualName)
                    continue;

                visibleVisual = child;
                break;
            }

            if (visibleVisual == null)
                return;

            foreach (Transform candidate in visibleVisual.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name == VisiblePlayerMouthName)
                    visiblePlayerMouth = candidate;
                else if (candidate.name == VisiblePlayerMuzzleName)
                    playerProjectileMuzzle = candidate;
            }
        }

        private static Quaternion BuildProjectileRotation(Vector3 direction)
        {
            return Quaternion.LookRotation(direction, Vector3.up);
        }

        // 발사 로직 초기화
        public void ResetShooting()
        {
            isShooting = true;
            CancelInvoke(nameof(ShootBullet));
            RestartShooting();
        }

        // Destory weapon if on ground with delay
        private void OnCollisionEnter(Collision other)
        {
            // if (other.gameObject.CompareTag("GroundTag"))
            // {
            //     Destroy(weaponRB, 2f);
            // }
        }

        //스탯 초기화
        public void ResetStatBonus()
        {
            runAttackFlat = runAttackPercent = 0f;
            // 스탯 원복
            damage = GetBaseDamage();
            fireRate = GetBaseFireRate();
            bulletCount = GetBaseBulletCount();
            ApplyUpgradeStats();
        }

        private void ApplyUpgradeStats()
        {
            if (UpgradeStatManager.S == null) return;

            damage = playerScript != null && extraHelpBuffScript == null
                ? CombineAttack(PureAttack, PermanentAttackPercent + runAttackPercent, 0f)
                : UpgradeStatManager.S.ApplyToBase(UpgradeStatManager.UpgradeType.ATT, GetBaseDamage());
            fireRate = UpgradeStatManager.S.ApplyToBase(
                UpgradeStatManager.UpgradeType.ATT_SPEED,
                GetBaseFireRate());
        }

        public void LogDamageBreakdown(string context = "GameStart")
        {
            float weaponSoBaseDamage = weaponSO != null ? weaponSO.weaponDamage : 0f;
            bool usesEnvironmentOverride = playerScript != null
                && extraHelpBuffScript == null
                && playerScript.UseExcelCharacterDefaults
                && EnvironmentVariableTables.TryGetFloat(PlayerDefaultAttVariableKey, out var attackValue)
                && attackValue > 0f;

            float originalDamage = GetBaseDamage();
            float flatBonus = UpgradeStatManager.S != null
                ? UpgradeStatManager.S.GetFlatStat(UpgradeStatManager.UpgradeType.ATT)
                : 0f;
            float percentBonus = UpgradeStatManager.S != null
                ? UpgradeStatManager.S.GetPercentStat(UpgradeStatManager.UpgradeType.ATT)
                : 0f;
            float finalDamage = playerScript != null && extraHelpBuffScript == null
                ? ResolvedPlayerAttack(false) : originalDamage * (1f + percentBonus / 100f) + flatBonus;

            Debug.Log(
                $"[DamageDebug:{context}] weapon={name}, source={(usesEnvironmentOverride ? "EnvOverride" : "WeaponSO")}, " +
                $"weaponSOBase={weaponSoBaseDamage}, originalDamage={originalDamage}, additionalDamage={flatBonus}, " +
                $"bonusPercent={percentBonus}%, finalDamage={finalDamage}, runtimeDamageField={damage}");
        }

        private float GetBaseDamage()
        {
            if (playerScript != null && extraHelpBuffScript == null)
                return playerScript.DefaultAttackDamage;

            return weaponSO != null ? weaponSO.weaponDamage : 0f;
        }

        private float GetBaseFireRate()
        {
            if (playerScript != null && extraHelpBuffScript == null)
                return playerScript.DefaultFireRate;

            return weaponSO != null ? weaponSO.weaponFireRate : 0f;
        }

        private int GetBaseBulletCount()
        {
            return playerScript != null && extraHelpBuffScript == null
                ? Mathf.Max(1, playerScript.DefaultProjectileCount)
                : 1;
        }

        private void SubscribeToStatChanges()
        {
            if (subscribedToStats || UpgradeStatManager.S == null)
                return;

            UpgradeStatManager.S.StatsChanged += ApplyUpgradeStats;
            subscribedToStats = true;
        }

        private void UnsubscribeFromStatChanges()
        {
            if (!subscribedToStats || UpgradeStatManager.S == null)
                return;

            UpgradeStatManager.S.StatsChanged -= ApplyUpgradeStats;
            subscribedToStats = false;
        }


    }
}
