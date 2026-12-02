using System.Collections.Generic;
using IndianOceanAssets.ShooterSurvival;
using UnityEngine;

// A water deer bounds across the road from the right shoulder to the left without stopping. It stays
// hidden until the shark is close, then runs at a speed chosen to reach the shark's current lane about
// when the shark arrives, so the read is "it is coming from the right: slip in behind it". A hit spins
// the shark's model and costs a share of max health (no instant death). Replaces the HighwayTraffic
// hazard behaviour on deer hazards; the hazard's own component, collider and warning line stay off.
public sealed class WaterDeerCrossing : MonoBehaviour
{
    public Transform deer;
    public float activateAhead = 46f, startLane = 11f, endLane = -11f;
    public float minSpeed = 3.2f, maxSpeed = 5.5f, damageFraction = .2f, hitRadius = 1.5f, spinSeconds = .8f;

    private PlayerScript player;
    private DeerHop hop;
    private float routeD, lane, speed, lastPd, playerSpeed = 7.8f;
    private bool active, done, hit;
    float jumpAge, jumpSide, rustleAge;
    bool shoulderWarned;
    float firstContactStation;
    const float HighwayHitRadius=1.26f;
    // Convert the first possible contact plane to authored route metres once per scene.
    // The road advances only about .78 world metres per station metre near this deer.
    static float FirstContactStation(HighwayRoute route,float at)
    {
        route.Sample(at,false,out var crossing,out var axis);
        float low=Mathf.Max(0,at-12f),high=at;
        float halfRoad=1.5f*HighwayChapter2Data.Value("laneWidth");
        for(int i=0;i<12;i++)
        {
            float d=(low+high)*.5f;
            route.Sample(d,false,out var center,out var heading);
            float leadingEdge=Vector3.Dot(center-crossing,axis)
                +halfRoad*Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up,heading),axis));
            if(leadingEdge < -HighwayHitRadius)low=d;else high=d;
        }
        return low;
    }
    public static float WarningDistance(float speed, float scale, float frameSeconds)
        => speed * scale * (1.2f + frameSeconds);
    Vector3 jumpPrevious;
    static readonly float JumpSeconds=.83f;
    public static float HighwayJumpLane(float side,float normalized,float width)
        => Mathf.Sign(side)*Mathf.Lerp(width*2.65f,width,Mathf.SmoothStep(0f,1f,Mathf.Clamp01(normalized)));
    void TickHighway(float dt,float pd)
    {
        if (GameSpeed.ModalPaused || dt <= 0f || player.currentHealth<=0) return;
        float trigger=routeD-Mathf.Max(5.8f, player.ForwardMoveSpeed*.92f);
        float scale=GameSpeed.Effective;
        float warningLead=WarningDistance(player.ForwardMoveSpeed,scale,Mathf.Max(Time.unscaledDeltaTime,dt/Mathf.Max(.01f,scale)));
        if (!shoulderWarned && !done && pd >= firstContactStation - warningLead && pd < routeD)
        {
            if(RouteFrame.PlayerOnBypass){done=true;return;}
            jumpSide=UnityEngine.Random.value<.5f?-1f:1f;
            shoulderWarned = true;
            if (hop) hop.enabled = false;
            PlaceHighwayJump(0);
            deer.gameObject.SetActive(true);
            HighwayChapter2Controller.Active?.feedback?.Dust(deer.position);
            GameAudioService.PlayAt(GameSound.Warning, deer.position);
        }
        if (shoulderWarned && !active && !done && pd < trigger)
        {
            rustleAge += dt;
            PlaceHighwayJump(0);
            deer.localRotation *= Quaternion.Euler(0, 0, 12f * Mathf.Sin(rustleAge * 17f));
        }
        if(shoulderWarned && !active && !done && pd>=trigger)
        {
            jumpAge=0f; active=true;
            if(hop)hop.enabled=false;
            PlaceHighwayJump(0f);
            jumpPrevious=deer.position;
            deer.gameObject.SetActive(true);
        }
        if(!active)return;
        jumpAge+=dt;
        float u=Mathf.Clamp01(jumpAge/JumpSeconds);
        PlaceHighwayJump(u);
        float laneNow=RouteFrame.Lane(player.transform.position,pd);
        float threshold=HighwayChapter2Data.Value("laneWidth")*.50f;
        bool outsideLane=jumpSide*laneNow>=threshold;
        if(!hit&&outsideLane&&HighwayOncomingTraffic.SweptContactSameDeck(jumpPrevious-player.transform.position,deer.position-player.transform.position,HighwayHitRadius))
        {
            hit=true;
            if(player.ApplyDamage(player.MaxHealth*.50f,PlayerDamageCause.Wildlife)>0)
            {
                var model=player.GetComponentInChildren<PlayerCosmeticCustomizer>(true)?.modelRoot;
                if(model){var spin=model.GetComponent<CosmeticHitSpin>()??model.gameObject.AddComponent<CosmeticHitSpin>();spin.Play(spinSeconds);}
            }
        }
        jumpPrevious=deer.position;
        if(jumpAge>=JumpSeconds+2.2f || pd>routeD+10f)
        {active=false;done=true;deer.gameObject.SetActive(false);}
    }
    void PlaceHighwayJump(float u)
    {
        RouteFrame.Sample(routeD,out var centre,out var heading);
        var right=Vector3.Cross(Vector3.up,heading);
        var lateral=HighwayJumpLane(jumpSide,u,HighwayChapter2Data.Value("laneWidth"));
        float collapse=Mathf.SmoothStep(0,1,Mathf.Clamp01((jumpAge-JumpSeconds)/.24f));
        transform.SetPositionAndRotation(centre+right*lateral+Vector3.up*(.15f+2.35f*Mathf.Sin(u*Mathf.PI)+.18f*collapse),Quaternion.LookRotation(-jumpSide*right));
        deer.localRotation=Quaternion.Euler(Mathf.Lerp(-24,25,u)*(1-collapse),0,78*collapse);
    }
    private readonly HashSet<ExtraHelpBuffScript> hitHelpers = new();

    // Speed that brings the deer from its start lane to the target lane in the time the shark needs to arrive.
    public static float CrossingSpeed(float fromLane, float targetLane, float aheadDistance, float sharkSpeed, float min, float max)
    {
        float seconds = Mathf.Max(.5f, aheadDistance / Mathf.Max(1f, sharkSpeed));
        return Mathf.Clamp((fromLane - targetLane) / seconds, min, max);
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerScript>();
        if (deer == null) { var h = GetComponentInChildren<DeerHop>(true); if (h != null) deer = h.transform; }
        if (deer != null) hop = deer.GetComponent<DeerHop>();
        var hazard = GetComponent<HighwayHazard>();
        if (hazard != null) { hazard.enabled = false; if (hazard.warning != null) hazard.warning.SetActive(false); }
        foreach (var c in GetComponents<Collider>()) c.enabled = false;
        routeD = RouteFrame.Available ? RouteFrame.NearestDistance(transform.position) : 0;
        firstContactStation=routeD;
        if(gameObject.scene.name=="HighWay" && HighwayChapter2Controller.Active?.Route is HighwayRoute route)
            firstContactStation=FirstContactStation(route,routeD);
        ResetForRun();
    }

    public void ResetForRun()
    {
        active = done = hit = shoulderWarned = false; rustleAge = 0; hitHelpers.Clear();
        if (deer != null) deer.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (player == null || deer == null || !TimeManager.isGameRunning || !RouteFrame.Available) return;
        float dt = Time.deltaTime * Mathf.Max(0, TimeManager.timeFactor);
        float pd = RouteFrame.PlayerDistance(player);
        if (pd < lastPd - 30) ResetForRun();
        if (dt > 0) playerSpeed = Mathf.Lerp(playerSpeed, Mathf.Clamp((pd - lastPd) / dt, 0, 20), .05f);
        lastPd = pd;
        if(gameObject.scene.name=="HighWay"){TickHighway(dt,pd);return;}

        if (!active && !done && pd >= routeD - activateAhead && pd < routeD)
        {
            if (RouteFrame.PlayerOnBypass) { done = true; return; }
            float target = RouteFrame.Lane(player.transform.position, pd);
            speed = CrossingSpeed(startLane, target, routeD - pd, playerSpeed, minSpeed, maxSpeed);
            lane = startLane; active = true;
            Place();
            deer.gameObject.SetActive(true);
            GameAudioService.Play(GameSound.Warning);
        }
        if (!active) return;

        lane -= speed * dt;
        Place();
        foreach (var helper in ExtraHelpBuffScript.ActiveHelpers)
            if (HelperHazardContact.Eligible(helper,player) && HelperHazardContact.Planar(helper.transform.position,deer.position,hitRadius))
                HelperHazardContact.Once(helper,player,hitHelpers,damageFraction);
        if (!hit)
        {
            var v = player.transform.position - deer.position; v.y = 0;
            if (v.magnitude < hitRadius)
            {
                hit = true; speed *= 1.6f; // startled, it bolts
                player.ApplyDamage(player.MaxHealth * damageFraction, PlayerDamageCause.Wildlife);
                var model = player.GetComponentInChildren<PlayerCosmeticCustomizer>(true)?.modelRoot;
                if (model != null)
                {
                    var spin = model.GetComponent<CosmeticHitSpin>();
                    if (spin == null) spin = model.gameObject.AddComponent<CosmeticHitSpin>();
                    spin.Play(spinSeconds);
                }
            }
        }
        if (lane <= endLane) { active = false; done = true; deer.gameObject.SetActive(false); }
    }

    private void Place()
    {
        RouteFrame.Sample(routeD, out var c, out var f);
        var right = Vector3.Cross(Vector3.up, f);
        transform.position = c + right * lane;
        if (hop != null) hop.heading = -right;
    }
}
