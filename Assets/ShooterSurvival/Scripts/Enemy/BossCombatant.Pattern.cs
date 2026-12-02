using IndianOceanAssets.ShooterSurvival;
using UnityEngine;

public enum BossAttackPattern
{
    None, MarketGuard, MarketOwner, IndoorMotorcycle, Tanker, HeavyCargo,
    TireGuard, Chef, DeliveryRider, SecurityGuard, Basketball, FinalManager
}
public enum BossAttackPhase { Approaching, Warning, Attacking, Recovering }

// The existing encounter owner calls these hooks. Health, collision transactions,
// spawn gates and rewards continue to belong to their original components.
public sealed partial class BossCombatant
{
    [Header("Boss attack pattern")]
    public BossAttackPattern attackPattern;
    [Min(.8f)] public float telegraphSeconds = 1.2f;
    [Min(.25f)] public float actionSeconds = .9f;
    [Min(1f)] public float recoverySeconds = 2.4f;
    [Min(.1f)] public float patternMoveSpeed = 2f;
    [Min(.1f)] public float maximumAttackTravel = 2.2f;
    [Min(1f)] public float projectileSpeed = 10f;
    [Tooltip("Market owner's authored retreat, in its original route frame. Keep inside the walkable road.")]
    public Vector3 recoveryOffset;
    [Tooltip("Scoped dock foreman lunge; other authored bosses retain their existing pattern.")]
    public bool frontalLunge;
    [Min(8f)] public float anticipationDistance = 28f;

    private BossAttackPhase phase;
    private float phaseRemaining;
    private int patternCycle;
    private bool patternStarted, shotPrepared, shotReleased, entranceConsumed;
    private Vector3 patternOrigin, patternRight, patternForward, shotAim;
    private Chapter45RoleAction roleAction;

    public bool HasAttackPattern => attackPattern != BossAttackPattern.None;
    public bool LocksProjectile => attackPattern == BossAttackPattern.MarketGuard || attackPattern == BossAttackPattern.TireGuard;
    public bool UsesRoleLunge => attackPattern == BossAttackPattern.SecurityGuard || attackPattern == BossAttackPattern.FinalManager;
    public bool HoldsRoleRecovery => UsesRoleLunge;
    public Vector3 LockedProjectileAim => shotAim;
    public bool HasLockedProjectileAim => LocksProjectile && shotPrepared;
    public int PatternCycle => patternCycle;
    public BossAttackPhase AttackPhase => roleAction != null && HasAttackPattern ? roleAction.Phase switch
    {
        Chapter45RoleAction.ActionPhase.Warning => BossAttackPhase.Warning,
        Chapter45RoleAction.ActionPhase.Acting => BossAttackPhase.Attacking,
        Chapter45RoleAction.ActionPhase.Recovering => BossAttackPhase.Recovering,
        _ => BossAttackPhase.Approaching
    } : phase;

    public bool StationaryHighwayCargo => encounterId == "ch2-heavy-cargo" && vehicle &&
        vehicle.speed == 0f && vehicle.FormationApproachSpeed == 0f;
    public string PatternHint => StationaryHighwayCargo ? "boss.hint.stationaryCargo" :
        AttackPhase == BossAttackPhase.Recovering ? "boss.hint.recovery" : attackPattern switch
    {
        BossAttackPattern.MarketGuard => "boss.hint.guard",
        BossAttackPattern.MarketOwner => "boss.hint.owner",
        BossAttackPattern.IndoorMotorcycle => "boss.hint.motorcycle",
        BossAttackPattern.Tanker => "boss.hint.tanker",
        BossAttackPattern.HeavyCargo => "boss.hint.cargo",
        BossAttackPattern.TireGuard => "boss.hint.tire",
        BossAttackPattern.Chef => "boss.hint.chef",
        BossAttackPattern.DeliveryRider => "boss.hint.delivery",
        BossAttackPattern.SecurityGuard => "boss.hint.security",
        BossAttackPattern.Basketball => "boss.hint.basketball",
        BossAttackPattern.FinalManager => "boss.hint.manager",
        _ => ""
    };

    public void ResetPatternForRun()
    {
        patternStarted = shotPrepared = shotReleased = entranceConsumed = false;
        phase = BossAttackPhase.Approaching; phaseRemaining = 0; patternCycle = 0;
        roleAction = GetComponent<Chapter45RoleAction>();
    }
    public bool TryConsumeEntrance()
    {
        if (!showBossPresentation || entranceConsumed) return false;
        entranceConsumed = true; // Captured by the existing BossCombatant continuation participant.
        return true;
    }
    private void BeginPattern(Vector3 origin, Vector3 forward)
    {
        if (patternStarted) return;
        patternStarted = true; patternOrigin = origin;
        patternForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        if (patternForward.sqrMagnitude < .01f) patternForward = Vector3.forward;
        patternRight = Vector3.Cross(Vector3.up, patternForward);
        EnterPhase(BossAttackPhase.Warning, telegraphSeconds);
    }
    private void EnterPhase(BossAttackPhase next, float seconds)
    {
        phase = next; phaseRemaining = Mathf.Max(.05f, seconds);
        if (showBossPresentation && next == BossAttackPhase.Warning)
            GameAudioService.PlayAt(GameSound.Warning, transform.position);
    }
    private void AdvanceClock(float dt) => phaseRemaining -= Mathf.Clamp(dt, 0, .1f);

    public void PrepareProjectile(Vector3 aim)
    {
        if (!LocksProjectile) return;
        shotAim = aim; shotPrepared = true; shotReleased = false;
        EnterPhase(BossAttackPhase.Warning, Mathf.Max(.8f, telegraphSeconds));
    }
    public void ProjectileReleased()
    {
        if (!LocksProjectile) return;
        shotReleased = true; patternCycle++;
        EnterPhase(BossAttackPhase.Recovering, recoverySeconds);
    }

    // Called from EnemyEventController instead of its ordinary movement branch.
    // The endpoints are fixed at activation, never copied from the player's new lane.
    public bool TickEnemyPattern(EnemyEventController owner, PlayerScript player, float dt, Vector3 start, Vector3 target)
    {
        if (dt <= 0 || player == null || owner.RuntimeState == EnemyEventRuntimeState.Dead) return false;
        // The owner's original trigger is only 8 m away: at running speed its
        // opening would occur behind the shark. Telegraph on the visible approach
        // while retaining the authored activation collider and combat lifetime.
        if (owner.RuntimeState == EnemyEventRuntimeState.Waiting &&
            (attackPattern != BossAttackPattern.MarketOwner || !VisibleTo(player) ||
             (transform.position-player.transform.position).sqrMagnitude > anticipationDistance*anticipationDistance)) return false;
        if (LocksProjectile)
        {
            if (!shotPrepared || owner.RuntimeState != EnemyEventRuntimeState.Attacking) return false;
            AdvanceClock(dt);
            if (!shotReleased) return false; // The existing throw animation/coroutine owns release.
            if (attackPattern == BossAttackPattern.MarketGuard)
            {
                Vector3 previous = transform.position;
                transform.position = Vector3.MoveTowards(previous, start, Mathf.Max(.1f, patternMoveSpeed) * dt);
                owner.PlayBossPose((transform.position - previous).sqrMagnitude > .000001f, false);
            }
            else owner.PlayBossPose(false, false);
            return true;
        }
        if (attackPattern != BossAttackPattern.MarketOwner && attackPattern != BossAttackPattern.Chef) return false;
        BeginPattern(start, player.transform.forward); AdvanceClock(dt);
        bool chef = attackPattern == BossAttackPattern.Chef;
        Vector3 destination = chef ? (patternCycle % 2 == 0 ? target : start) : start;
        Vector3 before = transform.position;
        if (phase == BossAttackPhase.Warning)
        {
            if (!chef) transform.position = Vector3.MoveTowards(before, start, patternMoveSpeed * dt);
            if (phaseRemaining <= 0) EnterPhase(BossAttackPhase.Attacking, actionSeconds);
        }
        else if (phase == BossAttackPhase.Attacking)
        {
            if (chef) transform.position = Vector3.MoveTowards(before, destination, patternMoveSpeed * dt);
            else if (frontalLunge) transform.position = Vector3.MoveTowards(before, patternOrigin - patternForward * maximumAttackTravel, patternMoveSpeed * dt);
            if (phaseRemaining <= 0 && (!chef || (transform.position-destination).sqrMagnitude < .003f))
            { patternCycle++; EnterPhase(BossAttackPhase.Recovering, recoverySeconds); }
        }
        else if (phase == BossAttackPhase.Recovering)
        {
            if (!chef)
            {
                Vector3 retreat = patternOrigin + patternRight * recoveryOffset.x + patternForward * recoveryOffset.z;
                retreat.y = start.y;
                transform.position = Vector3.MoveTowards(before, retreat, patternMoveSpeed * dt);
            }
            if (phaseRemaining <= 0) EnterPhase(BossAttackPhase.Warning, telegraphSeconds);
        }
        owner.PlayBossPose((transform.position-before).sqrMagnitude>.000001f, phase==BossAttackPhase.Attacking);
        return true;
    }

    // Only supplies a bounded speed factor. The traffic controller still computes
    // shared group travel, following distance, lane placement and protected gaps.
    public float TrafficSpeedFactor(float dt, bool nearby)
    {
        if (StationaryHighwayCargo) return 0;
        if (attackPattern != BossAttackPattern.Tanker && attackPattern != BossAttackPattern.HeavyCargo || !nearby) return 1;
        BeginPattern(transform.position, transform.forward); AdvanceClock(dt);
        if (phaseRemaining <= 0)
        {
            if (phase == BossAttackPhase.Warning) EnterPhase(BossAttackPhase.Attacking, actionSeconds);
            else if (phase == BossAttackPhase.Attacking)
            {
                patternCycle++;
                EnterPhase(BossAttackPhase.Recovering, attackPattern == BossAttackPattern.HeavyCargo && patternCycle % 2 == 1 ? .65f : recoverySeconds);
            }
            else EnterPhase(BossAttackPhase.Warning, attackPattern == BossAttackPattern.HeavyCargo && patternCycle % 2 == 1 ? .8f : telegraphSeconds);
        }
        // A cargo warning/recovery must leave a real firing window. Moving the
        // whole row during both consumed the gap before the second pulse recovered.
        if (attackPattern == BossAttackPattern.HeavyCargo)
            return phase == BossAttackPhase.Attacking ? 1 : 0;
        return phase == BossAttackPhase.Attacking ? 1 : phase == BossAttackPhase.Warning ? .3f : .15f;
    }
    public float MotorcycleSpeedFactor(float dt)
    {
        if (attackPattern != BossAttackPattern.IndoorMotorcycle) return 1;
        BeginPattern(transform.position, transform.forward); AdvanceClock(dt);
        if (phaseRemaining <= 0)
        {
            if (phase == BossAttackPhase.Warning) EnterPhase(BossAttackPhase.Attacking, actionSeconds);
            else if (phase == BossAttackPhase.Attacking) { patternCycle++; EnterPhase(BossAttackPhase.Recovering, recoverySeconds); }
            else EnterPhase(BossAttackPhase.Warning, telegraphSeconds);
        }
        return phase == BossAttackPhase.Attacking ? 1 : 0;
    }
    public float RoleBeginRange(float fallback) => UsesRoleLunge ? maximumAttackTravel + 1.35f
        : attackPattern == BossAttackPattern.DeliveryRider ? Mathf.Min(fallback, maximumAttackTravel + 5) : fallback;
    public Vector3 RoleAttackTarget(Vector3 from, Vector3 target, Vector3 forward)
    {
        if (attackPattern == BossAttackPattern.DeliveryRider)
        {
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            float travel = Mathf.Clamp(Vector3.Dot(from-target,forward)+6, 0, maximumAttackTravel);
            return from-forward*travel; // Stay in the warned lane; never cut sideways at release.
        }
        if (!UsesRoleLunge) return target;
        Vector3 delta=Vector3.ProjectOnPlane(target-from,Vector3.up);
        return from+Vector3.ClampMagnitude(delta,maximumAttackTravel);
    }
    public float RoleAttackProgress(float t)
    {
        t=Mathf.Clamp01(t);
        if(attackPattern!=BossAttackPattern.FinalManager)return t;
        // The manager presses in two visible steps, with one contact latch for both.
        return t<.35f?t/.35f*.45f:t<.65f?.45f:.45f+(t-.65f)/.35f*.55f;
    }
    public float RoleApproachFactor(float age) => attackPattern == BossAttackPattern.FinalManager && Mathf.Repeat(age,1.1f)>.7f ? 0 : 1;
}
