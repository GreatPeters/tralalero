using System.Collections.Generic;
using UnityEngine;

namespace IndianOceanAssets.ShooterSurvival
{
    public class BulletScript : MonoBehaviour
    {
        BulletPooler bulletPooler;
        Transform projectileRoot;
        PlayerScript routeOwner;
        // Damage attribution survives pooling until the next launch: Unity may
        // dispatch the enemy callback after the projectile callback disabled us.
        PlayerScript damageOwner;
        int damageRunVersion;
        bool directPlayerShot, lifestealAtLaunch;
        float maxHealthDamagePercentAtLaunch;
        readonly HashSet<int> combatTargets = new();
        readonly HashSet<int> healedTargets = new();
        Vector3 direction;
        float elapsedDuration;
        float launchRangeMultiplier = 1f;
        public float LaunchRangeMultiplier => launchRangeMultiplier;
        public float FlightDuration => Mathf.Max(MinimumMissileDuration, CurrentMissileDuration * launchRangeMultiplier);
        bool returnedToPool;
        HighwayProjectilePath roadFlight;
        Chapter45Director chapterOwner;
        int launchDeck = -1;
        float launchFloorHeight;
        bool chapterRetired;
        bool checkChapterEnemyOverlap;
        private static Collider[] chapterOverlapColliders = new Collider[16];
        public Vector3 LaunchPosition { get; private set; }
        public PlayerScript DirectPlayerOwner => directPlayerShot && damageOwner != null
            && damageOwner.CombatGrowth.RunVersion == damageRunVersion ? damageOwner : null;
        public float LaunchDamage { get; private set; }
        public bool IsCriticalShot { get; private set; }
        public bool HasDamagePayload { get; private set; }
        public BulletKind ProjectileKind { get; set; }

        private static readonly HashSet<BulletScript> ActiveProjectiles = new();

        private const float FallbackMissileSpeed = 16f;
        private const float FallbackMissileDuration = 1f;
        private const float MinimumMissileDuration = 0.01f;
        private static float baseMissileSpeed = FallbackMissileSpeed;
        private static float baseMissileDuration = FallbackMissileDuration;
        private static float upgradeDurationFlatBonus;
        private static float upgradeDurationPercentBonus;
        private static float runDurationPercentBonus;

        public static float BaseMissileSpeed => baseMissileSpeed;
        public static float BaseMissileDuration => baseMissileDuration;
        public static float CurrentMissileDuration => Mathf.Max(
            MinimumMissileDuration,
            baseMissileDuration *
            (1f + (upgradeDurationPercentBonus + runDurationPercentBonus) / 100f) +
            upgradeDurationFlatBonus);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            baseMissileSpeed = FallbackMissileSpeed;
            baseMissileDuration = FallbackMissileDuration;
            upgradeDurationFlatBonus = 0f;
            upgradeDurationPercentBonus = 0f;
            runDurationPercentBonus = 0f;
            ActiveProjectiles.Clear();
            System.Array.Clear(chapterOverlapColliders, 0, chapterOverlapColliders.Length);
        }

        private void OnEnable()
        {
            returnedToPool = false;
            ActiveProjectiles.Add(this);
        }

        private void OnDisable()
        {
            // Retain damage until the next launch so the paired physics callback
            // can read it even if this callback returned the object first.
            returnedToPool = true;
            ActiveProjectiles.Remove(this);
            routeOwner = null;
            projectileRoot = null;
            roadFlight = default;
        }

        // The owning pool binds every instance before its first activation.
        // A physics contact can arrive before this component's first Start.
        internal void BindPool(BulletPooler owner)
        {
            bulletPooler = owner;
        }

        private void Start()
        {
            // Retain discovery for legacy non-pooled instances only.
            if (bulletPooler == null) bulletPooler = FindFirstObjectByType<BulletPooler>();
        }

        private void FixedUpdate()
        {
            if (returnedToPool) return;
            float remainingDuration = Mathf.Max(0f, FlightDuration - elapsedDuration);
            float deltaSeconds = Mathf.Min(GetSimulationDeltaTime(), remainingDuration);
            Transform movingTransform = GetProjectileTransform();
            if (deltaSeconds <= 0f) checkChapterEnemyOverlap = true;
            if (deltaSeconds > 0f)
            {
                if (HitOverlappingChapterTarget(movingTransform.position)) return;
                if (checkChapterEnemyOverlap)
                {
                    checkChapterEnemyOverlap = false;
                    if (HitOverlappingChapterEnemy(movingTransform.position)) return;
                }
            }
            var previousFlightPosition = movingTransform.position;
            if (roadFlight.IsActive)
            {
                movingTransform.position = roadFlight.Advance(baseMissileSpeed * deltaSeconds, out var rotation);
                movingTransform.rotation = rotation * movingTransform.rotation;
            }
            else movingTransform.position += direction * baseMissileSpeed * deltaSeconds;
            if (deltaSeconds > 0f && HitRevisionSweep(previousFlightPosition, movingTransform.position)) return;
            AdvanceLifetime(deltaSeconds);
        }

        private bool HitRevisionSweep(Vector3 from, Vector3 to)
        {
            if (!TimeManager.isGameRunning || GameSpeed.ModalPaused || routeOwner == null) return false;
            var delta=to-from;float nearest=delta.magnitude;HighwayRevisionMover target=null;
            var ray=new Ray(from,delta.normalized);
            var swept=new Bounds(from,Vector3.zero);
            swept.Encapsulate(to);
            swept.Expand(.0021f); // Includes the original 0.001 m start-inside tolerance.
            foreach(var mover in HighwayRevisionMover.Active)
            {
                if(!mover||!mover.IsProjectileTarget||mover.Health<=0||mover.gameObject.scene!=gameObject.scene)continue;
                var collider=mover.ProjectileCollider;
                if(!collider||!collider.enabled||!swept.Intersects(collider.bounds)||!CanHitTarget(mover.transform))continue;
                float distance=float.PositiveInfinity;
                if((collider.ClosestPoint(from)-from).sqrMagnitude<.000001f)distance=0;
                else if(delta.sqrMagnitude>.000001f&&collider.Raycast(ray,out var hit,nearest))distance=hit.distance;
                if(distance<=nearest){nearest=distance;target=mover;}
            }
            if(!target||!target.ReceiveProjectile(this))return false;
            ReturnToPool();return true;
        }

        // A late lane change can place the mouth inside a still-closed panel.
        // Resolve that existing overlap before the first flight step skips its
        // thin trigger. Normal target eligibility, damage and pooling still apply.
        private bool HitOverlappingChapterTarget(Vector3 position)
        {
            if (chapterOwner == null || !TimeManager.isGameRunning || TimeManager.timeFactor <= 0f)
                return false;
            foreach (var target in chapterOwner.targets)
            {
                if (target == null || !target.Alive || !target.Eligible) continue;
                var hit = target.hitCollider;
                if (hit == null || !hit.enabled || !hit.gameObject.activeInHierarchy) continue;
                if (hit.bounds.SqrDistance(position) > .000000011f || !CanHitTarget(target.transform)) continue;
                if ((hit.ClosestPoint(position) - position).sqrMagnitude > .00000001f) continue;
                if (!target.ReceiveProjectile(this)) continue;
                ReturnToPool();
                return true;
            }
            return false;
        }

        // Check only the initial/resumed flight step. Native trigger callbacks
        // can otherwise miss an enemy already containing this fast projectile.
        private bool HitOverlappingChapterEnemy(Vector3 position)
        {
            if (chapterOwner == null || !TimeManager.isGameRunning || TimeManager.timeFactor <= 0f)
                return false;
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(position, .0001f,
                chapterOverlapColliders, ~0, QueryTriggerInteraction.Collide)) == chapterOverlapColliders.Length)
                System.Array.Resize(ref chapterOverlapColliders, chapterOverlapColliders.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var hit = chapterOverlapColliders[i];
                if (hit == null || !hit.enabled || !hit.gameObject.activeInHierarchy ||
                    (hit.ClosestPoint(position) - position).sqrMagnitude > .00000001f) continue;
                var enemy = hit.GetComponentInParent<EnemyScript_space>();
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || !CanHitTarget(enemy.transform)) continue;
                enemy.ReceiveBulletDamage(this);
                ReturnToPool();
                return true;
            }
            return false;
        }

        public static void ConfigureMissileDefaults(float missileSpeed, float missileDuration)
        {
            baseMissileSpeed = Mathf.Max(0.01f, missileSpeed);
            baseMissileDuration = Mathf.Max(MinimumMissileDuration, missileDuration);
        }

        public void SetDirection(Vector3 dir)
        {
            ConfigureLaunch(dir, null, 0f, false, false, 1f);
        }

        public void SetDirection(Vector3 dir, PlayerScript owner)
        {
            ConfigureLaunch(dir, owner, owner != null ? owner.ResolvedAttackDamage : 0f, owner != null, owner != null, 1f);
        }

        public void SetDirection(Vector3 dir, PlayerScript owner, float damage)
        {
            ConfigureLaunch(dir, owner, damage, true, owner != null, 1f);
        }

        public void SetDirection(Vector3 dir, PlayerScript owner, float damage, bool firedByPlayer)
        {
            ConfigureLaunch(dir, owner, damage, true, firedByPlayer, 1f);
        }

        public void SetDirection(Vector3 dir, PlayerScript owner, float damage, bool firedByPlayer, float rangeMultiplier)
        {
            ConfigureLaunch(dir, owner, damage, true, firedByPlayer, rangeMultiplier);
        }

        // Resolve the final owner, explicit damage and helper flag before rolling.
        // The payload survives pool return for paired physics callbacks, and resets here.
        void ConfigureLaunch(Vector3 dir, PlayerScript owner, float damage, bool hasPayload, bool firedByPlayer, float rangeMultiplier)
        {
            LaunchPosition = GetProjectileTransform().position;
            ProjectileKind = BulletKind.Water;
            HasDamagePayload = hasPayload;
            directPlayerShot = owner != null && firedByPlayer;
            IsCriticalShot = directPlayerShot && CriticalStrike.RollEquipped(CriticalStrike.ChancePercent(UpgradeStatManager.S), Random.value);
            LaunchDamage = CriticalStrike.DamageEquipped(damage, CriticalStrike.BonusDamagePercent(UpgradeStatManager.S), IsCriticalShot);
            direction = dir;
            projectileRoot = transform.root;
            routeOwner = owner;
            damageOwner = owner;
            damageRunVersion = owner != null ? owner.CombatGrowth.RunVersion : -1;
            float percent = UpgradeStatManager.S != null
                ? UpgradeStatManager.S.GetPercentStat(UpgradeStatManager.UpgradeType.MAX_HEALTH_DAMAGE) : 0f;
            maxHealthDamagePercentAtLaunch = owner != null && !float.IsNaN(percent) && !float.IsInfinity(percent)
                ? Mathf.Clamp(percent, 0f, UpgradeTables.MaxShatterPercent) : 0f;
            lifestealAtLaunch = owner != null && owner.CombatGrowth.Selected == RunCombatGrowth.Kind.Lifesteal;
            equipmentHealAtLaunch = directPlayerShot ? owner.EquipmentHitHeal : 0f;
            combatTargets.Clear();
            healedTargets.Clear();
            chapterOwner = Chapter45Director.For(owner);
            launchDeck = chapterOwner != null ? chapterOwner.CurrentFloor : -1;
            launchFloorHeight = owner != null ? owner.transform.position.y : 0;
            chapterRetired = false;
            checkChapterEnemyOverlap = true;
            var road = owner != null ? owner.ProjectileRoute : null;
            roadFlight = road != null && road.isActiveAndEnabled && road.centers.Length > 1
                ? new HighwayProjectilePath(road, road.Distance, road.OnBypass, projectileRoot.position, dir)
                : default;
            elapsedDuration = 0f;
            // Helpers share route ownership but retain their existing range.
            launchRangeMultiplier = directPlayerShot && !float.IsNaN(rangeMultiplier) &&
                !float.IsInfinity(rangeMultiplier) && rangeMultiplier > 0f ? rangeMultiplier : 1f;
            returnedToPool = false;
            ActiveProjectiles.Add(this);
        }

        private float equipmentHealAtLaunch;

        public bool TryClaimCombatHit(Component target)
        {
            return target != null && CanHitTarget(target.transform) && combatTargets.Add(target.GetInstanceID());
        }

        // Called only by a claimed direct enemy hit. Preserve the launch value
        // through OnDisable because the paired physics callback can arrive later.
        public float MaxHealthBonusDamage(float maximumHealth)
        {
            if (DirectPlayerOwner == null || maximumHealth <= 0f ||
                float.IsNaN(maximumHealth) || float.IsInfinity(maximumHealth)) return 0f;
            return maximumHealth * (maxHealthDamagePercentAtLaunch / 100f);
        }

        public float ReportEnemyDamage(Component target, float appliedDamage)
        {
            if (target == null || !directPlayerShot || damageOwner == null ||
                damageOwner.CombatGrowth.RunVersion != damageRunVersion || appliedDamage <= 0f ||
                float.IsNaN(appliedDamage) || float.IsInfinity(appliedDamage) ||
                !CanHitTarget(target.transform) || !healedTargets.Add(target.GetInstanceID())) return 0f;
            // No time gate: distinct valid enemy hits in the same frame each heal one HP.
            float requested = (lifestealAtLaunch ? 1f : 0f) + equipmentHealAtLaunch;
            float healed = requested > 0f ? damageOwner.Heal(requested) : 0f;
            damageOwner.CombatGrowth.RecordValidHit(healed);
            return healed;
        }

        internal static void ApplyRouteTurn(
            PlayerScript owner,
            Quaternion rotationDelta)
        {
            if (owner == null || Quaternion.Angle(Quaternion.identity, rotationDelta) <= 0.001f)
                return;

            foreach (BulletScript projectile in ActiveProjectiles)
            {
                if (projectile == null ||
                    !projectile.isActiveAndEnabled ||
                    projectile.routeOwner != owner)
                {
                    continue;
                }

                if (projectile.roadFlight.IsActive) continue;

                projectile.direction = rotationDelta * projectile.direction;
                Transform movingTransform = projectile.GetProjectileTransform();
                movingTransform.rotation = rotationDelta * movingTransform.rotation;
            }
        }

        private static float GetSimulationDeltaTime()
        {
            bool isForwardMarch =
                TimeManager.Instance != null &&
                TimeManager.Instance.isForwardMarchScene;
            float timeScale = isForwardMarch
                ? Mathf.Max(0f, TimeManager.timeFactor)
                : 1f;
            return Time.fixedDeltaTime * timeScale;
        }

        private void AdvanceLifetime(float deltaSeconds)
        {
            elapsedDuration += Mathf.Max(0f, deltaSeconds);
            if (elapsedDuration < FlightDuration)
                return;

            ReturnToPool();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (returnedToPool || !CanHitTarget(other.transform)) return;
            var revisionTarget = other.GetComponentInParent<HighwayRevisionMover>();
            if (revisionTarget != null && revisionTarget.IsProjectileTarget)
            {
                revisionTarget.ReceiveProjectile(this);
                ReturnToPool();
                return;
            }
            var laterTarget = other.GetComponentInParent<Chapter45Target>();
            if (laterTarget != null && laterTarget.ReceiveProjectile(this))
            {
                ReturnToPool();
                return;
            }
            // Deliver obstacle impact before this pooled projectile is deactivated.
            // Unity does not guarantee which participant receives its callback first.
            var breakable = other.GetComponentInParent<NoryangjinBreakable>();
            if (breakable != null && breakable.Alive)
            {
                breakable.ReceiveProjectile(this);
                ReturnToPool();
                return;
            }
            var obstacle = other.GetComponentInParent<ObstacleStats>();
            obstacle?.ReactToProjectile();
            if (obstacle != null)
            {
                var highway = obstacle.GetComponent<HighwayHazard>();
                if (highway != null) highway.ReactToProjectile(this);
            }
            bool hitLamp = obstacle != null && obstacle.enabled && obstacle.obstaclePattern == ObstaclePattern.Light;
            if (hitLamp || other.CompareTag("EnemyTag") ||
                other.CompareTag("BarrelTag") ||
                other.CompareTag("Obstacle"))
            {
                ReturnToPool();
            }
        }

        // Retained after pooling so both Unity collision participants apply the same deck rule.
        public bool CanHitTarget(Transform target)
        {
            if (chapterRetired) return false;
            if (launchDeck < 0) return true;
            // Physics may still dispatch a contact while the chapter clock is
            // paused. Keep the shot live; its overlap is resolved on resume.
            if (!TimeManager.isGameRunning || TimeManager.timeFactor <= 0f) return false;
            if (chapterOwner == null || !chapterOwner.Running || chapterOwner.IsTransferring || target == null || target.gameObject.scene != chapterOwner.gameObject.scene) return false;
            var deck = target.GetComponentInParent<Chapter45Deck>();
            var switchTarget = target.GetComponentInParent<Chapter45Target>();
            int targetDeck = deck != null ? deck.floor : switchTarget != null ? switchTarget.floor : -1;
            return Chapter45Rules.SameDeck(launchDeck, launchFloorHeight, targetDeck, target.position.y);
        }

        public static void RetireChapterShots(PlayerScript owner)
        {
            var snapshot = new List<BulletScript>(ActiveProjectiles);
            foreach (var projectile in snapshot)
            {
                if (projectile == null || projectile.routeOwner != owner) continue;
                projectile.chapterRetired = true;
                if (projectile.bulletPooler != null) projectile.ReturnToPool();
                else projectile.GetProjectileTransform().gameObject.SetActive(false);
            }
        }

        private void ReturnToPool()
        {
            if (returnedToPool) return;
            returnedToPool = true; // Claim before SetActive(false) invokes OnDisable.
            bulletPooler.ReturnObjectToPool_Bullet(GetProjectileTransform().gameObject);
        }

        private Transform GetProjectileTransform()
        {
            return projectileRoot != null ? projectileRoot : transform;
        }

        // Reset only temporary in-run duration bonuses. Permanent upgrades remain applied.
        public static void ResetStatBonus()
        {
            runDurationPercentBonus = 0f;
        }

        public static void AddMissileDurationPercent(float percentValue)
        {
            if (EndlessRun.Active) return;
            runDurationPercentBonus += percentValue;
        }

        public static void ApplyMissileDurationUpgrade(float flatValue, float percentValue)
        {
            upgradeDurationFlatBonus = flatValue;
            upgradeDurationPercentBonus = percentValue;
        }
    }
}
