using System.Collections;
using TMPro;
using UnityEngine;

namespace IndianOceanAssets.ShooterSurvival
{
    [DisallowMultipleComponent]
    public sealed class EnemyScript_space : MonoBehaviour
    {
        private const float DirectionEpsilonSqr = 0.000001f;
        private static readonly Vector3 DroppedBonusAltarScale = Vector3.one * 3f;
        private static readonly Quaternion DroppedBonusAltarRotation = Quaternion.Euler(0f, 180f, 0f);

        [Header("Noryangjin Enemy")]
        [SerializeField] private EnemySO enemyData;
        [SerializeField] private GameObject bonusWall;
        [SerializeField] private bool dropBonusAltar = true;
        [SerializeField] private int placementCoinReward = -1;
        public void ConfigureRewards(bool dropAltar, int coins = -1)
        {
            dropBonusAltar=dropAltar;placementCoinReward=coins;
        }

        [Header("Throw (Optional)")]
        [SerializeField] private Transform heldProjectile;
        [SerializeField] private Transform throwPoint;
        [SerializeField] private bool hideHeldProjectile;
        [SerializeField, Min(0f)] private float throwRange = 7f;
        [SerializeField, Min(0f)] private float throwSpeed = 12f;
        [SerializeField, Min(0f)] private float throwReleaseDelay = 2f;
        [SerializeField] private bool stationaryThrow;
        [SerializeField, Min(.1f)] private float throwApproachSeconds = 5f;
        private readonly System.Collections.Generic.List<GameObject> launchedProjectiles = new();
        public bool StationaryThrow => stationaryThrow;
        public Vector3 AuthoredThrowDirection => Vector3.ProjectOnPlane(-transform.forward, Vector3.up).normalized;

        private float _health;
        private float authoredDamage, authoredHealth;
        public float CurrentHealth => _health;
        public float MaximumHealth { get; private set; }
        public EnemyTier Tier => enemyTier;
        private bool contactConsumed;
        public bool IsDead => isDead;
        public float AttackDamage => _damage;
        private float _damage;
        private bool isDead;
        private bool hasThrown;
        private bool projectileReleased;
        private bool UsesCrateMotion => cratePose != null && cratePose.ControlsAlivePose;
        private bool rewardPlayerScore;
        private EnemyTier enemyTier;

        private Transform hitPosition;
        private PlayerScript playerScript;
        private Animator enemyAnimator;
        private EnemyEventController eventController;
        private BossCombatant boss;
        private FatManCratePose cratePose;
        private AudioSource audioSource;
        private TextMeshProUGUI healthText;
        private UnityEngine.UI.Image healthBacking;
        private string lastDisplayedHp;
        private Canvas healthCanvas;
        private HighwayVehicleEnemy vehicleLabelOwner;
        private bool healthTextPending;

        private Transform projectileParent;
        private Vector3 projectileLocalPosition;
        private Quaternion projectileLocalRotation;
        private Vector3 projectileLocalScale;

        private void Awake()
        {
            hitPosition = transform.Find("Walker-HitPos");
            if (hitPosition == null && transform.childCount > 1)
                hitPosition = transform.GetChild(1);
            playerScript = FindFirstObjectByType<PlayerScript>();

            audioSource = GetComponent<AudioSource>();
            enemyAnimator = GetComponentInChildren<Animator>();
            eventController = GetComponent<EnemyEventController>();
            boss = GetComponent<BossCombatant>();
            cratePose = GetComponent<FatManCratePose>();
            healthText = GetComponentInChildren<TextMeshProUGUI>(true);
            if (healthText != null)
            {
                healthCanvas = healthText.GetComponentInParent<Canvas>(true);
                vehicleLabelOwner = GetComponent<HighwayVehicleEnemy>();
                var backing = new GameObject("Health contrast", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                backing.transform.SetParent(healthText.transform.parent, false);
                backing.transform.SetSiblingIndex(healthText.transform.GetSiblingIndex());
                healthBacking = backing.GetComponent<UnityEngine.UI.Image>();
                healthBacking.sprite = HarborSettingsStyle.Rounded;
                healthBacking.type = UnityEngine.UI.Image.Type.Sliced;
                healthBacking.color = new Color(.025f, .045f, .08f, .64f);
                healthBacking.raycastTarget = false;
                EnemyHealthReadoutLayout.Register(this, healthText, healthBacking, playerScript);
            }
            if (Application.isPlaying && enemyData != null)
                EnemyHitEffectPool.Prewarm(enemyData.enemyHitVFX);

            if (heldProjectile == null)
                return;

            projectileParent = heldProjectile.parent;
            projectileLocalPosition = heldProjectile.localPosition;
            projectileLocalRotation = heldProjectile.localRotation;
            projectileLocalScale = heldProjectile.localScale;
        }

        private void OnEnable()
        {
            isDead = false;
            contactConsumed = false;
            hasThrown = false;
            rewardPlayerScore = true;

            if (enemyAnimator != null)
            {
                enemyAnimator.Rebind();
                enemyAnimator.Update(0f);
                eventController?.SnapToRouteDirection();
            }

            Collider enemyCollider = GetComponent<Collider>();
            if (enemyCollider != null)
                enemyCollider.enabled = true;

            if (healthText != null)
            {
                healthText.enabled = true;
                lastDisplayedHp = null;
                RefreshHealthText();
                EnemyHealthReadoutLayout.Invalidate();
            }

            ResetHeldProjectile();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            // Fired projectiles belong to the run and must survive the shooter's death.
        }

        private void Update()
        {
            if (!TimeManager.isGameRunning ||
                isDead)
                return;

            if (stationaryThrow)
            {
                if (CanBeginThrow() && IsInApproachWindow())
                {
                    if (eventController != null && eventController.RuntimeState == EnemyEventRuntimeState.Waiting)
                        eventController.ActivateFromSpot();
                    else BeginThrow();
                }
                return;
            }
            if (eventController != null)
                return;

            if (hasThrown || heldProjectile == null || playerScript == null)
                return;

            Vector3 releasePosition = throwPoint != null
                ? throwPoint.position
                : transform.position;
            float throwRangeSqr = throwRange * throwRange;
            if ((releasePosition - playerScript.transform.position).sqrMagnitude <= throwRangeSqr)
                BeginThrow();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isDead)
                return;

            var contactPlayer = other.GetComponentInParent<PlayerScript>();
            if (contactPlayer != null && other.GetComponentInParent<ExtraHelpBuffScript>() == null)
            {
                if (contactPlayer == playerScript && other.GetComponentInParent<WeaponScript>() == null &&
                    (!TryGetComponent<DockForemanEncounter>(out var dock) || dock.IncludesBossLane(contactPlayer.transform.position)))
                    ResolvePlayerContact();
                return;
            }

            if (other.CompareTag("ExtraHelpTag"))
            {
                ResolveExtraHelpContact(other);
                return;
            }

            if (other.CompareTag("BulletTag"))
            {
                ReceiveBulletDamage(other.GetComponentInParent<BulletScript>() ?? other.GetComponentInChildren<BulletScript>());
                return;
            }

            if (other.CompareTag("DestroyerTag"))
                EnemyDeath();
        }

        private void OnCollisionEnter(Collision collision) => OnTriggerEnter(collision.collider);

        public void RetireAfterUnrewardedContact()
        {
            rewardPlayerScore = false;
            ConfigureRewards(false, 0);
            EnemyDeath();
        }

        // Essential proposal 2: a row of enemies cannot be slipped through. EnemyRowGate calls this when
        // the shark crosses an untouched row, using the same contact exchange as a physical collision.
        public bool ForceRowContact(PlayerScript player)
        {
            if (isDead || player == null || playerScript != player || player.currentHealth <= 0) return false;
            ResolvePlayerContact();
            return true;
        }

        private void ResolvePlayerContact()
        {
            if(playerScript==null||playerScript.currentHealth<=0||_health<=0||contactConsumed)return;
            if(Application.isPlaying && (!TimeManager.isGameRunning || GameSpeed.ModalPaused))return;
            if (!Chapter45Director.CanActorContact(playerScript, transform)) return;
            var auction = GetComponentInParent<NoryangjinAuctionHoldout>();
            if (auction != null && auction.ResolveContact(this, playerScript)) return;
            if (TryGetComponent<Chapter45AudienceContact>(out var audience) && audience.Contact(playerScript)) return;
            if (TryGetComponent<Chapter45RoleAction>(out var mallRole) && mallRole.ContactPlayer(playerScript)) return;
            bool isVehicle = TryGetComponent<HighwayVehicleEnemy>(out var vehicle);
            if (isVehicle && vehicle.FastContact) rewardPlayerScore = false;
            if (isVehicle && vehicle.ResolveFastContact(playerScript)) return;
            if(TryGetComponent<HighwayEncounterMember>(out var member)&&!member.AcceptPhysicalContact(this))return;
            contactConsumed = true; // one HP exchange per combat life, shared by physics and row gate
            rewardPlayerScore = false;

            if (playerScript.currentHealth > _health)
            {
                playerScript.ApplyDamage(_health,PlayerDamageCause.EnemyContact);
                _health = 0f;
                RefreshHealthText();
                EnemyDeath();
                return;
            }

            float playerHealth = playerScript.currentHealth;
            // Preserve the full incoming health of this boss and vehicles for protection rules.
            float incomingHealth = _health;
            if (!isVehicle) _health -= playerHealth;
            float applied = playerScript.ApplyDamage(isVehicle || TryGetComponent<DockForemanEncounter>(out _)
                ? incomingHealth : playerHealth, PlayerDamageCause.EnemyContact);
            if (isVehicle) _health -= applied;
            if (vehicle != null && applied <= 0 && playerScript.currentHealth > 0) _health = 0;
            RefreshHealthText();
            if (_health <= 0f) EnemyDeath();
        }

        private void ResolveExtraHelpContact(Collider other)
        {
            ExtraHelpBuffScript extraHelp = other.GetComponentInParent<ExtraHelpBuffScript>();
            TryResolveHelperContact(extraHelp);
        }

        // Both physics callbacks and the helper's swept movement use this one transaction.
        public bool TryResolveHelperContact(ExtraHelpBuffScript extraHelp)
        {
            if (isDead || _health <= 0f || extraHelp == null ||
                !extraHelp.CanReceiveContact)
                return false;
            if (!Chapter45Director.CanHelperContact(extraHelp, transform)) return false;
            rewardPlayerScore = false;
            ExchangeContactHealth(ref _health, ref extraHelp.currentHealth);
            RefreshHealthText();
            if (_health <= 0f) CompleteDeath(true);
            return true;
        }

        public static void ExchangeContactHealth(ref float enemyHealth, ref float helperHealth)
        {
            float enemyBefore = Mathf.Max(0f, enemyHealth);
            float helperBefore = Mathf.Max(0f, helperHealth);
            enemyHealth = Mathf.Max(0f, enemyBefore - helperBefore);
            helperHealth = Mathf.Max(0f, helperBefore - enemyBefore);
        }

        // Shared with the initial/resumed Chapter45 overlap check; ordinary
        // trigger hits keep the same damage, reactions and reward transaction.
        internal void ReceiveBulletDamage(BulletScript projectile)
        {
            if (isDead || _health <= 0f) return;
            if (projectile != null && !projectile.TryClaimCombatHit(this)) return;
            GameAudioService.PlayAt(GameSound.EnemyHit, transform.position);
            EnemyHitEffectPool.Play(enemyData.enemyHitVFX, hitPosition);

            float damage = projectile != null && projectile.HasDamagePayload ? projectile.LaunchDamage : playerScript.currentDamage;
            if (TryGetComponent<RestStopEnemyBehavior>(out var behavior))
                damage = behavior.ModifyIncomingDamage(damage, projectile != null ? projectile.transform.position : playerScript.transform.position);
            TryGetComponent<Chapter45RoleAction>(out var roleAction);
            var formation = roleAction != null && roleAction.encounter != null
                ? roleAction.encounter.GetComponent<Chapter45CombatFormation>() : null;
            if (formation != null) damage = formation.ModifyDamage(this, projectile, damage);
            if (roleAction != null) damage *= roleAction.IncomingDamageMultiplier;
            damage = BossDamageRules.IncomingProjectile(this, damage);

            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;
            // Keep the advertised fraction exact: boss/formation multipliers
            // affect ordinary damage, not this separate maximum-health bonus.
            float shatter = projectile != null ? projectile.MaxHealthBonusDamage(MaximumHealth) : 0f;
            float appliedDamage = Mathf.Min(_health, damage + shatter);
            DamagePopupFX.EnemyHit((hitPosition != null ? hitPosition.position : transform.position) + Vector3.up * 1.5f,
                damage, shatter, appliedDamage, projectile != null && projectile.IsCriticalShot);
            _health -= appliedDamage;
            projectile?.ReportEnemyDamage(this, appliedDamage);
            if (TryGetComponent<HighwayVehicleEnemy>(out var hitVehicle)) hitVehicle.ProjectileHit?.Invoke(hitVehicle, projectile);
            if (_health > 0f)
            {
                if(TryGetComponent<HighwayEnemyAnimation>(out var reaction))reaction.ReactToHit();
                if(TryGetComponent<Chapter45HitReaction>(out var chapterReaction))chapterReaction.ReactToHit();
                if(TryGetComponent<NoryangjinMerchant>(out var merchantReaction))merchantReaction.ReactToHit();
                RefreshHealthText();
                return;
            }

            _health = 0f;
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.EnemyDefeated(projectile != null ? projectile.DirectPlayerOwner : null);
            AccountProgressRuntime.EnemyDefeated(projectile != null ? projectile.DirectPlayerOwner : null);
            Chapter45ResponseRewards.EnemyKilled(this, projectile);
            RefreshHealthText();
            CompleteDeath(true);
        }

        // Shared combat transaction for vehicle chain explosions; normal bullets still use ReceiveBulletDamage.
        public void ReceiveVehicleDamage(float damage, BulletScript source = null)
        {
            if (isDead || _health <= 0f || damage <= 0 || float.IsNaN(damage) || float.IsInfinity(damage)) return;
            if (source != null && !source.TryClaimCombatHit(this)) return;
            if (source != null) damage = BossDamageRules.IncomingProjectile(this, damage);
            float appliedDamage = Mathf.Min(_health, damage);
            _health = Mathf.Max(0, _health - damage);
            source?.ReportEnemyDamage(this, appliedDamage);
            DamagePopupFX.Show((hitPosition != null ? hitPosition.position : transform.position) + Vector3.up, appliedDamage);
            RefreshHealthText();
            if (_health <= 0)
            {
                IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.EnemyDefeated(source != null ? source.DirectPlayerOwner : null);
            AccountProgressRuntime.EnemyDefeated(source != null ? source.DirectPlayerOwner : null);
                Chapter45ResponseRewards.EnemyKilled(this, source);
                CompleteDeath(true);
            }
        }

        public void EnemyDeath() => CompleteDeath(false);

        private void CompleteDeath(bool killedByDamage)
        {
            if (isDead)
                return;

            isDead = true;
            GameAudioService.PlayAt(GameSound.EnemyDeath, transform.position);
            if(dropBonusAltar && !ReplayFeaturePolicy.SuppressCampaignWrites)SpawnBonusAltar();

            Collider enemyCollider = GetComponent<Collider>();
            if (enemyCollider != null)
                enemyCollider.enabled = false;

            if (TryGetComponent<HighwayVehicleEnemy>(out var vehicle))
                vehicle.OnCombatDeath();
            else if (eventController != null)
                eventController.PlayDie();
            else
                enemyAnimator.Play(ForwardEnemyAnimationContract.Die, 0, 0f);
            StartCoroutine(DeathFlow());

            if (rewardPlayerScore && !ReplayFeaturePolicy.SuppressCampaignWrites)
                playerScript.playerScore += enemyData.scoreUponDeath;
            rewardPlayerScore = false;

            // Traffic contact/cleanup is not an earned combat kill; other chapters keep their reward path.
            int baseCoin=ReplayFeaturePolicy.SuppressCampaignWrites || (vehicle != null && !killedByDamage) ? 0 : (placementCoinReward>=0?placementCoinReward:CoinDropUtility.GetCoinAmount(enemyTier));
            int coinAmount = baseCoin>0?CoinDropUtility.ApplyCoinBonus(baseCoin):0;
            if(TryGetComponent<NoryangjinMerchant>(out var merchant))merchant.SpawnDeathCoins(coinAmount);
            else if(vehicle!=null&&vehicle.group==HighwayChapter2Revision.LateDecisionRow&&vehicle.laneIndex>1.9f)
            {
                // The same bonus-adjusted total is spread across three native pickups behind the truck.
                for(int i=0;i<3;i++)
                    CoinDropUtility.SpawnWorldCoinDrop(transform.position-transform.forward*(i*2.1f),coinAmount/3+(i<coinAmount%3?1:0));
            }
            else CoinDropUtility.SpawnWorldCoinDrop(transform.position, coinAmount);
        }

        private GameObject SpawnBonusAltar()
        {
            GameObject altar = Instantiate(
                bonusWall,
                transform.position,
                DroppedBonusAltarRotation);
            altar.transform.localScale = DroppedBonusAltarScale;
            if (altar.GetComponent<RuntimeBonusWall>() == null)
                altar.AddComponent<RuntimeBonusWall>();

            CampaignRunContinuation.TrackSpawn(altar, "altar", this);
            return altar;
        }

        internal GameObject RecreateAltarForContinuation() => SpawnBonusAltar();

        internal void ResumeAfterContinuation()
        {
            RefreshHealthText();
            if (isDead) { if (healthText != null) healthText.enabled = false; gameObject.SetActive(false); return; }
            if (hasThrown && !projectileReleased && !UsesCrateMotion && !highwayReleaseQueued && isActiveAndEnabled)
                StartCoroutine(ReleaseProjectileAfterDelay(true));
        }

        private IEnumerator DeathFlow()
        {
            yield return new WaitForSeconds(0.25f);

            if (healthText != null)
                healthText.enabled = false;

            float remaining=TryGetComponent<HighwayEnemyAnimation>(out var presentation)?Mathf.Max(.25f,presentation.deathSeconds-.25f):.25f;
            if (TryGetComponent<NoryangjinMerchant>(out var merchant)) remaining = Mathf.Max(.25f, merchant.DeathSeconds - .25f);
            yield return new WaitForSeconds(remaining);
            gameObject.SetActive(false);
        }

        public void ApplyStat(float damage, float health, EnemyTier tier)
        {
            authoredDamage = damage; authoredHealth = health;
            _damage = CampaignCombatRuntime.EnemyDamage(damage);
            _health = MaximumHealth = CampaignCombatRuntime.EnemyHealth(health);
            enemyTier = tier;

            if (healthText == null)
                healthText = GetComponentInChildren<TextMeshProUGUI>(true);

            RefreshHealthText();
        }

        public void RefreshCampaignTuning()
        {
            if (authoredHealth <= 0f) return;
            float ratio = MaximumHealth > 0f ? Mathf.Clamp01(_health / MaximumHealth) : 1f;
            _damage = CampaignCombatRuntime.EnemyDamage(authoredDamage);
            MaximumHealth = CampaignCombatRuntime.EnemyHealth(authoredHealth);
            _health = MaximumHealth * ratio;
            RefreshHealthText();
        }

        private void RefreshHealthText()
        {
            if (!healthText) return;
            string value = _health.ToString("F0");
            if (lastDisplayedHp == value) return;
            lastDisplayedHp = value;
            healthTextPending = true;
            if (!Application.isPlaying || (isActiveAndEnabled && healthText.isActiveAndEnabled && healthCanvas && healthCanvas.isActiveAndEnabled))
                ApplyPendingHealthText();
        }

        internal void ApplyPendingHealthText()
        {
            if (!healthTextPending) return;
            healthTextPending = false;
            // Active traffic owns the localized, rounded-up number until it retires.
            if (vehicleLabelOwner && vehicleLabelOwner.Active && vehicleLabelOwner.healthNumber == healthText) return;
            if (healthText.text != lastDisplayedHp) MaterText.Set(healthText, lastDisplayedHp);
        }

        private void ResetHeldProjectile()
        {
            projectileReleased = false;
            highwayReleaseQueued = false;
            if (heldProjectile == null)
                return;

            heldProjectile.gameObject.SetActive(true);
            heldProjectile.SetParent(projectileParent, false);
            heldProjectile.localPosition = projectileLocalPosition;
            heldProjectile.localRotation = projectileLocalRotation;
            heldProjectile.localScale = projectileLocalScale;

            Rigidbody rigidbody = heldProjectile.GetComponent<Rigidbody>();
            if (rigidbody != null)
            {
                rigidbody.linearVelocity = Vector3.zero;
                rigidbody.angularVelocity = Vector3.zero;
                rigidbody.useGravity = false;
                rigidbody.isKinematic = true;
            }

            // A carried prop must not collide with its owner, the road or the player.
            foreach (Collider collider in heldProjectile.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            bool showHeldProp = !hideHeldProjectile && GetComponent<EnemyGunAim>() == null;
            foreach (Renderer renderer in heldProjectile.GetComponentsInChildren<Renderer>(true))
                if (!(renderer is TrailRenderer)) renderer.enabled = showHeldProp;
            heldProjectile.GetComponent<SimpleProjectile>()?.SetFlightActive(false);
            cratePose?.ResetCarry();
        }

        private float EffectiveThrowDelay => boss != null && boss.LocksProjectile ? Mathf.Max(.8f,boss.telegraphSeconds) : throwReleaseDelay;

        private void BeginThrow()
        {
            hasThrown = true;
            boss?.PrepareProjectile(GetPlayerAimPoint());
            if (UsesCrateMotion) cratePose.BeginWindup(throwReleaseDelay);
            if (eventController != null)
                eventController.PlayAttackOnce();
            else
                enemyAnimator.Play(
                    ForwardEnemyAnimationContract.AttackOnce,
                    0,
                    0f);
            if (Application.isPlaying && !UsesCrateMotion)
            {
                GetComponent<HighwayEnemyAnimation>()?.PrepareThrow(EffectiveThrowDelay);
                StartCoroutine(ReleaseProjectileAfterDelay());
            }
        }

        public bool TryBeginTriggeredFire()
        {
            if (!CanBeginThrow() || (stationaryThrow && !IsInApproachWindow()))
                return false;

            BeginThrow();
            return true;
        }

        public bool CanBeginTriggeredFire => CanBeginThrow();

        public bool HasConfiguredProjectile => heldProjectile != null;

        public void ConfigureTriggeredFire(float releaseDelay, float speed)
        {
            throwReleaseDelay = Mathf.Max(0f, releaseDelay);
            throwSpeed = Mathf.Max(0f, speed);
        }

        internal void ResetTriggeredFireForNewRun()
        {
            StopAllCoroutines();
            ClearLaunchedProjectiles();
            hasThrown = false;
            ResetHeldProjectile();
        }

        public bool IsInApproachWindow()
        {
            if (playerScript == null) return false;
            return IsWithinApproachWindow(playerScript.transform.position, playerScript.transform.forward,
                transform.position, playerScript.ForwardMoveSpeed, throwApproachSeconds, 6f);
        }

        public static bool IsWithinApproachWindow(Vector3 playerPosition, Vector3 playerForward,
            Vector3 position, float moveSpeed, float seconds, float lateralLimit)
        {
            Vector3 forward = Vector3.ProjectOnPlane(playerForward, Vector3.up).normalized;
            Vector3 delta = position - playerPosition;
            float ahead = Vector3.Dot(delta, forward);
            float lateral = Mathf.Abs(Vector3.Dot(delta, Vector3.Cross(Vector3.up, forward)));
            return moveSpeed > 0f && ahead >= 0f && ahead <= moveSpeed * seconds &&
                lateral <= lateralLimit && Mathf.Abs(delta.y) < 3f;
        }

        private void ClearLaunchedProjectiles()
        {
            foreach (var projectile in launchedProjectiles) if (projectile != null) Destroy(projectile);
            launchedProjectiles.Clear();
        }

        private bool CanBeginThrow()
        {
            return !isDead &&
                   !hasThrown &&
                   heldProjectile != null &&
                   playerScript != null &&
                   enemyAnimator != null;
        }

        private float remainingDelay;
        private IEnumerator ReleaseProjectileAfterDelay(bool resume = false)
        {
            if (!resume) remainingDelay = Mathf.Max(0f, EffectiveThrowDelay);
            while (remainingDelay > 0f)
            {
                yield return null;
                if (isDead || heldProjectile == null)
                    yield break;
                if (!TimeManager.isGameRunning)
                    continue;

                remainingDelay -=
                    Time.deltaTime * Mathf.Max(0f, TimeManager.timeFactor);
            }

            if(GetComponent<HighwayEnemyAnimation>()!=null)highwayReleaseQueued=true;
            else LaunchPreparedProjectile();
        }

        private bool highwayReleaseQueued;
        internal bool ReleaseQueuedHighwayProjectile()
        {
            if(!highwayReleaseQueued)return false;
            highwayReleaseQueued=false;
            if(TryGetComponent<EnemyGunAim>(out var aim))aim.AimAtPlayer();
            return LaunchPreparedProjectile();
        }

        internal bool ReleaseCrateAtPose()
        {
            return UsesCrateMotion && cratePose.ReadyToRelease && LaunchPreparedProjectile();
        }

        private bool LaunchPreparedProjectile()
        {
            if (isDead || !hasThrown || projectileReleased || heldProjectile == null || !TimeManager.isGameRunning)
                return false;
            projectileReleased = true;

            if (!UsesCrateMotion)
            {
                GetComponent<EnemyGroundedPose>()?.Settle();
                GetComponent<EnemyGunAim>()?.AimAtPlayer();
            }
            Transform releaseTransform = throwPoint != null ? throwPoint : heldProjectile;
            Vector3 releasePosition = releaseTransform.position;
            // Detached throw props keep the hand's real release height. A low keyframe
            // must not launch a large crate through the road surface.
            if (throwPoint == heldProjectile)
                releasePosition.y = Mathf.Max(releasePosition.y, transform.position.y + .9f);
            Vector3 aimPoint=boss!=null&&boss.HasLockedProjectileAim?boss.LockedProjectileAim:GetPlayerAimPoint();
            if(boss!=null&&boss.attackPattern==BossAttackPattern.TireGuard)
            { releasePosition.y=transform.position.y+.65f; aimPoint.y=releasePosition.y; }
            Vector3 throwDirection = stationaryThrow ? CalculateStationaryThrowDirection(AuthoredThrowDirection, releasePosition, aimPoint) : CalculateThrowDirection(
                releasePosition,
                aimPoint,
                -releaseTransform.forward);

            GameAudioService.PlayAt(GameSound.Throw, releasePosition);
            bool preservePose=UsesCrateMotion || GetComponent<HighwayEnemyAnimation>()!=null && GetComponent<EnemyGunAim>()==null;
            Quaternion launchRotation = preservePose ? heldProjectile.rotation : BuildThrownProjectileRotation(throwDirection);
            var projectile = Instantiate(heldProjectile.gameObject, releasePosition, launchRotation);
            projectile.name = heldProjectile.name + "_Shot";
            projectile.transform.localScale = heldProjectile.lossyScale;
            launchedProjectiles.RemoveAll(p => p == null);
            launchedProjectiles.Add(projectile);
            foreach (Renderer renderer in heldProjectile.GetComponentsInChildren<Renderer>(true))
                if (!(renderer is TrailRenderer)) renderer.enabled = false;
            if (UsesCrateMotion) cratePose.Release();
            foreach (Renderer renderer in projectile.GetComponentsInChildren<Renderer>(true))
            {
                renderer.forceRenderingOff = false;
                if (!(renderer is TrailRenderer)) renderer.enabled = true;
            }

            Collider projectileCollider = projectile.GetComponent<Collider>();
            if (projectileCollider == null)
                projectileCollider = projectile.AddComponent<SphereCollider>();
            projectileCollider.isTrigger = true;

            foreach (Collider enemyCollider in GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(projectileCollider, enemyCollider, true);

            var flight = projectile.GetComponent<SimpleProjectile>() ?? projectile.AddComponent<SimpleProjectile>();
            flight.Launch(throwDirection, boss!=null&&boss.LocksProjectile?boss.projectileSpeed:throwSpeed, _damage, 8f, transform);
            boss?.ProjectileReleased();
            flight.damageCause=UsesCrateMotion?PlayerDamageCause.Crate:GetComponent<EnemyGunAim>()!=null?PlayerDamageCause.GuardShot:PlayerDamageCause.EnemyProjectile;
            if (GameManager.S != null) GameManager.S.RegisterDestroyTarget(projectile);
            return true;
        }

        private Vector3 GetPlayerAimPoint()
        {
            if (playerScript == null)
            {
                Transform releaseTransform = throwPoint != null ? throwPoint : transform;
                return releaseTransform.position - releaseTransform.forward;
            }

            Collider playerCollider = playerScript.GetComponent<Collider>();

            return playerCollider != null
                ? playerCollider.bounds.center
                : playerScript.transform.position;
        }

        private static Vector3 CalculateThrowDirection(
            Vector3 releasePosition,
            Vector3 targetPosition,
            Vector3 fallbackDirection)
        {
            Vector3 direction = targetPosition - releasePosition;
            if (direction.sqrMagnitude > DirectionEpsilonSqr)
                return direction.normalized;

            if (fallbackDirection.sqrMagnitude > DirectionEpsilonSqr)
                return fallbackDirection.normalized;

            return Vector3.forward;
        }

        private static Vector3 CalculateStationaryThrowDirection(Vector3 authoredForward, Vector3 releasePosition, Vector3 targetPosition)
        {
            Vector3 forward=Vector3.ProjectOnPlane(authoredForward,Vector3.up).normalized;
            float distance=Vector3.Dot(targetPosition-releasePosition,forward);
            if(distance<=.01f)return forward;
            // Keep the authored lane. Only pitch toward body height so a chest-high
            // crate cannot skim just above the shark's actual contact capsule.
            return (forward*distance+Vector3.up*(targetPosition.y-releasePosition.y)).normalized;
        }

        private static Quaternion BuildThrownProjectileRotation(Vector3 direction)
        {
            Vector3 normalizedDirection = direction.sqrMagnitude > DirectionEpsilonSqr
                ? direction.normalized
                : Vector3.forward;
            Vector3 up = Mathf.Abs(Vector3.Dot(normalizedDirection, Vector3.up)) > 0.999f
                ? Vector3.forward
                : Vector3.up;

            return Quaternion.LookRotation(normalizedDirection, up)
                * Quaternion.Euler(0f, -90f, 0f);
        }
    }
}
