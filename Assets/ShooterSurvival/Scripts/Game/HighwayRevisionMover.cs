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
        if(contactBurst)contactBurst.gameObject.SetActive(false);
        if(flightMarker)flightMarker.gameObject.SetActive(false);
        if(flightSource)flightSource.gameObject.SetActive(false);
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
    Vector3 oldPosition, flightOrigin, target;
    TMP_Text healthNumber;
    Camera healthCamera;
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
        healthCamera=Camera.main;
        EnemyHealthReadoutLayout.Register(this,(TextMeshProUGUI)healthNumber);
    }
    void RefreshHealthNumber()
    {
        if(!healthNumber)return;
        healthNumber.SetText("{0:0}",Mathf.CeilToInt(Health));
        healthNumber.ForceMeshUpdate();
    }
    void LateUpdate()
    {
        if(!healthNumber)return;
        if(!healthCamera)healthCamera=Camera.main;
        if(healthCamera)healthNumber.transform.parent.rotation=healthCamera.transform.rotation;
        EnemyHealthReadoutLayout.Update(owner ? owner.Player : null);
        if(!healthBacking)return;
        bool visible=Health>0&&healthNumber.enabled;
        healthBacking.enabled=visible;
        if(!visible)return;
        var bounds=EnemyHealthReadoutLayout.BackingBounds(healthNumber);
        var rect=healthBacking.rectTransform;
        rect.position=healthNumber.rectTransform.TransformPoint(bounds.center);
        rect.rotation=healthNumber.transform.rotation;
        rect.localScale=healthNumber.transform.localScale;
        rect.sizeDelta=new Vector2(bounds.size.x,bounds.size.y);
    }
    bool hit, crashed, branch;
    Transform shadow, bottleEdgeCue, flightMarker, flightSource, flightApproach;
    float flightMarkerUntil;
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
        if(arm)transform.position=flightOrigin=arm.TransformPoint(Vector3.forward*.66f);
    }
    static Transform WaveStyleMarker(Transform parent,string name,Material fill,Material border,float width,float depth)
    {
        var zone=new GameObject(name).transform;zone.SetParent(parent,false);
        Accent(zone,"Noryangjin danger fill",fill,new Vector3(width,.018f,depth),Vector3.zero,Quaternion.identity);
        const float edge=.13f;
        for(int sign=-1;sign<=1;sign+=2)
        {
            Accent(zone,"Edge",border,new Vector3(edge,.02f,depth),new Vector3(sign*(width-edge)*.5f,.015f,0),Quaternion.identity);
            Accent(zone,"Edge",border,new Vector3(width,.02f,edge),new Vector3(0,.015f,sign*(depth-edge)*.5f),Quaternion.identity);
        }
        zone.gameObject.SetActive(false);
        return zone;
    }
    public void PreparePool(Motion kind,Transform parent,Material warning,Material flightFill=null,Material flightBorder=null)
    {
        Kind=kind;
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
            flightMarker=WaveStyleMarker(parent,"Fixed flight landing warning",flightFill?flightFill:warning,flightBorder?flightBorder:warning,3.35f,5.8f);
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
        branch=owner.Route.OnBypass;hit=crashed=Launched=false;bottleHold=shadowDelay=0;throwingArm=null;
        if(brakeSignal)brakeSignal.gameObject.SetActive(false);
        if(contactBurst)contactBurst.gameObject.SetActive(false);
        avoidanceCenter=(RouteFrame.Lane(owner.Player.transform.position,owner.Route.Distance)>=0?-1:1)*1.1f;
        maxHealth=Health=CampaignCombatRuntime.EnemyHealth(kind==Motion.Motorcycle?100:kind==Motion.TunnelTraffic?900:kind==Motion.Roadster?350:400);
        RefreshHealthNumber();
        var box=GetComponent<BoxCollider>();box.enabled=kind!=Motion.Bottle;
        if(kind==Motion.Bottle)
        {
            owner.Route.Sample(station,branch,out var p,out var f);target=p+Vector3.Cross(Vector3.up,f)*lane+Vector3.up*.15f;
            flightOrigin=p+Vector3.Cross(Vector3.up,f)*22+Vector3.up*15;
            shadow.gameObject.SetActive(true);shadow.position=target;
            if(bottleEdgeCue)
                bottleEdgeCue.SetPositionAndRotation(target-Vector3.Cross(Vector3.up,f)*Mathf.Sign(lane)*1.08f+Vector3.up*.023f,
                    Quaternion.LookRotation(lane<0?-f:f));
            transform.position=flightOrigin;
        }
        else Place(station,lane);
        if(Kind==Motion.FlyingCar&&flightSource)
        {
            owner.Route.Sample(HighwayChapter2Revision.FlyingCarCrashAt-5f,false,out var incomingDeck,out var incomingDirection);
            flightSource.SetPositionAndRotation(incomingDeck+Vector3.Cross(Vector3.up,incomingDirection)*lane+Vector3.up*.15f,Quaternion.LookRotation(incomingDirection));
            flightSource.gameObject.SetActive(true);
            if(flightApproach)
            {
                // A direction cue, not a target indicator. Aim is still sampled
                // exactly once at launch; it is not promised by this paint.
                owner.Route.Sample(owner.Route.Distance+17f,branch,out var deck,out var heading);
                flightApproach.SetPositionAndRotation(deck-Vector3.Cross(Vector3.up,heading)*2.0f+Vector3.up*.17f,Quaternion.LookRotation(heading));
                flightApproach.gameObject.SetActive(true);
            }
        }
        oldPosition=transform.position;
    }
    public void Step(float dt,Vector3 previousPlayer)
    {
        if(!owner||owner.Player.currentHealth<=0||!TimeManager.isGameRunning||GameSpeed.ModalPaused)return;
        age+=dt;var player=owner.Player;
        if(Kind==Motion.Bottle)
        {
            if(throwingArm)
            {
                flightOrigin=throwingArm.TransformPoint(Vector3.forward*.66f);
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
                    owner.Route.Sample(HighwayChapter2Revision.FlyingCarCrashAt,false,out var crashCentre,out var crashHeading);
                    flightOrigin=crashCentre+Vector3.Cross(Vector3.up,crashHeading)*lane+Vector3.up*.15f;
                    // Constant-speed intercept at release, then immutable straight flight.
                    var route=owner.Route;
                    route.Sample(route.Distance,route.OnBypass,out var releaseCentre,out var releaseHeading);
                    float releaseLane=Vector3.Dot(player.transform.position-releaseCentre,Vector3.Cross(Vector3.up,releaseHeading));
                    // Only the release-time snapshot follows the road curve. The projectile never does.
                    LockedLaunchVelocity=RouteInterceptVelocity(route,flightOrigin,route.Distance,route.OnBypass,releaseLane,
                        player.ForwardMoveSpeed,speed,out float intercept,out var impact,out var impactHeading);
                    if(flightMarker)
                    {
                        flightMarker.SetPositionAndRotation(impact-Vector3.up*.19f,Quaternion.LookRotation(impactHeading));
                        flightMarker.gameObject.SetActive(true);flightMarkerUntil=delay+intercept+.12f;
                    }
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
                Contact(previousPlayer,.35f,1.45f);
                if(flightMarker&&age>=flightMarkerUntil)flightMarker.gameObject.SetActive(false);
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
            {
                // A staggered zipper. Only one car in each group commits to the merge;
                // the late car holds its lane rather than crossing the first car's escape path.
                int slot=Mathf.RoundToInt(patternSeed);
                bool merge=(slot%4)==1 || (slot%4)==0;
                if(merge)
                {
                    float laneWidth=HighwayChapter2Data.Value("laneWidth");
                    float dest=lane>1f?0f:laneWidth;
                    lateral=Mathf.Lerp(lane,dest,Mathf.SmoothStep(0,1,Mathf.Clamp01((moving-1.15f)/1.35f)));
                }
            }
            else if(Kind==Motion.Zigzag)
            {
                float sign=Mathf.Sign(lane);
                if(moving<.7f)lateral=Mathf.Lerp(lane,avoidanceCenter+sign*.9f,moving/.7f);
                else
                {
                    if(!crashed){crashed=true;owner.feedback?.Dust(transform.position);}
                    // Cars swerve away from the occupied side, meet bumper-to-bumper,
                    // then continuously bounce out. The far outside lane remains open.
                    lateral=Mathf.Clamp(avoidanceCenter+sign*(.9f+2f*Mathf.Abs(Mathf.Sin((moving-.7f)*1.75f))),-4.5f,4.5f);
                }
            }
            Place(station-speed*moving,lateral);
            if(moving>0)Contact(previousPlayer,Kind==Motion.Motorcycle?.2f:.3f,Kind==Motion.Motorcycle?1.03f:1.2f);
            if(age>delay+18f || station-speed*moving<owner.Route.Distance-18)Retire();
        }
        oldPosition=transform.position;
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
    {owner.Route.Sample(d,branch,out var p,out var f);transform.SetPositionAndRotation(p+Vector3.Cross(Vector3.up,f)*lateral+Vector3.up*.15f,Quaternion.LookRotation(Kind==Motion.FlyingCar?f:-f));}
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
    void Retire(){if(flightApproach)flightApproach.gameObject.SetActive(false);if(bottleEdgeCue)bottleEdgeCue.gameObject.SetActive(false);if(flightMarker)flightMarker.gameObject.SetActive(false);if(shadow)shadow.gameObject.SetActive(false);if(crashPartner)crashPartner.gameObject.SetActive(false);gameObject.SetActive(false);}
    void OnDestroy(){if(flightApproach)Destroy(flightApproach.gameObject);if(bottleEdgeCue)Destroy(bottleEdgeCue.gameObject);if(flightSource)Destroy(flightSource.gameObject);if(flightMarker)Destroy(flightMarker.gameObject);if(shadow)Destroy(shadow.gameObject);if(shadowMaterial)Destroy(shadowMaterial);if(crashPartner)Destroy(crashPartner.gameObject);}
}
