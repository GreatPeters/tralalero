using IndianOceanAssets.ShooterSurvival;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Bounded one-life actors. All high-speed player contacts are relative swept tests.
public sealed class HighwayRevisionMover : MonoBehaviour
{
    public static readonly HashSet<HighwayRevisionMover> Active = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetRegistry()=>Active.Clear();
    void OnEnable()=>Active.Add(this);
    void OnDisable()
    {
        Active.Remove(this);
        HideTelegraphs();
    }
    public void HideTelegraphs()
    {
        if(laneMarker)laneMarker.gameObject.SetActive(false);
        if(shadow)shadow.gameObject.SetActive(false);
        if(bottleEdgeCue)bottleEdgeCue.gameObject.SetActive(false);
        if(flightApproach)flightApproach.gameObject.SetActive(false);
        if(flightMarker)flightMarker.gameObject.SetActive(false);
        if(flightSource)flightSource.gameObject.SetActive(false);
        if(contactBurst)contactBurst.gameObject.SetActive(false);
        if(brakeSignal)brakeSignal.gameObject.SetActive(false);
        if(crashPartner)crashPartner.gameObject.SetActive(false);
    }
    public enum Motion { Motorcycle, Zigzag, FlyingCar, Bottle, Roadster, TunnelTraffic }
    public Motion Kind { get; private set; }
    public Vector3 LockedLaunchVelocity { get; private set; }
    public bool Launched { get; private set; }
    public float Health { get; private set; }
    public bool IsProjectileTarget => owner && Kind!=Motion.Bottle && (Kind!=Motion.FlyingCar||Launched);
    HighwayChapter2Controller owner;
    float station, lane, speed, delay, age, maxHealth, patternSeed;
    float avoidanceCenter, bottleHold, shadowDelay;
    BoxCollider hull;
    Collider projectileCollider;
    internal Collider ProjectileCollider => projectileCollider ? projectileCollider : projectileCollider=GetComponent<Collider>();
    Transform motorcycleVisual;
    Vector2 frontTire, rearTire;
    NoryangjinRoadHeightFollower roadSurface;
    Quaternion oldRotation;
    float hullStation;
    Vector3 oldPosition, flightOrigin, target;
    TMP_Text healthNumber;
    Image healthBacking;
    const float BottleHitRadius=1.25f;

    public void PrepareHealthNumber(TMP_Text reference,float height)
    {
        var numberRoot=new GameObject("Traffic HP",typeof(RectTransform),typeof(Canvas));
        numberRoot.layer=reference ? reference.gameObject.layer : gameObject.layer;
        var rect=numberRoot.GetComponent<RectTransform>();rect.SetParent(transform,false);
        rect.localPosition=Vector3.up*height;rect.sizeDelta=new Vector2(128,44);rect.localScale=Vector3.one*.016f;
        var canvas=numberRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
        var backdrop = new GameObject("HP backing", typeof(RectTransform), typeof(Image));
        backdrop.layer=numberRoot.layer;
        healthBacking=backdrop.GetComponent<Image>();healthBacking.rectTransform.SetParent(rect,false);
        healthBacking.sprite=HarborSettingsStyle.Rounded;healthBacking.type=Image.Type.Sliced;
        healthBacking.rectTransform.anchorMin=healthBacking.rectTransform.anchorMax=healthBacking.rectTransform.pivot=new Vector2(.5f,.5f);
        healthBacking.raycastTarget=false;healthBacking.color=new Color(.025f,.045f,.08f,.86f);
        var number=new GameObject("Remaining HP",typeof(RectTransform),typeof(TextMeshProUGUI));
        number.layer=numberRoot.layer;var child=number.GetComponent<RectTransform>();child.SetParent(rect,false);
        child.anchorMin=Vector2.zero;child.anchorMax=Vector2.one;child.offsetMin=child.offsetMax=Vector2.zero;
        healthNumber=number.GetComponent<TMP_Text>();
        healthNumber.raycastTarget=false;healthNumber.alignment=TextAlignmentOptions.Center;healthNumber.fontSize=36;
        healthNumber.fontStyle=FontStyles.Bold;healthNumber.color=Color.white;healthNumber.textWrappingMode=TextWrappingModes.NoWrap;
        if(reference){healthNumber.font=reference.font;healthNumber.fontSharedMaterial=reference.fontSharedMaterial;}
        healthNumber.outlineWidth=.27f;healthNumber.outlineColor=new Color32(18,25,32,255);
        EnemyHealthReadoutLayout.Register(this,(TextMeshProUGUI)healthNumber,healthBacking);
    }
    internal void RefreshHealthNumber()
    {
        if(!healthNumber || !healthNumber.isActiveAndEnabled || !healthNumber.canvas || !healthNumber.canvas.isActiveAndEnabled)return;
        int number=Mathf.CeilToInt(Health);
        if(number==displayedNumber)return;
        displayedNumber=number;
        healthNumber.SetText("{0:0}",number);
        healthNumber.ForceMeshUpdate();
    }
    int displayedNumber=int.MinValue;
    bool hit, crashed, branch;
    Transform shadow, bottleEdgeCue, flightMarker, flightSource, flightApproach;
    float flightMarkerUntil;
    Transform laneMarker, mergeArrow;
    bool aimLocked;
    public const float FlightRadius=1.45f;
    Material shadowMaterial;
    Transform crashPartner, throwingArm, brakeSignal, contactBurst;
    static Transform Accent(Transform parent,string name,Material material,Vector3 scale,Vector3 pos,Quaternion rotation)
    {
        var t=HighwayChapter2Revision.Cube(parent,name,scale,material);
        t.localPosition=pos;t.localRotation=rotation;
        var r=t.GetComponent<Renderer>();r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        return t;
    }
    public void SetCrashPartner(Transform partner)=>crashPartner=partner;
    public void SetBottleThrow(Transform arm,float hold,float shadowStart=0)
    {
        if(Kind!=Motion.Bottle)return;
        throwingArm=arm;bottleHold=Mathf.Clamp(hold,0,delay*.45f);
        shadowDelay=Mathf.Clamp(shadowStart,0,bottleHold);
        if(shadow&&shadowDelay>0)shadow.gameObject.SetActive(false);
        if(arm)transform.position=flightOrigin=arm.position;
    }
    static Transform WaveStyleMarker(Transform parent,string name,Material fill,Material border,float width,float depth)
    {
        var zone=new GameObject(name).transform;zone.SetParent(parent,false);
        Accent(zone,"Noryangjin danger fill",fill,new Vector3(width,.004f,depth),Vector3.zero,Quaternion.identity);
        const float edge=.13f;
        for(int sign=-1;sign<=1;sign+=2)
        {
            Accent(zone,"Edge",border,new Vector3(edge,.006f,depth),new Vector3(sign*(width-edge)*.5f,.003f,0),Quaternion.identity);
            Accent(zone,"Edge",border,new Vector3(width-2*edge,.006f,edge),new Vector3(0,.003f,sign*(depth-edge)*.5f),Quaternion.identity);
        }
        zone.gameObject.SetActive(false);
        return zone;
    }
    public void PreparePool(Motion kind,Transform parent,Material warning,Material flightFill=null,Material flightBorder=null)
    {
        Kind=kind;hull=GetComponent<BoxCollider>();oldRotation=transform.rotation;
        if(kind is Motion.Roadster or Motion.TunnelTraffic or Motion.Zigzag)
        {
            laneMarker=WaveStyleMarker(parent,"Incoming "+kind+" lane",flightFill?flightFill:warning,flightBorder?flightBorder:warning,2.4f,2.1f);
            if(kind==Motion.TunnelTraffic)
            {
                mergeArrow=new GameObject("Merge direction").transform;
                mergeArrow.SetParent(laneMarker,false);
                for(int side=-1;side<=1;side+=2)
                    Accent(mergeArrow,"Chevron",flightBorder?flightBorder:warning,new Vector3(.10f,.006f,.65f),
                        new Vector3(side*.19f,.006f,0),Quaternion.Euler(0,-side*40f,0));
            }
        }
        if(kind==Motion.FlyingCar)
        {
            brakeSignal=new GameObject("Overtaker visible hazard lamps").transform;brakeSignal.SetParent(transform,false);
            for(int side=-1;side<=1;side+=2)
            {
                Accent(brakeSignal,"Pulsing brake light",warning,new Vector3(.44f,.29f,.15f),new Vector3(side*.56f,1.16f,-1.76f),Quaternion.identity);
                Accent(brakeSignal,"Pulsing side hazard light",warning,new Vector3(.15f,.29f,.58f), new Vector3(side*.92f,1.17f,-1.26f),Quaternion.identity);
            }
            brakeSignal.gameObject.SetActive(false);
            contactBurst=new GameObject("Oncoming crash contact spark").transform;contactBurst.SetParent(parent,false);
            for(int j=0;j<6;j++)
                Accent(contactBurst,"Crack spark ray",warning,new Vector3(.11f,.1f,1.25f),Quaternion.Euler(-23f,60*j,0)*new Vector3(0,0,.95f),Quaternion.Euler(-23f,60*j,0));
            contactBurst.gameObject.SetActive(false);
            flightMarker=WaveStyleMarker(parent,"Fixed flight landing warning",flightFill?flightFill:warning,flightBorder?flightBorder:warning,2f*FlightRadius,8f);
            flightSource=WaveStyleMarker(parent,"Opposite collision warning",flightFill?flightFill:warning,flightBorder?flightBorder:warning,3.35f,10f);
            flightApproach=new GameObject("Cross-traffic approach chevrons").transform;flightApproach.SetParent(parent,false);
            for(int i=0;i<2;i++)for(int sign=-1;sign<=1;sign+=2)
                Accent(flightApproach,"Cross-traffic chevron",flightBorder?flightBorder:warning,new Vector3(.15f,.018f,.84f),
                    new Vector3(i*.7f,0,sign*.25f),Quaternion.Euler(0,90+sign*39f,0));
            flightApproach.gameObject.SetActive(false);
        }
        if(kind!=Motion.Bottle)return;
        shadow=GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;shadow.name="Bottle impact warning disc";
        var collider=shadow.GetComponent<Collider>();collider.enabled=false;shadow.SetParent(parent,false);
        shadowMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        shadowMaterial.SetFloat("_Surface",1f);shadowMaterial.SetFloat("_ZWrite",0f);
        shadowMaterial.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        shadowMaterial.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        shadowMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        shadowMaterial.SetOverrideTag("RenderType","Transparent");shadowMaterial.renderQueue=3000;
        shadowMaterial.SetColor("_BaseColor",new Color(1f,.28f,.08f,.55f));
        var disc=shadow.GetComponent<Renderer>();disc.sharedMaterial=shadowMaterial;
        disc.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;disc.receiveShadows=false;
        shadow.localScale=new Vector3(BottleHitRadius*2f,.008f,BottleHitRadius*2f);
        shadow.gameObject.SetActive(false);
        bottleEdgeCue=new GameObject("Bottle edge cue").transform;bottleEdgeCue.SetParent(parent,false);
        for(int sign=-1;sign<=1;sign+=2)
            Accent(bottleEdgeCue,"Inward-visible landing pointer",flightBorder?flightBorder:warning,new Vector3(.10f,.021f,.62f),
                new Vector3(0,0,sign*.20f),Quaternion.Euler(0,90+sign*42f,0));
        bottleEdgeCue.gameObject.SetActive(false);
    }
    public void Begin(HighwayChapter2Controller chapter,Motion kind,float at,float lateral,float velocity,float warning,float seed)
    {
        owner=chapter;Kind=kind;station=at;lane=lateral;speed=velocity;delay=warning;age=0;patternSeed=seed;
        branch=owner.Route.OnBypass;hit=crashed=Launched=aimLocked=false;bottleHold=shadowDelay=0;throwingArm=null;
        if(brakeSignal)brakeSignal.gameObject.SetActive(false);
        if(contactBurst)contactBurst.gameObject.SetActive(false);
        avoidanceCenter=(RouteFrame.Lane(owner.Player.transform.position,owner.Route.Distance)>=0?-1:1)*1.1f;
        maxHealth=Health=CampaignCombatRuntime.EnemyHealth(kind==Motion.Motorcycle?100:kind==Motion.TunnelTraffic?900:kind==Motion.Roadster?350:400);
        RefreshHealthNumber();
        hull=GetComponent<BoxCollider>();hull.enabled=kind!=Motion.Bottle;
        if(kind==Motion.Bottle)
        {
            owner.Route.Sample(station,branch,out var p,out var f);target=p+Vector3.Cross(Vector3.up,f)*lane+Vector3.up*.15f;
            flightOrigin=p+Vector3.Cross(Vector3.up,f)*22+Vector3.up*15;
            shadow.gameObject.SetActive(true);
            GroundMarker(shadow,station,lane,branch);
            if(bottleEdgeCue)
                bottleEdgeCue.SetPositionAndRotation(shadow.position-Vector3.Cross(Vector3.up,f)*Mathf.Sign(lane)*1.08f,
                    Quaternion.LookRotation(lane<0?-f:f));
            transform.position=flightOrigin;
        }
        else Place(station,lane);
        if(Kind==Motion.FlyingCar&&flightSource)
        {
            GroundMarker(flightSource,HighwayChapter2Revision.FlyingCarCrashAt-5f,lane,false);
            flightSource.gameObject.SetActive(true);
            if(flightApproach)
            {
                GroundMarker(flightApproach,owner.Route.Distance+17f,-2f,branch);
                flightApproach.gameObject.SetActive(true);
            }
        }
        if(laneMarker || kind==Motion.Motorcycle)
        {
            float lead=GameSpeed.Effective+Time.deltaTime;
            var route=owner.Route;
            // Hull extents are world metres. Project the advancing road cross-section into the
            // vehicle frame at the warning deadline before deciding if a late rental needs to wait.
            route.Sample(route.Distance+owner.Player.ForwardMoveSpeed*lead,branch,out var playerCenter,out var playerHeading);
            route.Sample(station-speed*Mathf.Max(0,lead-delay),branch,out var carCenter,out var carHeading);
            float crossProjection=Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up,playerHeading),carHeading));
            float nearest=Vector3.Dot(carCenter-playerCenter,carHeading)-crossProjection*HighwayChapter2Data.Value("laneWidth")*1.5f;
            if(nearest<=hull.size.z*.5f+Mathf.Abs(hull.center.z)+owner.TrafficPlayerRadius)
                delay=Mathf.Max(delay,lead);
            if(mergeArrow)
            {
                mergeArrow.gameObject.SetActive(Merges(patternSeed));
                mergeArrow.localRotation=Quaternion.Euler(0,Mathf.Sign(MergeDestination(lane)-lane)*90,0);
            }
            if(laneMarker)UpdateLaneMarker();
        }
        oldPosition=transform.position;oldRotation=transform.rotation;
    }
    void GroundMarker(Transform marker,float at,float across,bool bypass)
        => HighwayChapter2Revision.PoseRoadMark(owner.Route,marker,at,across,bypass);

    float ZigzagLane(float moving)
    {
        float sign=Mathf.Sign(lane);
        if(moving<.7f)return Mathf.Lerp(lane,avoidanceCenter+sign*.9f,moving/.7f);
        return Mathf.Clamp(avoidanceCenter+sign*(.9f+2f*Mathf.Abs(Mathf.Sin((moving-.7f)*1.75f))),-4.5f,4.5f);
    }
    void UpdateLaneMarker()
    {
        float d=owner.Route.Distance;
        float moving=Mathf.Max(0,age-delay), waiting=Mathf.Max(0,delay-age);
        float v=owner.Player.ForwardMoveSpeed;
        float toMeeting=Mathf.Max(0,(station-speed*moving-d+speed*waiting)/Mathf.Max(.1f,v+speed));
        float x=lane;
        if(Kind==Motion.TunnelTraffic) x=TunnelLane(Mathf.Max(0,age+toMeeting-delay));
        if(Kind==Motion.Zigzag) x=ZigzagLane(Mathf.Max(0,age+toMeeting-delay));
        GroundMarker(laneMarker,d+v*toMeeting,x,branch);
        laneMarker.gameObject.SetActive(station-speed*moving+hull.size.z*.5f+owner.TrafficPlayerRadius>=d);
    }
    static bool Merges(float seed) => Mathf.RoundToInt(seed)%4<=1;
    static float MergeDestination(float source) => source>1f?0f:HighwayChapter2Data.Value("laneWidth");
    float TunnelLane(float moving) => Merges(patternSeed)
        ? Mathf.Lerp(lane,MergeDestination(lane),Mathf.SmoothStep(0,1,(moving-1.15f)/1.35f)) : lane;

    public static float FlightLockAge(float windup,float effectiveScale)
        => Mathf.Max(0f,windup-.9f*effectiveScale);

    void LockFlight()
    {
        aimLocked=true;
        var route=owner.Route;
        route.Sample(HighwayChapter2Revision.FlyingCarCrashAt,false,out var center,out var heading);
        flightOrigin=center+Vector3.Cross(Vector3.up,heading)*lane+Vector3.up*.15f;
        route.Sample(route.Distance,branch,out var here,out var f);
        float across=Vector3.Dot(owner.Player.transform.position-here,Vector3.Cross(Vector3.up,f));
        float v=owner.Player.ForwardMoveSpeed;
        float releaseStation=route.Distance+v*Mathf.Max(0,delay-age);
        LockedLaunchVelocity=RouteInterceptVelocity(route,flightOrigin,releaseStation,branch,across,v,speed,
            out float intercept,out _,out var impactHeading);
        // The incoming car crosses from the opposing carriageway to the far shoulder.
        float vx=Vector3.Dot(LockedLaunchVelocity,Vector3.Cross(Vector3.up,impactHeading));
        float halfRoad=HighwayChapter2Data.Value("laneWidth")*1.5f+FlightRadius;
        float a=Mathf.Max(0,intercept+(-halfRoad-across)/Mathf.Max(.1f,vx));
        float b=Mathf.Max(a+.05f,intercept+(halfRoad-across)/Mathf.Max(.1f,vx));
        var mid=flightOrigin+LockedLaunchVelocity*((a+b)*.5f);
        float at=route.NearestDistance(mid);
        route.Sample(at,branch,out var road,out var axis);
        GroundMarker(flightMarker,at,Vector3.Dot(mid-road,Vector3.Cross(Vector3.up,axis)),branch);
        Vector3 normal=flightMarker.up;
        var tangent=Vector3.ProjectOnPlane(LockedLaunchVelocity,normal);
        flightMarker.rotation=Quaternion.LookRotation(tangent,normal);
        flightMarker.localScale=new Vector3(1f,1f,(b-a)*tangent.magnitude/8f);
        flightMarker.gameObject.SetActive(true);
        flightMarkerUntil=delay+b;
    }

    public void Step(float dt,Vector3 previousPlayer)
    {
        if(!isActiveAndEnabled||!owner||!owner.Running||owner.Player.currentHealth<=0||!TimeManager.isGameRunning||GameSpeed.ModalPaused)return;
        age+=dt;var player=owner.Player;
        if(Kind==Motion.Bottle)
        {
            if(throwingArm)
            {
                flightOrigin=throwingArm.position;
                if(age>=bottleHold)throwingArm=null; // launch position freezes when the hand lets go
            }
            float u=Mathf.Clamp01((age-bottleHold)/Mathf.Max(.01f,delay-bottleHold));
            // Shadow is shown for the entire flight; no retarget after warning.
            transform.position=Vector3.Lerp(flightOrigin,target,u)+Vector3.up*(Mathf.Sin(u*Mathf.PI)*3);
            if(age>bottleHold)transform.Rotate(Vector3.right,dt*220,Space.World);
            if(shadow)
            {
                shadow.gameObject.SetActive(age>=shadowDelay&&age<delay+.08f);
                if(bottleEdgeCue)
                    bottleEdgeCue.gameObject.SetActive(Mathf.Abs(lane)>.1f&&age>=shadowDelay&&age<delay);

            }
            if(age>=delay&&!hit)
            {
                hit=true;owner.feedback?.Dust(target);
                if(HighwayOncomingTraffic.SweptContactSameDeck(target-previousPlayer,target-player.transform.position,BottleHitRadius))
                {
                    float damage=player.ApplyDamage(player.MaxHealth*.2f,PlayerDamageCause.Other);
                    if(damage>0){var model=player.GetComponentInChildren<PlayerCosmeticCustomizer>(true)?.modelRoot;if(model){var spin=model.GetComponent<CosmeticHitSpin>()??model.gameObject.AddComponent<CosmeticHitSpin>();spin.Play(.65f);}}
                }
            }
            if(age>=delay+.35f)Retire();
        }
        else if(Kind==Motion.FlyingCar)
        {
            if(!aimLocked && age+dt>=FlightLockAge(delay,GameSpeed.Effective))LockFlight();
            if(age<delay)
            {
                if(brakeSignal)brakeSignal.gameObject.SetActive(age>=.18f&&age<.49f||age>=.72f&&age<1.03f);
                // The overtaker is faster than ambient northbound traffic and stays on that deck.
                float u=Mathf.Clamp01(age/delay);
                float stepOut=Mathf.Sin(u*Mathf.PI);
                Place(station+HighwayChapter2Revision.OvertakerRun*u,lane-Mathf.SmoothStep(0,1,stepOut)*4.4f);
                if(crashPartner)
                {
                    owner.Route.Sample(HighwayChapter2Revision.FlyingCarCrashAt-(1f-u)*HighwayChapter2Revision.CrashPartnerRun,false,out var partnerCentre,out var partnerHeading);
                    crashPartner.SetPositionAndRotation(partnerCentre+Vector3.Cross(Vector3.up,partnerHeading)*lane+Vector3.up*(GetComponent<BoxCollider>().size.y*.5f+.15f),Quaternion.LookRotation(partnerHeading));
                    if(age>delay-.5f)transform.position=Vector3.Lerp(transform.position,crashPartner.position,Mathf.Clamp01((age-delay+.5f)/.5f));
                }
            }
            else
            {
                if(!Launched)
                {
                    Launched=true;
                    if(flightSource)flightSource.gameObject.SetActive(false);
                    if(flightApproach)flightApproach.gameObject.SetActive(false);
                    if(brakeSignal)brakeSignal.gameObject.SetActive(false);
                    oldPosition=flightOrigin;
                    if(crashPartner)crashPartner.gameObject.SetActive(false);
                    if(contactBurst){contactBurst.position=flightOrigin+Vector3.up*.52f;contactBurst.gameObject.SetActive(true);}
                    owner.feedback?.Shatter(flightOrigin);
                }
                if(contactBurst&&contactBurst.gameObject.activeSelf)
                {
                    float flash=age-delay;contactBurst.localScale=Vector3.one*(1f+flash*2.8f);
                    if(flash>.28f)contactBurst.gameObject.SetActive(false);
                }
                // Velocity is written once. No player/route position is sampled during flight.
                transform.position=flightOrigin+LockedLaunchVelocity*(age-delay);
                transform.Rotate(new Vector3(120,180,45)*dt,Space.Self);
                Contact(previousPlayer,.35f,FlightRadius);
                if(flightMarker && flightMarker.gameObject.activeSelf)
                {
                    owner.Route.Sample(owner.Route.Distance,branch,out _,out var heading);
                    bool passed=Vector3.Dot(transform.position-player.transform.position,heading)<-FlightRadius;
                    if(age>=flightMarkerUntil || passed)flightMarker.gameObject.SetActive(false);
                }
                if(age>delay+3.5f)Retire();
            }
        }
        else
        {
            float moving=Mathf.Max(0,age-delay);
            float lateral=lane;
            if(Kind==Motion.Motorcycle)
            {
                // Irregular but bounded to the two occupied lanes; the safe lane changes per wave.
                lateral=lane+(.29f*Mathf.Sin(moving*2.15f+patternSeed)+.13f*Mathf.Sin(moving*4.3f+patternSeed));
            }
            else if(Kind==Motion.TunnelTraffic)
                lateral=TunnelLane(moving);
            else if(Kind==Motion.Zigzag)
            {
                if(moving>=.7f&&!crashed){crashed=true;owner.feedback?.Dust(transform.position);}
                lateral=ZigzagLane(moving);
            }
            if(laneMarker)UpdateLaneMarker();
            float nextStation=station-speed*moving;
            if(Kind==Motion.TunnelTraffic && owner.Revision && owner.Revision.RubbleBlocksTraffic &&
               HighwayExcavatorEncounter.TouchesSpan(hullStation,nextStation,314f-hull.size.z*.5f,318.1f+hull.size.z*.5f))
            {Retire();return;}
            Place(nextStation,lateral);
            if(moving>0 && !hit && SweptHullContact(previousPlayer,player.transform.position,owner.TrafficPlayerRadius))
            {
                hit=true;
                if(Kind==Motion.Motorcycle)owner.TryApplyFastTrafficImpact(player,player.MaxHealth*.2f);
                else player.ApplyDamage(player.MaxHealth*.3f,PlayerDamageCause.Traffic);
                Retire();
            }
            if(age>delay+18f || station-speed*moving<owner.Route.Distance-18)Retire();
        }
        oldPosition=transform.position;oldRotation=transform.rotation;
    }
    public static Vector3 InterceptVelocity(Vector3 from,Vector3 target,Vector3 velocity,float speed)
        =>(target+velocity*InterceptTime(from,target,velocity,speed)-from).normalized*speed;
    public static Vector3 RouteInterceptVelocity(HighwayRoute route,Vector3 from,float at,bool bypass,float lane,float forwardSpeed,float speed,
        out float seconds,out Vector3 impact,out Vector3 heading)
    {
        // 12 monotone evaluations at release give sub-4cm error at 34m/s. No per-frame aim.
        float low=.08f, high=3f;
        for(int i=0;i<12;i++)
        {
            float t=(low+high)*.5f;
            var next=ProjectedLane(route,at+forwardSpeed*t,bypass,lane,out _);
            if((next-from).sqrMagnitude>speed*speed*t*t)low=t;else high=t;
        }
        seconds=(low+high)*.5f;
        impact=ProjectedLane(route,at+forwardSpeed*seconds,bypass,lane,out heading);
        return (impact-from).normalized*speed;
    }
    static Vector3 ProjectedLane(HighwayRoute route,float at,bool bypass,float lane,out Vector3 heading)
    {
        route.Sample(at,bypass,out var floor,out heading);
        return floor+Vector3.Cross(Vector3.up,heading)*lane+Vector3.up*.37f;
    }
    public static float InterceptTime(Vector3 from,Vector3 target,Vector3 velocity,float speed)
    {
        var relative=target-from;float a=Vector3.Dot(velocity,velocity)-speed*speed,b=2*Vector3.Dot(relative,velocity),c=relative.sqrMagnitude;
        float disc=Mathf.Max(0,b*b-4*a*c);float intercept=Mathf.Abs(a)>.001f?(-b-Mathf.Sqrt(disc))/(2*a):c/Mathf.Max(.001f,-b);
        return Mathf.Clamp(intercept,.1f,3f);
    }
    void Place(float d,float lateral)
    {
        hullStation=d;
        owner.Route.Sample(d,branch,out var p,out var f);
        float lift=Kind==Motion.Motorcycle?0:.15f;
        transform.SetPositionAndRotation(p+Vector3.Cross(Vector3.up,f)*lateral+Vector3.up*lift,Quaternion.LookRotation(Kind==Motion.FlyingCar?f:-f));
        if (motorcycleVisual) GroundMotorcycle(d, lateral);
    }
    internal void ConfigureMotorcycleTires(Transform visual, Vector2 front, Vector2 rear, NoryangjinRoadHeightFollower surface)
    {
        motorcycleVisual = visual;
        frontTire = front;
        rearTire = rear;
        roadSurface = surface;
    }
    void GroundMotorcycle(float d, float lateral)
    {
        float Height(Vector2 tire)
        {
            // The motorcycle faces toward decreasing route distance.
            float stationAtTire = d - tire.y;
            float overlay = HighwayChapter2Revision.PavementHeight(stationAtTire, lateral - tire.x, branch);
            var point = transform.TransformPoint(new Vector3(tire.x, 0f, tire.y));
            if (overlay == 0f && roadSurface && roadSurface.TryProjectPosition(point, transform.forward, out var supported))
                return supported.y - roadSurface.FootOffset - point.y;
            return owner.Route.Point(stationAtTire, branch).y + overlay - point.y;
        }
        float front = Height(frontTire), rear = Height(rearTire);
        float wheelbase = frontTire.y - rearTire.y;
        float pitch = -Mathf.Atan2(front - rear, wheelbase) * Mathf.Rad2Deg;
        float height = Mathf.Lerp(rear, front, -rearTire.y / wheelbase);
        motorcycleVisual.SetLocalPositionAndRotation(Vector3.up * height, Quaternion.AngleAxis(pitch, Vector3.right));
    }
    public void ClearRubbleOverlap()
    {
        if(hull && hullStation+hull.size.z*.5f>=314f && hullStation-hull.size.z*.5f<=318.1f)Retire();
    }

    bool SweptHullContact(Vector3 before,Vector3 after,float radius)
    {
        Vector3 a=Quaternion.Inverse(oldRotation)*(before-oldPosition);
        Vector3 b=Quaternion.Inverse(transform.rotation)*(after-transform.position);
        // Clip the segment to the same deck before the horizontal Minkowski sum.
        float enter=0,exit=1;
        if(!ClipAxis(a.y,b.y,2f,ref enter,ref exit))return false;
        Vector3 start=Vector3.Lerp(a,b,enter)-hull.center,end=Vector3.Lerp(a,b,exit)-hull.center;
        var half=hull.size*.5f;
        bool Slab(float x,float z)
        {
            float lo=0,hi=1;
            return ClipAxis(start.x,end.x,x,ref lo,ref hi) && ClipAxis(start.z,end.z,z,ref lo,ref hi);
        }
        if(Slab(half.x+radius,half.z)||Slab(half.x,half.z+radius))return true;
        for(int x=-1;x<=1;x+=2)
        for(int z=-1;z<=1;z+=2)
        {
            var corner=new Vector3(x*half.x,0,z*half.z);
            if(HighwayOncomingTraffic.SweptContact(start-corner,end-corner,radius))return true;
        }
        return false;
    }
    static bool ClipAxis(float a,float b,float extent,ref float enter,ref float exit)
    {
        float delta=b-a;
        if(Mathf.Abs(delta)<.00001f)return Mathf.Abs(a)<=extent;
        float low=(-extent-a)/delta,high=(extent-a)/delta;
        enter=Mathf.Max(enter,Mathf.Min(low,high));exit=Mathf.Min(exit,Mathf.Max(low,high));
        return enter<=exit;
    }
    void Contact(Vector3 previousPlayer,float fraction,float radius)
    {
        if(hit)return;
        if(!HighwayOncomingTraffic.SweptContactSameDeck(oldPosition-previousPlayer,transform.position-owner.Player.transform.position,radius))return;
        hit=true;owner.Player.ApplyDamage(owner.Player.MaxHealth*fraction,PlayerDamageCause.Traffic);Retire();
    }
    void OnTriggerEnter(Collider other)
    {
        var bullet=other.GetComponentInParent<BulletScript>()??other.GetComponentInChildren<BulletScript>();
        ReceiveProjectile(bullet);
    }
    public bool ReceiveProjectile(BulletScript bullet)
    {
        if(Kind==Motion.Bottle||Kind==Motion.FlyingCar&&!Launched||hit||Health<=0||!owner||!TimeManager.isGameRunning||GameSpeed.ModalPaused)return false;
        if(bullet==null||!bullet.HasDamagePayload)return false;
        if(!bullet.TryClaimCombatHit(this))return true;
        float damage=Mathf.Min(Health,bullet.LaunchDamage+bullet.MaxHealthBonusDamage(maxHealth));
        if(damage<=0)return false;Health-=damage;RefreshHealthNumber();bullet.ReportEnemyDamage(this,damage);
        DamagePopupFX.Show(transform.position+Vector3.up*2,damage);
        if(Health<=0){owner.feedback?.Dust(transform.position);AccountProgressRuntime.EnemyDefeated(bullet.DirectPlayerOwner);Retire();}
        return true;
    }
    void Retire(){HideTelegraphs();gameObject.SetActive(false);}
    void OnDestroy(){if(laneMarker)Destroy(laneMarker.gameObject);if(contactBurst)Destroy(contactBurst.gameObject);if(flightApproach)Destroy(flightApproach.gameObject);if(bottleEdgeCue)Destroy(bottleEdgeCue.gameObject);if(flightSource)Destroy(flightSource.gameObject);if(flightMarker)Destroy(flightMarker.gameObject);if(shadow)Destroy(shadow.gameObject);if(shadowMaterial)Destroy(shadowMaterial);if(crashPartner)Destroy(crashPartner.gameObject);}
}
