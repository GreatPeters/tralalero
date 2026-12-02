using IndianOceanAssets.ShooterSurvival;
using UnityEngine;

// This fixed route encounter is intentionally separate from reusable highway traffic.
[DisallowMultipleComponent]
public sealed class HighwayExcavatorEncounter : MonoBehaviour
{
    public const float Station=340f, ArmAt=294f, EarlySeconds=1.5f, BodyContactDamageCap=.40f;
    public static float EarlierArmAt(float metresPerSecond)=>ArmAt-Mathf.Max(0,metresPerSecond)*EarlySeconds;
    float armAt=ArmAt, originalReveal=-1f;
    public static float ContactStation(float halfDepth) => Station-Mathf.Max(0f,halfDepth)-.5f;
    public const float BarrierFrom=334f, BarrierTo=346f, ClearHalfWidth=2.25f;
    public const float TrafficFrom=315f, TrafficTo=370f;
    [SerializeField] private NoryangjinBreakable target;
    [SerializeField] private Transform boom, stick, bucket;
    [SerializeField] private Vector3 boomLocalAxis=Vector3.right, stickLocalAxis=Vector3.right, bucketLocalAxis=Vector3.right;
    [SerializeField,Min(1f)] private float authoredHealth=4800f;
    bool restCached;
    Quaternion boomRest,stickRest,bucketRest;
    public bool Configured => target != null;
    public bool Cleared => Configured && target.Armed && !target.Alive;

    public void BeginRun()
    {
        if(!Configured) return;
        var visual=target.transform.Find("Chapter2Excavator");
        var tracks=visual ? visual.Find("TravelGearedTracks") : null;
        if(tracks)
        {
            var route=GetComponent<HighwayRoute>();
            route.Sample(Station,false,out var floor,out var heading);
            visual.rotation=Quaternion.LookRotation(heading)*Quaternion.Euler(-90f,0f,0f);
            visual.localScale=Vector3.one*.95f;
            // Both tread meshes are axis-aligned in this corrected frame. Their local
            // support planes remain available even with CPU mesh reads disabled on Android.
            var support=HighwayChapter2Revision.LocalVisualBounds(tracks,target.transform);
            visual.position+=Vector3.up*(floor.y-target.transform.TransformPoint(support.min).y);
        }
        target.contactDamage=true;
        target.Bind(null);
        target.ResetForRun();
        target.PlayerContactCapFraction=BodyContactDamageCap;
        float runSpeed=HighwayChapter2Data.Value("runSpeed");
        armAt=EarlierArmAt(runSpeed);
        var boss=target.GetComponent<BossCombatant>();
        if(boss)
        {
            if(originalReveal<0)originalReveal=boss.revealDistance;
            boss.revealDistance=originalReveal+(ArmAt-armAt);
            boss.ResetPatternForRun();
        }
        target.gameObject.SetActive(false);
        if(restCached){if(boom)boom.localRotation=boomRest;if(stick)stick.localRotation=stickRest;if(bucket)bucket.localRotation=bucketRest;return;}
        restCached=true;
        if(boom)boomRest=boom.localRotation;
        if(stick)stickRest=stick.localRotation;
        if(bucket)bucketRest=bucket.localRotation;
    }
    public void Tick(float station,float elapsed)
    {
        if(!Configured || station<armAt) return;
        if(!target.Armed)
        {
            target.gameObject.SetActive(true);
            target.ArmFixed(CampaignCombatRuntime.EnemyHealth(authoredHealth));
        }
        if(!target.Alive)return;
        float phase=Mathf.Sin(elapsed*2.2f);
        if(boom)boom.localRotation=boomRest*Quaternion.AngleAxis(phase*4f,boomLocalAxis);
        if(stick)stick.localRotation=stickRest*Quaternion.AngleAxis(phase*-5f,stickLocalAxis);
        if(bucket)bucket.localRotation=bucketRest*Quaternion.AngleAxis(phase*7f,bucketLocalAxis);
    }

    public bool ResolvePlayerContact(PlayerScript player) => Configured && target.TryResolvePlayerContact(player);

    public bool SuppressesTraffic(float from,float to,float halfLength,float playerDistance)
        => Configured && playerDistance<=TrafficTo && TouchesSpan(from,to,TrafficFrom-halfLength,TrafficTo+halfLength);
    public static bool TouchesSpan(float a,float b,float from,float to)
        => Mathf.Max(a,b)>=from && Mathf.Min(a,b)<=to;

    public static bool SideHit(float from,float to,float lateral)
        => Mathf.Abs(lateral)>=ClearHalfWidth && TouchesSpan(from,to,BarrierFrom,BarrierTo);
    public float Constrain(PlayerScript player,float current,float proposed,float lateral)
    {
        if(!Configured || player==null || player.currentHealth<=0 || !TimeManager.isGameRunning || GameSpeed.ModalPaused) return proposed;
        if(Cleared || Mathf.Max(current,proposed)<ArmAt)return proposed;
        if(SideHit(current,proposed,lateral))
        {
            player.DieFromFatalHazard(false,PlayerDamageCause.Roadblock);
            return current;
        }
        // Stop at first physical contact, not ahead of the excavator's damage footprint.
        float contact=ContactStation(target.halfDepth);
        if(proposed>=contact)return Mathf.Max(current,contact);
        return proposed;
    }
}
