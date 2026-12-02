using System;
using System.Collections.Generic;
using System.Linq;
using IndianOceanAssets.ShooterSurvival;
using UnityEngine;

// One owner schedules the feedback encounters and reserves their approach windows.
// Progress is authored in route metres; animations use the same game clock as traffic.
public sealed partial class HighwayChapter2Revision : MonoBehaviour
{
    public const float ChoiceAt = 358f, SecondLogAt = 365f;
    public const float BottleFrom = 1320f, BottleTo = 1402f;
    public const float CargoAt = 2302f;
    public const int LateDecisionRow = 9210;
    public const float LateDecisionSpawn = 1706f, LateDecisionFront = 1750f, LateDecisionGap = 16f;
    public static float BottleOffset(int wave,int lane)
    {
        if(wave==1&&lane==2||wave==2&&lane==0)return .32f;
        return 0;
    }
    public const float WorkHalfWidth=1.72f, WorkHalfLength=10f;
    public const float FireAt=43f, FireBodyLane=1.9f, FireInnerLane=-.45f, FireOuterLane=4.12f, FireContactHalfWidth=1.25f, FireFlameHalfWidth=.9f;
    const float FireFootprintMargin = .2f;
    public const float BottleFlightSeconds=2.05f, FlyingCarWindup=2.75f;
    // Both actors and the player share the straight bridge approach, before the toll fork.
    public const float FlyingCarStartAt=1870f, FlyingCarCrashAt=1929f, FlyingCarEndAt=1936f;
    public const float OvertakerRun=29f, CrashPartnerRun=20f;
    public static float FlightCameraWeight(float station)
        => Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(FlyingCarStartAt-15f,FlyingCarStartAt,station))
          * (1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(FlyingCarEndAt-13f,FlyingCarEndAt,station)));
    public static bool ReservesOppositeCrashTraffic(float playerStation,float start,float end)
        => In(playerStation,FlyingCarStartAt-55f,FlyingCarEndAt) &&
           HighwayExcavatorEncounter.TouchesSpan(start,end,FlyingCarCrashAt-36f,FlyingCarCrashAt+12f);
    public static int BottleSafeLane(int wave) => wave switch {0=>1,1=>0,2=>1,_=>2};
    public static bool FireHitsBody(float lane)=>Mathf.Abs(lane-FireBodyLane)<FireContactHalfWidth+FireFootprintMargin;
    public static bool FireHitsFlame(float lane)=>Mathf.Min(Mathf.Abs(lane-FireInnerLane),Mathf.Abs(lane-FireOuterLane))<FireFlameHalfWidth+FireFootprintMargin;
    public static float HealthVariation(int group, float lane) => Mathf.RoundToInt(lane) switch { 0=>1f,1=>2f,_=>5f };
    public static bool Reserved(float d, int roadChoice) => In(d, 22, 68) || In(d,PortalPitFrom-3f,PortalPitTo+3f) || In(d,169,216)
        || roadChoice==0 && In(d,368,432)
        || roadChoice==1 && (In(d,518,572)||In(d,718,773)||In(d,856,913))
        || In(d,TunnelFrom-5f,TunnelTo+10f) || In(d,1233,1306) || In(d,RainAt-3f,RainAt+116f)
        || roadChoice==1 && IsRoadsterMeeting(d) || In(d,831,862) || In(d,1477,1505) || In(d,1060,1155) || In(d,FlyingCarStartAt-9f,FlyingCarEndAt) || In(d,1310,1420) || In(d,1550,1601) || In(d,2260,2330);
    static bool In(float d, float a, float b) => d >= a && d <= b;
    HighwayChapter2Controller owner;
    HighwayRevisionAssets assets;
    HighwayVehicleEnemy cargo, sedan;
    Transform root, pit, crashPartner, fireSafe, cargoLaneCue, firstBalconyLight;
    Transform curveAccidentCue;
    readonly HashSet<Transform> groundedLateWrecks = new();
    HighwayFireCarVisual fireVisual;
    HighwayCruiserVisual cruiser;
    readonly List<(Renderer renderer,bool enabled)> guideState=new();
    bool guidesMuted;
    readonly Transform[] cargoDeckPaint=new Transform[2];
    float cargoFatalX, cargoFrontD;
    Material activeFirePaint;

    readonly List<HighwayRevisionMover> movers = new();
    readonly HashSet<int> played = new();
    readonly Dictionary<HighwayVehicleEnemy, Vector3> bodyScales = new();
    readonly Dictionary<HighwayVehicleEnemy, Vector2> footprints = new();
    readonly Dictionary<HighwayVehicleEnemy, Vector3> colliders = new();
    readonly Dictionary<Transform, float> policeHoodHeights = new();
    float clock, lastDistance;
    Vector3 previousPlayer;
    bool flameHit, firePreviewed;
    Transform fireInnerStripes, fireOuterStripes;
    Transform fireInnerMark, fireOuterMark, balcony, residentArm, residentElbow, residentHand;
    Quaternion residentArmBind, residentElbowBind;
    readonly Transform[] apartmentBalconySlots = new Transform[4];
    Transform cargoWayfinding;
    float balconyStarted = -10f;
    const float BottleThrowLead = .48f;
    Material dark, warning, bodyWhite, glass, concrete;
    public int MotorcycleWaves { get; private set; }
    public int BottleWaves { get; private set; }
    public int FixedLaunches { get; private set; }
    public float ChoiceStation => ChoiceAt;
    public bool SecondLogRequested { get; private set; }

    public void Prepare(HighwayChapter2Controller chapter)
    {
        DisposeNovember(); owner = chapter; assets = Resources.Load<HighwayRevisionAssets>("HighwayChapter2RevisionAssets");
        RestoreGuides();guideState.Clear();
        if (root)
        {
            CampaignRunContinuation.RetireHighwayRevisionRoot(root.gameObject, owner);
            root.gameObject.SetActive(false); Destroy(root.gameObject);
        }
        fireVisual?.Dispose();fireVisual=null;
        root = new GameObject("Chapter 2 feedback encounters").transform; root.SetParent(transform, false);
        movers.Clear(); played.Clear(); clock = 0; flameHit = firePreviewed = SecondLogRequested = false;
        MotorcycleWaves = BottleWaves = FixedLaunches = 0;
        lastDistance = 0; previousPlayer = owner.Player.transform.position;
        if(dark)Destroy(dark);if(warning)Destroy(warning);if(bodyWhite)Destroy(bodyWhite);if(glass)Destroy(glass);if(concrete)Destroy(concrete);
        dark = Material(new Color(.075f,.055f,.035f)); warning = Material(new Color(1f,.24f,.025f));
        bodyWhite=Material(new Color(.82f,.84f,.83f));glass=Material(new Color(.035f,.08f,.11f));concrete=Material(new Color(.45f,.46f,.42f));
        sedan = owner.Vehicles.FirstOrDefault(v => v.kind == HighwayVehicleKind.Sedan && v.body);
        cargo = owner.Vehicles.FirstOrDefault(v => v.Boss && v.Boss.encounterId == "ch2-heavy-cargo");
        PrepareDecisionRows();
        foreach (var v in owner.Vehicles)
        {
            if (v.Boss && v.Boss.encounterId == "ch2-tanker") v.Boss.showBossPresentation = false;
            if (v.body && !bodyScales.ContainsKey(v)) { bodyScales[v] = v.body.localScale; footprints[v]=v.footprint; if(v.ContactCollider is BoxCollider initial)colliders[v]=initial.size; }
            if (v.kind == HighwayVehicleKind.Police && v.body)
            {
                var panel = v.body.Find("Korean police livery/Blue hood panel");
                if (panel && policeHoodHeights.TryAdd(panel, panel.localPosition.y))
                    panel.localPosition += Vector3.up * .03f;
            }
            if (v.kind == HighwayVehicleKind.Bus && v.routeChoice == HighwayVehicleRoute.Jam && v.body)
            {
                // Undo only the authored cross-road stretch, not its length/height.
                float ratio = Mathf.Min(1f, 3.7f / Mathf.Max(.01f, footprints[v].x * 2));
                v.body.localScale = new Vector3(bodyScales[v].x * ratio, bodyScales[v].y, bodyScales[v].z);
                if (v.ContactCollider is BoxCollider box) { var s = colliders[v]; s.x *= ratio; box.size = s; }
                v.footprint = new Vector2(footprints[v].x * ratio, footprints[v].y);
            }
            if (v.Boss == null && !v.accidentFront && v.FormationApproachSpeed < 0 && v.group!=9209 && v.group!=LateDecisionRow)
                v.ApplyHealthVariation(HealthVariation(v.group, v.laneIndex));
            // The two legal channels after the 53% construction cutoff must not
            // both be covered by this wreck's long hull. Tuck it towards the closed left edge.
            if(v.group==4&&v.accidentFront&&v.kind==HighwayVehicleKind.Accident)
                v.UseEncounterLane(.72f);
            // Keep the actual tanker/escort pair together, without sealing the new right-hand passage.
            if(v.group==4&&!v.accidentFront&&Mathf.Abs(v.station-1266f)<.5f)
                v.UseEncounterLane(v.kind==HighwayVehicleKind.Tanker?0f:1f);
            // The long rear truck used to enter the right passage before its
            // left-hand work zone ended. Start its footprint after the rejoin.
            if(v.group==4&&v.kind==HighwayVehicleKind.Box&&Mathf.Abs(v.station-1284f)<.5f)
                v.station=v.Distance=1301f;
            ReplaceSpeedRaceCar(v);
            v.AlignVisualToRoad();
            if (v.kind == HighwayVehicleKind.Tanker && v.body) AddTankerReadability(v);
            // Admission reserves the actual selected route, atomically for the whole row.
            // Never pre-skip individual tanker escorts based on an unselected branch's beats.
            // Leave a short break in one repeating jam-only row; do not
            // remove escorts, bosses, fixed accidents or cars in speed mode.
            bool jamBreather=v.group==139&&v.routeChoice==HighwayVehicleRoute.Jam&&!v.accidentFront&&!v.Boss;
            if (jamBreather || v.group==1 || v.group==6 || (v!=cargo && Mathf.Abs(v.station-CargoAt)<45)) v.Skip();
        }
        var guidesRoot=GameObject.Find("Noryangjin_MapTool");
        if(guidesRoot)foreach(var r in guidesRoot.GetComponentsInChildren<Renderer>(true))
            if(r.name.StartsWith("ForkGuide_",StringComparison.Ordinal))
                guideState.Add((r,r.enabled));
        if(assets && assets.cutPaths!=null)for(int i=0;i<assets.cutPaths.Length;i++)
        {
            var t=owner.transform.Find(assets.cutPaths[i]);if(!t)continue;
            var filter=t.GetComponent<MeshFilter>();if(filter)filter.sharedMesh=assets.cutMeshes[i];
            var collider=t.GetComponent<MeshCollider>();if(collider)collider.sharedMesh=assets.cutMeshes[i];
        }
        PrepareDayPaint();
        PrepareCargo(); PrepareFire(); PreparePit(); PrepareBalcony(); PrepareRoadsideScenery();
        PrepareCurveAccidentCue();
        GroundLateWreck();
        WarmMovers(); PrepareNovember(); PrepareStaticBackground(); RegisterCheckpointRoot();
    }
    void PrepareDecisionRows()
    {
        // Jam alternate: gap on the weak sedan's left, fuel truck & aligned escort remain together on the right.
        var weak=owner.Vehicles.FirstOrDefault(v=>v.group==109&&v.routeChoice==HighwayVehicleRoute.Jam&&v.kind==HighwayVehicleKind.Sedan&&v.laneIndex==0);
        if(weak)
        {
            weak.group=9209;weak.station-=12f;weak.Distance=weak.station;
            weak.ApplyHealthVariation(.72f,.5f);
        }
        // Reuse three retired members of the old convoy (group 6), not a new spawn pool.
        // Two left targets in sequence; right tow truck is harder and pays more,
        // center remains a real passage. 18+18+72 equals the three authored coin budgets.
        var left=owner.Vehicles.Where(v=>v.group==6&&v.kind==HighwayVehicleKind.Police&&v.laneIndex==0).OrderBy(v=>v.station).Take(2).ToArray();
        var truck=owner.Vehicles.Where(v=>v.group==6&&v.kind==HighwayVehicleKind.Tow&&v.laneIndex==2).OrderBy(v=>v.station).FirstOrDefault();
        if(left.Length!=2||!truck)return;
        for(int i=0;i<2;i++)left[i].ConfigureReviewTraffic(LateDecisionRow,LateDecisionFront+i*LateDecisionGap,LateDecisionSpawn,3.4f,i==0?.09f:.075f,18);
        var shell=owner.Vehicles.FirstOrDefault(v=>v.kind==HighwayVehicleKind.Box&&v.body&&v.ContactCollider is BoxCollider);
        if(shell)truck.MakeTankerEscort(shell);
        truck.ConfigureReviewTraffic(LateDecisionRow,LateDecisionFront,LateDecisionSpawn,3.4f,1.35f,72);
    }
    void PrepareCurveAccidentCue()
    {
        curveAccidentCue=new GameObject("Curve accident warning on lane boundary").transform;
        curveAccidentCue.SetParent(root,false);
        var color=assets&&assets.flightDangerBorder?assets.flightDangerBorder:warning;
        float crash=HighwayChapter2Data.Value("crash4");
        for(int i=0;i<3;i++)
        {
            // Crosswise caution only; never paint a safe direction across
            // the construction closure or alter the physical contact zone.
            var cue=Surface(curveAccidentCue,"Amber curve approach marker",Vector3.zero,new Vector3(.25f,.025f,1.25f),color);
            PoseRoadMark(owner.Route,cue,crash-30f+i*2.75f,HighwayChapter2Data.Lane(.5f),false);
            cue.Rotate(0,-34f,0,Space.Self);
        }
        curveAccidentCue.gameObject.SetActive(false);
    }
    void GroundLateWreck()
    {
        owner.Route.Sample(2065f,false,out var center,out var fwd);
        Vector3 side=Vector3.Cross(Vector3.up,fwd);
        // Prefab variants at the same station can be inactive until roadside
        // scenery wakes. Match the actual renderer, including inactive variants.
        foreach(var at in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(at.gameObject.scene!=owner.gameObject.scene||at.name!="Model"||at.bounds.size.y<5.8f||at.bounds.size.x>4.5f)continue;
            Bounds before=at.bounds;
            Vector3 delta=before.center-center;
            if(Mathf.Abs(Vector3.Dot(delta,fwd))>7f||Mathf.Abs(Vector3.Dot(delta,side))>28f)continue;
            var fit=at.transform;
            while(fit&&fit.name!="HighwayProp_65") fit=fit.parent;
            if(!fit||!groundedLateWrecks.Add(at.transform))continue;
            // The imported mesh pivot is not its centre. Keep the original
            // roadside footprint and the lowest face at its pre-edit height.
            at.transform.rotation=Quaternion.AngleAxis(65f,side)*at.transform.rotation;
            Bounds after=at.bounds;
            Vector3 correction=Vector3.ProjectOnPlane(before.center-after.center,Vector3.up);
            correction.y=before.min.y-after.min.y;
            at.transform.position+=correction;
        }
    }
    void RestoreGuides()=>SetGuideQuiet(false);
    void SetGuideQuiet(bool quiet)
    {
        if(guidesMuted==quiet)return;
        guidesMuted=quiet;
        foreach(var state in guideState)if(state.renderer)state.renderer.enabled=!quiet&&state.enabled&&!hiddenOriginalPaint.Contains(state.renderer);
    }
    public void RegisterCheckpointRoot()
    {
        if(root)CampaignRunContinuation.TrackSpawn(root.gameObject,"highway-revision",owner);
    }
    Vector3 RegularSedanSize()
    {
        if(sedan==null || sedan.body==null)return new Vector3(2.1f,1.75f,4.4f);
        var size=LocalVisualBounds(sedan.body,sedan.transform).size;
        return size.x>1f && size.y>1f && size.z>2.8f ? size : new Vector3(2.1f,1.75f,4.4f);
    }
    void WarmMovers()
    {
        for (int i = 0; i < motorcyclePool.Length; i++)
            motorcyclePool[i] = CreateMover(null, "Fast motorcycle", MotorcycleColliderSize, HighwayRevisionMover.Motion.Motorcycle, i % HarleyFits.Length);
        for(int i=0;i<3;i++)CreateMover(sedan?sedan.body.gameObject:null,"Swerving collision car",RegularSedanSize(),HighwayRevisionMover.Motion.Zigzag);
        CreateMover(sedan?sedan.body.gameObject:null,"Opposite overtaking crash",RegularSedanSize(),HighwayRevisionMover.Motion.FlyingCar);
        for(int i=0;i<8;i++)CreateMover(assets?assets.bottle:null,"Apartment falling bottle",BottleSize,HighwayRevisionMover.Motion.Bottle);
        if(sedan){crashPartner=Visual(sedan.body.gameObject,root,"Opposite collision partner",RegularSedanSize());crashPartner.gameObject.SetActive(false);}
    }

    static Material Material(Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.color = color; return m;
    }
    void AddTankerReadability(HighwayVehicleEnemy v)
    {
        if (v.body.Find("Fuel danger smoke")) return;
        if (assets && assets.outline)
            foreach (var mesh in v.body.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!mesh.sharedMesh)continue;
                var go=new GameObject("Fuel red silhouette",typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(mesh.transform,false);
                go.GetComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterials=Enumerable.Repeat(assets.outline,mesh.sharedMesh.subMeshCount).ToArray();
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            }
        // This cue is anchored above the actual roof, independent of source model pivot/scale.
        // Unlike decorative idle smoke, it remains present inside the camera readability zone.
        var hull=LocalVisualBounds(v.body,v.body);var scale=v.body.lossyScale;
        float Axis(float f)=>Mathf.Max(.01f,Mathf.Abs(f));
        var roof=new Vector3(hull.center.x,hull.max.y+.32f/Axis(scale.y),hull.center.z);
        var smoke=Effect(assets ? assets.smoke : null,v.body,"Fuel danger smoke",roof,1);
        if(smoke)smoke.localScale=new Vector3(.9f/Axis(scale.x),.9f/Axis(scale.y),.9f/Axis(scale.z));
    }
    void PrepareCargo()
    {
        if (!cargo) return;
        // This is the near-entry gantry, not the later ChapterApproach destination board.
        cargoWayfinding=owner.transform.Find("HighwayChapter2_20260927/Rest stop approach");
        if(!cargoWayfinding)
        {
            var map=GameObject.Find("Noryangjin_MapTool");
            if(map)cargoWayfinding=map.transform.Find("HighwayChapter2_20260927/Rest stop approach");
        }
        if(cargoWayfinding)
        {
            // The last fork rejoins at 2320m. Put both 7.3m supports across the curved arrival deck.
            Pose(cargoWayfinding,2326f,0,0,false);
            cargoWayfinding.gameObject.SetActive(false);
        }
        cargo.speed = 0; cargo.FormationApproachSpeed = 0; cargo.station = cargo.Distance = CargoAt; cargo.laneIndex = 1;
        cargo.group = 9204; cargo.spawnAt = CargoAt - 85;
        cargo.routeChoice = HighwayVehicleRoute.Common;
        cargo.body.localScale = Vector3.Scale(bodyScales[cargo], new Vector3(2.25f, 1.8f, 2.65f));
        cargo.AlignVisualToRoad();
        if (cargo.ContactCollider is BoxCollider hull)
        {
            // Exact scaled footprint and contact, not an invisible oversized side hitbox.
            var bounds = LocalVisualBounds(cargo.body,cargo.transform);
            hull.center = bounds.center;
            hull.size = bounds.size;
            cargo.footprint = new Vector2(bounds.extents.x, bounds.extents.z);
        }
        cargoLaneCue=new GameObject("Cargo approach road treatment").transform;cargoLaneCue.SetParent(root,false);
        cargoFatalX=cargo.HalfWidth+.15f;
        cargoFrontD=CargoAt-cargo.HalfLength-.6f;
        for(int deck=0;deck<2;deck++)
        {
            var parent=new GameObject(deck==0?"Main deck cargo markings":"Bypass cargo markings").transform;
            parent.SetParent(cargoLaneCue,false);
            cargoDeckPaint[deck]=parent;
            bool bypass=deck!=0;
            for(int segment=0;segment<3;segment++)
            {
                float at=CargoAt-59f+segment*18f;
                var arrows=Arrows(parent,"Forward break-through chevrons",bodyWhite,true);
                PoseRoadMark(owner.Route,arrows,at,0,bypass);
            }
            BuildRoadStrip("Front stop line",cargoFrontD-.09f,cargoFrontD+.09f,-cargoFatalX,cargoFatalX,.03f,bodyWhite,parent,bypass);
            for(int side=-1;side<=1;side+=2)
            {
                float inner=side*cargoFatalX, outer=side*(cargoFatalX+1.7f);
                float left=Mathf.Min(inner,outer),right=Mathf.Max(inner,outer);
                BuildRoadStrip("No bypass paint",cargoFrontD-20,CargoAt+5,left,right,.025f,dark,parent,bypass);
                for(float at=cargoFrontD-19f;at<CargoAt+4;at+=2)
                    BuildRoadStrip("No bypass stripe",at,at+.40f,left,right,.032f,warning,parent,bypass,null,side*.6f);
                float wallOuter=inner+side*.65f;
                float a=Mathf.Min(inner,wallOuter),b=Mathf.Max(inner,wallOuter);
                BuildRoadStrip("Cargo side closure",cargoFrontD,CargoAt+5,a,b,.92f,concrete,parent,bypass);
                BuildRoadStrip("Cargo closure side",cargoFrontD,CargoAt+5,a,a,0,concrete,parent,bypass,.92f);
                BuildRoadStrip("Cargo closure side",cargoFrontD,CargoAt+5,b,b,.92f,concrete,parent,bypass,0);
                var cap=Surface(parent,"Closure front reflector",Vector3.zero,new Vector3(.65f,.92f,.025f),warning);
                Pose(cap,cargoFrontD,(a+b)*.5f,.46f,bypass);
            }
            parent.gameObject.SetActive(false);
        }
        cargoLaneCue.gameObject.SetActive(false);
    }
    void PrepareFire()
    {
        fireVisual=new HighwayFireCarVisual(root);
        owner.Route.Sample(FireAt,false,out var at,out var heading);
        fireVisual.Pose(at+Vector3.Cross(Vector3.up,heading)*FireBodyLane,Quaternion.LookRotation(heading));
        fireVisual.Show(true,0,0,false);
        activeFirePaint=NovemberMaterial(new Color(.95f,.075f,.035f));
        fireInnerMark=FireStrip(FireInnerLane,out fireInnerStripes);
        fireOuterMark=FireStrip(FireOuterLane,out fireOuterStripes);
        fireSafe=Arrows(root,"First fire safe passage chevrons",bodyWhite,true);
        PoseRoadMark(owner.Route,fireSafe,FireAt-5f,-4.12f,false);fireSafe.gameObject.SetActive(false);
    }
    Transform FireStrip(float lane,out Transform stripes)
    {
        var strip=new GameObject("Door flame contact strip").transform;
        strip.SetParent(root,false);PoseRoadMark(owner.Route,strip,FireAt,lane,false);
        float w=FireFlameHalfWidth;
        for(int side=-1;side<=1;side+=2)
        {
            for(int i=0;i<5;i++)
                Surface(strip,"Dashed flame boundary",new Vector3(side*(w-.04f),0,-2.16f+i*1.08f),new Vector3(.08f,.01f,.80f),warning);
            Surface(strip,"End boundary",new Vector3(0,0,side*2.56f),new Vector3(2*w-.16f,.01f,.08f),warning);
        }
        stripes=new GameObject("Active stripes").transform;stripes.SetParent(strip,false);
        for(int i=0;i<5;i++)
        {
            var p=Surface(stripes,"Flame hazard paint",new Vector3(0,0,-1.91f+i*.94f),new Vector3(1.72f,.01f,.27f),activeFirePaint);
            p.localRotation=Quaternion.Euler(0,17f,0);
        }
        strip.gameObject.SetActive(false);return strip;
    }
    static Transform Arrows(Transform parent,string name,Material mat,bool forward)
    {
        var root=new GameObject(name).transform;root.SetParent(parent,false);
        for(int i=0;i<2;i++)for(int side=-1;side<=1;side+=2)
        {
            var arm=Surface(root,"Chevron arm",new Vector3(side*.26f,0,1.2f*i),new Vector3(.15f,.032f,.72f),mat);
            arm.localRotation=Quaternion.Euler(0,(forward?-1:1)*side*48f,0);
        }
        return root;
    }
    static Transform Surface(Transform parent,string name,Vector3 pos,Vector3 size,Material mat)
    {
        var t=Cube(parent,name,size,mat);t.localPosition=pos;
        var r=t.GetComponent<Renderer>();r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return t;
    }
    readonly Dictionary<Transform,Transform> coneLandings=new();
    public void ShowConeLanding(Transform cone, Vector3 point)
    {
        if(!isActiveAndEnabled || !cone || !coneLandings.TryGetValue(cone,out var mark))return;
        mark.position=point+Vector3.up*.02f;
        mark.gameObject.SetActive(true);
    }
    public void HideConeLanding(Transform cone)
    {
        if(cone && coneLandings.TryGetValue(cone,out var mark) && mark)mark.gameObject.SetActive(false);
    }
    void PrepareConeLandings()
    {
        coneLandings.Clear();
        var vertices=new List<Vector3>();
        var indices=new List<int>();
        const int sides=32;
        for(int i=0;i<sides;i++)
        {
            float angle=i*Mathf.PI*2/sides;
            var axis=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            vertices.Add(axis*1.14f);vertices.Add(axis*1.30f);
            int a=2*i,b=2*((i+1)%sides);
            indices.AddRange(new[]{a,b,a+1,a+1,b,b+1});
        }
        var mesh=FinishMesh("Cone landing ring",vertices,indices);
        foreach(var cone in owner.thrownCones)
        {
            if(!cone)continue;
            var mark=MeshPart(root,"Thrown cone landing",mesh,warning);
            mark.gameObject.SetActive(false);coneLandings.Add(cone,mark);
        }
    }
    void PreparePit()
    {
        // Real recessed side walls/bottom. The editor installer cuts only this road deck's triangles.
        float at = HighwayChapter2Data.Value("workAt"), lane = HighwayChapter2Data.Lane(HighwayChapter2Data.Value("workLane"));
        // Put the existing workers on intact shoulder, not floating above the new opening.
        foreach(var worker in owner.workers)
        {
            if(!worker)continue;float d=owner.Route.NearestDistance(worker.position);
            GroundCrew(worker,d,lane+2.55f,true);
        }
        if(owner.workRoot)foreach(Transform prop in owner.workRoot)
        {
            float d=owner.Route.NearestDistance(prop.position);
            if(prop.name=="Traffic flagger")GroundCrew(prop,d,lane+2.55f,false);
            else if(prop.name.StartsWith("Taper cone",StringComparison.Ordinal))
            {
                var road=RoadAt(d,out var right);
                float across=Vector3.Dot(prop.position-road,right);
                if(Mathf.Abs(d-at)<=WorkHalfLength+.4f&&Mathf.Abs(across-lane)<2.15f)
                    Pose(prop,d,lane+(across>lane?2.15f:-2.15f),0,false);
                FitWorkCone(prop);
                GroundWorkCone(prop);
            }
            else if(prop.name=="LED arrow work truck")
            {
                Vector3 axle=RoadAt(d+4,out _)-RoadAt(d-4,out _);
                prop.rotation=Quaternion.LookRotation(-axle);
                var hull=LocalVisualBounds(prop,prop);
                prop.position+=prop.up*(Vector3.Dot(RoadAt(d,out _)-prop.position,prop.up)+.01f-hull.min.y);
                LightWorkArrow(prop);
            }
        }
        PrepareConeLandings();
        foreach(var cone in owner.thrownCones)if(cone)FitWorkCone(cone);
        if(owner.hole)foreach(Transform cone in owner.hole.transform)
            if(cone.name.StartsWith("Pothole cone",StringComparison.Ordinal))FitWorkCone(cone);
        pit = new GameObject("Cone closure deep excavation").transform; pit.SetParent(root,false); Pose(pit,at,lane,0,false);
        var gravel=GroundFinish(GroundPattern.Gravel,new Vector2(1.65f,10f));
        var wallFinish=GroundFinish(GroundPattern.Strata,new Vector2(6f,1f));
        var endFinish=new Material(wallFinish);
        novemberMaterials.Add(endFinish);
        endFinish.SetTextureScale("_BaseMap",Vector2.one);
        var bottom = Cube(pit,"Excavation bottom",new Vector3(3.3f,.2f,20f),gravel);bottom.localPosition=new Vector3(0,-2.6f,0);
        for(int s=-1;s<=1;s+=2)
        {
            // Unity's cube side faces rotate the UVs. Turn the +Z face into the trench on all four walls.
            var wall=Cube(pit,"Excavation exposed soil",new Vector3(20,2.6f,.2f),wallFinish);wall.localPosition=new Vector3(s*1.75f,-1.3f,0);
            wall.localRotation=Quaternion.Euler(0,-90f*s,0);
            var end=Cube(pit,"Excavation end face",new Vector3(3.5f,2.6f,.2f),endFinish);end.localPosition=new Vector3(0,-1.3f,s*10);
            if(s>0)end.localRotation=Quaternion.Euler(0,180,0);
        }
    }
    void GroundCrew(Transform actor,float station,float lane,bool fitWorker)
    {
        Pose(actor,station,lane,0,false);
        actor.rotation*=Quaternion.Euler(0,180,0);
        var animator=actor.GetComponentInChildren<Animator>(true);
        if(!animator || !animator.runtimeAnimatorController)return;
        var visual=actor.GetChild(0);
        var idle=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name.IndexOf("idle",StringComparison.OrdinalIgnoreCase)>=0);
        if(idle)
        {
            if(animator.isActiveAndEnabled && animator.HasState(0,Animator.StringToHash("idle")))
            {
                animator.Play("idle",0,0);animator.Update(0);
            }
            idle.SampleAnimation(animator.gameObject,0);
        }
        var baked=new Mesh();
        float low=float.PositiveInfinity,high=float.NegativeInfinity;
        foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // In this Generic rig, scale-aware baking produces renderer-local vertices.
            skin.BakeMesh(baked,true);
            foreach(var p in baked.vertices)
            {
                float y=visual.InverseTransformPoint(skin.transform.TransformPoint(p)).y;
                low=Mathf.Min(low,y);high=Mathf.Max(high,y);
            }
        }
        if(high<=low){Destroy(baked);return;}
        if(fitWorker)visual.localScale=Vector3.one*(2.05f/(high-low));
        visual.position+=Vector3.up*(actor.position.y+.01f-visual.TransformPoint(Vector3.up*low).y);
        if(fitWorker && throwLift==null && idle)
        {
            var attack=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name.EndsWith("attack_once",StringComparison.Ordinal));
            if(attack)
            {
                // Both workers use this fitted C02 rig. Bake its root-height curve once.
                throwLift=new float[17];
                var skins=visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var vertices=new List<Vector3>();
                for(int i=0;i<throwLift.Length;i++)
                {
                    attack.SampleAnimation(animator.gameObject,attack.length*i/(throwLift.Length-1));
                    float bottom=float.PositiveInfinity;
                    foreach(var skin in skins)
                    {
                        skin.BakeMesh(baked,true);baked.GetVertices(vertices);
                        var matrix=skin.transform.localToWorldMatrix;
                        foreach(var point in vertices)bottom=Mathf.Min(bottom,matrix.MultiplyPoint3x4(point).y);
                    }
                    throwLift[i]=actor.position.y+.016f-bottom;
                }
                idle.SampleAnimation(animator.gameObject,0);
            }
        }
        Destroy(baked);
    }

    float[] throwLift;
    internal float WorkerThrowLift(float time)
    {
        if(throwLift==null)return 0;
        float t=Mathf.Clamp01(time)*(throwLift.Length-1);
        int frame=Mathf.Min(Mathf.FloorToInt(t),throwLift.Length-2);
        return Mathf.Lerp(throwLift[frame],throwLift[frame+1],t-frame);
    }

    void GroundWorkCone(Transform cone)
    {
        var bounds=LocalVisualBounds(cone,cone);
        float top=float.NegativeInfinity;
        // Sample the feet on the cut deck, including the uphill corners of the rubber base.
        for(int i=0;i<4;i++)
        {
            var point=cone.TransformPoint(new Vector3((i&1)==0?bounds.min.x:bounds.max.x,bounds.min.y,(i&2)==0?bounds.min.z:bounds.max.z));
            foreach(var hit in Physics.RaycastAll(point+Vector3.up*2f,Vector3.down,4f,~0,QueryTriggerInteraction.Ignore))
                if(hit.collider is MeshCollider&&hit.collider.name.StartsWith("Main_",StringComparison.Ordinal))
                    top=Mathf.Max(top,hit.point.y);
        }
        if(float.IsNegativeInfinity(top))top=RoadAt(owner.Route.NearestDistance(cone.position),out _).y;
        cone.position+=Vector3.up*(top+.01f-cone.TransformPoint(bounds.min).y);
    }

    void LightWorkArrow(Transform truck)
    {
        // The arrow board shares a single textured mesh with the truck. Locate its upper face.
        var hull=LocalVisualBounds(truck,truck);
        Bounds board=default;bool found=false;
        foreach(var filter in truck.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!filter.sharedMesh||!filter.sharedMesh.isReadable)continue;
            var toTruck=truck.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            foreach(var vertex in filter.sharedMesh.vertices)
            {
                var p=toTruck.MultiplyPoint3x4(vertex);
                if(p.y<hull.max.y-hull.size.y*.15f)continue;
                if(found)board.Encapsulate(p);else {board=new Bounds(p,Vector3.zero);found=true;}
            }
        }
        if(!found||board.size.x<.6f)return;
        var leds=new GameObject("Amber left detour arrow").transform;leds.SetParent(root,false);
        leds.SetPositionAndRotation(truck.TransformPoint(new Vector3(board.center.x,board.center.y,board.max.z+.05f)),truck.rotation);
        var amber=Look5Lit(null,new Color(1f,.46f,.055f),2.4f);
        float width=Mathf.Min(board.size.x*.8f,2.2f);
        Surface(leds,"Charcoal LED face",new Vector3(0,-.44f,-.035f),
            new Vector3(width+.28f,Mathf.Max(.66f,board.size.y*.92f)+.88f,.025f),NovemberMaterial(new Color(.028f,.035f,.043f)));
        Surface(leds,"Arrow shaft",Vector3.down*.44f,new Vector3(width,.14f,.04f),amber);
        for(int sign=-1;sign<=1;sign+=2)
            Surface(leds,"Arrow head",new Vector3(width*.5f-.18f,sign*.16f-.44f,0),new Vector3(.54f,.14f,.045f),amber).localRotation=Quaternion.Euler(0,0,-sign*42f);
    }
    public bool RequestSecondLog(float distance)
    {
        if(SecondLogRequested || owner.RoadChoice != 0 || distance < SecondLogAt)return false;
        SecondLogRequested=true;return true;
    }
    public bool Protect(float meeting) => Reserved(meeting,owner.RoadChoice);
    internal bool ProtectTraffic(float meeting,int group)
        => !(group==4 && In(meeting,1233,1306)) && Protect(meeting);
    public float Constrain(PlayerScript player,float from,float to,float lane)
    {
        if(player==null||!owner.Running||player.currentHealth<=0||!TimeManager.isGameRunning||GameSpeed.ModalPaused)return to;
        to=ConstrainNovember(player,from,to,lane);
        if(player.currentHealth<=0)return from;
        float work=HighwayChapter2Data.Value("workAt");
        float workLane=HighwayChapter2Data.Lane(HighwayChapter2Data.Value("workLane"));
        if(HighwayExcavatorEncounter.TouchesSpan(from,to,work-WorkHalfLength,work+WorkHalfLength)&&Mathf.Abs(lane-workLane)<WorkHalfWidth)
        {player.DieFromFatalHazard(true,PlayerDamageCause.Hole);return from;}
        if(cargo && cargo.Active && !cargo.Dead && to>=cargoFrontD && from<CargoAt+5)
        {
            // Same lane coordinates on either selected toll deck. No bypass/shoulder exploit.
            if(Mathf.Abs(lane)>cargoFatalX){player.DieFromFatalHazard(false,PlayerDamageCause.Roadblock);return from;}
            cargo.Combat.ForceRowContact(player);
            if(!cargo.Dead)return Mathf.Max(from,cargoFrontD);
        }
        return to;
    }
    public void Tick(float dt)
    {
        if(!isActiveAndEnabled || !owner || !owner.Running || !TimeManager.isGameRunning || GameSpeed.ModalPaused)return;
        if(owner.Player.currentHealth<=0){HideTelegraphs();return;}
        clock+=dt; float d=owner.Route.Distance;
        bool cargoApproach=cargo&&cargo.Active&&!cargo.Dead&&d>=CargoAt-86;
        if(cargoLaneCue)cargoLaneCue.gameObject.SetActive(cargoApproach);
        if(cargoApproach)
        {
            for(int i=0;i<cargoDeckPaint.Length;i++)cargoDeckPaint[i].gameObject.SetActive(i==(owner.Route.OnBypass?1:0));
        }
        // Existing active vehicles can be delayed by braking. Do not let them spill into
        // a reserved dodge beat after their original admission prediction has changed.
        owner.RetireTrafficInRevisionWindow(d,this);
        TickFire(d);
        if(owner.Player.currentHealth<=0){HideTelegraphs();return;}
        TickBalcony();
        // Five separated motorcycle waves. Branch-only waves keep the +15% player rule untouched.
        Motorcycle(0,210,false); Motorcycle(1,560,true); Motorcycle(2,760,true); Motorcycle(4,900,true); Motorcycle(3,1592,false);
        SetGuideQuiet(cargoApproach);
        if(!played.Contains(10)&&d>=1060){played.Add(10);if(d<=1095)SpawnZigzag();}
        if(d>=FlyingCarStartAt && played.Add(11))SpawnFlyingCar();
        for(int i=0;i<4;i++)
            if(!played.Contains(20+i)&&d>=BottleFrom+i*20){played.Add(20+i);SpawnBottles(i);}
        if(cargo && cargo.Active)
        {
            if(!cargo.Dead&&played.Add(30))owner.ui?.Publish("중앙에서 화물차를 파괴하세요");
            cargo.Place(owner.Route,owner.Route.OnBypass);
        }
        bool showWayfinding=!cargo||cargo.Dead&&d>CargoAt+4;
        if(cargoWayfinding&&cargoWayfinding.gameObject.activeSelf!=showWayfinding)cargoWayfinding.gameObject.SetActive(showWayfinding);
        if(curveAccidentCue)
        {
            float crash=HighwayChapter2Data.Value("crash4");
            bool show=d>=crash-68f&&d<crash-25f;
            if(curveAccidentCue.gameObject.activeSelf!=show)curveAccidentCue.gameObject.SetActive(show);
        }
        TickNovember(d,dt);
        foreach(var mover in movers)if(mover&&mover.gameObject.activeSelf) mover.Step(dt,previousPlayer);
        previousPlayer=owner.Player.transform.position;lastDistance=d;
    }
    public static float FirePreviewStation(float speed,float scale) => FireAt-2.6f-speed*scale;
    void TickFire(float d)
    {
        if(fireVisual==null)return;
        bool active=d<58;
        // A brief pre-flash before the doors open; once active, the footprint is steady.
        float speed=owner.Player.ForwardMoveSpeed;
        if(d>=Mathf.Min(34,FirePreviewStation(speed,GameSpeed.Effective)-speed*Time.deltaTime))firePreviewed=true;
        bool preview=active && firePreviewed;
        fireInnerMark.gameObject.SetActive(preview);fireOuterMark.gameObject.SetActive(preview);
        fireSafe.gameObject.SetActive(preview);
        if(preview)
        {
            fireInnerStripes.gameObject.SetActive(d>=34);
            fireOuterStripes.gameObject.SetActive(d>=34);
        }
        if(!active){fireVisual.Show(false,clock,1,false);return;}
        float u=Mathf.SmoothStep(0,1,Mathf.Clamp01((d-25)/8f));
        bool flames=d>=34;
        fireVisual.Show(true,clock,u,flames);
        float lane=RouteFrame.Lane(owner.Player.transform.position,d);
        if(HighwayExcavatorEncounter.TouchesSpan(lastDistance,d,FireAt-2.6f,FireAt+2.6f))
        {
            if(FireHitsBody(lane)){owner.Player.DieFromFatalHazard(false,PlayerDamageCause.Traffic);return;}
            if(flames&&!flameHit&&FireHitsFlame(lane))
            {flameHit=true;owner.Player.ApplyDamage(owner.Player.MaxHealth*.5f,PlayerDamageCause.Other);}
        }
    }
    void Motorcycle(int id,float station,bool openOnly)
    {
        float release=station-54f;
        if(played.Contains(id)||owner.Route.Distance<release)return;played.Add(id);
        if((openOnly&&owner.RoadChoice!=1)||owner.Route.Distance>station+12)return;
        MotorcycleWaves++;
        int safe=id%3;
        for(int i=0;i<MotorcycleRows*2;i++)
        {
            var m=RentMotorcycle((id + i) % HarleyFits.Length);
            if(!m)continue;
            int row=i/2, lane=(safe+1+(i+row)%2)%3;
            float lead=23f+row*17f+(i%2)*3f;
            // Trailing pairs are slightly slower, so rows never catch each other.
            m.Begin(owner,HighwayRevisionMover.Motion.Motorcycle,station+lead,HighwayChapter2Data.Lane(lane),
                24f-row*.48f,0f,i*.59f+id);
        }
    }
    HighwayRevisionMover RentMotorcycle(int variant)
    {
        for (int i = variant; i < motorcyclePool.Length; i += HarleyFits.Length)
        {
            var rider = motorcyclePool[i];
            if (!rider || rider.gameObject.activeSelf) continue;
            rider.gameObject.SetActive(true);
            return rider;
        }
        // Overlapping waves can exhaust one variant before the pool is full.
        return NewMover(null, "Fast motorcycle", MotorcycleColliderSize);
    }
    void SpawnZigzag()
    {
        if(!sedan)return;owner.ui?.PublishWarning("차량 충돌! 빈 차로로");
        for(int i=0;i<3;i++)
        {
            var m=NewMover(sedan.body.gameObject,"Swerving collision car",RegularSedanSize());
            m.Begin(owner,HighwayRevisionMover.Motion.Zigzag,1110+(i/2)*20,(i%2==0?-1:1)*3.2f,10,1.5f+(i/2)*.8f,clock);
        }
    }
    void SpawnFlyingCar()
    {
        if(!sedan)return;
        var m=NewMover(sedan.body.gameObject,"Opposite overtaking crash",RegularSedanSize());
        if(!m)return;
        FixedLaunches++;owner.ui?.PublishWarning("반대편 추월 차량! 옆 차로를 확인하세요");
        float opposite=-HighwayChapter2Data.Value("laneWidth")*2-HighwayChapter2Data.Value("medianShoulder")*2-HighwayChapter2Data.Value("medianWidth");
        var partner=crashPartner;
        if(partner){partner.gameObject.SetActive(true);Pose(partner,FlyingCarCrashAt-CrashPartnerRun,opposite,RegularSedanSize().y*.5f+.15f,false);}
        m.Begin(owner,HighwayRevisionMover.Motion.FlyingCar,FlyingCarCrashAt-OvertakerRun,opposite,34,FlyingCarWindup,clock);
        m.SetCrashPartner(partner);
    }
    void PrepareBalcony()
    {
        balconyStarted=-10;
        var facadePrefab=Resources.Load<GameObject>("Highway/MeshyBalcony/balcony_facade");
        var atlas=facadePrefab ? Resources.Load<Texture2D>("Highway/MeshyBalcony/balcony_facade_albedo") : null;
        var facadeFinish=atlas ? Look5Lit(atlas,Color.white) : null;
        var ivory=Look5Lit(null,new Color(.84f,.77f,.63f));
        var limestone=Look5Lit(null,new Color(.68f,.59f,.47f));
        var windowGlass=Look5Lit(null,new Color(.28f,.39f,.43f));
        // Fill the gaps in the existing right-side apartment row with four shallow,
        // grounded facade annexes. Their balcony face stays off the drivable deck and ahead
        // of the portrait camera, even if the player is hugging the left lane.
        for(int wave=0;wave<apartmentBalconySlots.Length;wave++)
        {
            float approach=BottleFrom+wave*20+46f;
            owner.Route.Sample(approach,false,out var floor,out var heading);
            var roadRight=Vector3.Cross(Vector3.up,heading).normalized;
            var facade=new GameObject("Roadside apartment annex "+(wave+1)).transform;
            facade.SetParent(root,false);
            facade.SetPositionAndRotation(floor+roadRight*13f,Quaternion.LookRotation(-roadRight));
            apartmentBalconySlots[wave]=BuildBalconyFacade(facade,facadePrefab,facadeFinish,ivory,limestone,windowGlass);
        }
        balcony=new GameObject("Roadside apartment balcony").transform;balcony.SetParent(root,false);
        var resident=Resources.Load<GameObject>("Highway/Balcony/resident");
        if(!resident && assets)resident=assets.balconyResident;
        if(!BindResident(resident))BuildFallbackResident();
        residentArmBind=residentArm.localRotation;
        residentElbowBind=residentElbow.localRotation;
        var windowLight=Look5Lit(null,new Color(.92f,.73f,.41f),.18f);
        var facadeRoot=apartmentBalconySlots[0].parent;
        bool meshy=facadeRoot.Find("Meshy balcony facade");
        // Preview mesh rays put the rear wall at z=-2.828, behind the stone opening.
        firstBalconyLight=Surface(facadeRoot,"First throw lit window",
            meshy ? new Vector3(-1.24f,6.21f,-2.81f) : new Vector3(0,5.59f,-1.582f),
            meshy ? new Vector3(3.08f,2.65f,.018f) : new Vector3(1.97f,1.49f,.018f),windowLight);
        Surface(firstBalconyLight,"Casement trim",new Vector3(0,0,.51f),new Vector3(.042f,1.01f,.2f),bodyWhite);
        firstBalconyLight.gameObject.SetActive(false);
        balcony.gameObject.SetActive(false);
    }
    Transform StartBalcony(int wave)
    {
        Transform slot=apartmentBalconySlots[wave];
        balcony.SetPositionAndRotation(slot.position,slot.rotation);
        balcony.gameObject.SetActive(true);balconyStarted=clock;
        firstBalconyLight.gameObject.SetActive(wave==0);
        PoseResidentThrow(0f);
        return residentHand;
    }
    void TickBalcony()
    {
        if(!balcony||!balcony.gameObject.activeSelf)return;
        float age=clock-balconyStarted;
        if(age>BottleFlightSeconds+.34f){HideBalcony();return;}
        PoseResidentThrow(age);
    }
    void SpawnBottles(int wave)
    {
        float station=owner.Route.Distance, speed=owner.Player.ForwardMoveSpeed;
        if(station+2f>=BottleTo || speed<=0f)return;
        Transform throwingArm=null;
        int safe=BottleSafeLane(wave);
        for(int lane=0;lane<3;lane++)
        {
            if(lane==safe)continue;
            var m=NewMover(assets?assets.bottle:null,"Apartment falling bottle",BottleSize);
            if(!m)continue;
            // Two threats, one fully free lane. Aim freezes when the shadow appears.
            float offset=BottleOffset(wave,lane);
            float delay=Mathf.Min(BottleFlightSeconds+offset,(BottleTo-station)/speed);
            float impact=Mathf.Min(BottleTo,station+speed*delay);
            if(impact<=station+2f){m.gameObject.SetActive(false);continue;}
            if(!throwingArm)throwingArm=StartBalcony(wave);
            m.Begin(owner,HighwayRevisionMover.Motion.Bottle,impact,(lane-1)*HighwayChapter2Data.Value("laneWidth"),0,delay,clock);
            m.SetBottleThrow(throwingArm,BottleThrowLead+offset*.50f,offset*.76f);
        }
        if(throwingArm)BottleWaves++;
    }
    HighwayRevisionMover NewMover(GameObject prefab,string name,Vector3 size)
    {
        var mover=movers.FirstOrDefault(m=>m&&m.name==name&&!m.gameObject.activeSelf);
        if(mover)mover.gameObject.SetActive(true);return mover;
    }
    HighwayRevisionMover CreateMover(GameObject prefab,string name,Vector3 size,HighwayRevisionMover.Motion kind,int cruiserVariant=0)
    {
        bool isCruiser=kind==HighwayRevisionMover.Motion.Motorcycle;
        if(!isCruiser&&!prefab&&kind!=HighwayRevisionMover.Motion.Bottle)return null;
        var go=new GameObject(name);go.transform.SetParent(root,false);
        Transform harley = null;
        if(isCruiser)
        {
            harley = AddNovemberCruiser(go.transform,ref cruiserVariant);
        }
        else if(kind == HighwayRevisionMover.Motion.Bottle)
        {
            AddBottleVisual(go.transform);
        }
        else
        {
            var visual=Visual(prefab,go.transform,"Visual",size,kind==HighwayRevisionMover.Motion.Roadster&&roadsterPrefab ? -90f : 0f);
            visual.localPosition=Vector3.up*size.y*.5f;
            CenterAndGround(visual,go.transform);
        }
        var collider=go.AddComponent<BoxCollider>();collider.size=size;collider.center=Vector3.up*size.y*.5f;collider.isTrigger=true;
        if(kind==HighwayRevisionMover.Motion.Roadster || kind==HighwayRevisionMover.Motion.Zigzag || kind==HighwayRevisionMover.Motion.TunnelTraffic)
        {
            var visualBounds=LocalVisualBounds(go.transform,go.transform);
            if(visualBounds.size.sqrMagnitude>.01f){collider.size=visualBounds.size;collider.center=visualBounds.center;}
        }
        var body=go.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
        var mover=go.AddComponent<HighwayRevisionMover>();mover.PreparePool(kind,root,warning,assets ? assets.flightDangerZone : null,assets ? assets.flightDangerBorder : null);
        if (harley)
        {
            var fit = HarleyFits[cruiserVariant];
            mover.ConfigureMotorcycleTires(harley, fit.front, fit.rear, owner.Player.GetComponent<NoryangjinRoadHeightFollower>());
        }
        if(kind!=HighwayRevisionMover.Motion.Bottle && kind!=HighwayRevisionMover.Motion.FlyingCar)
            mover.PrepareHealthNumber(sedan ? sedan.healthNumber : null,kind==HighwayRevisionMover.Motion.Motorcycle?3.75f:size.y+.70f);
        movers.Add(mover);go.SetActive(false);return mover;
    }
    public static Bounds VisualBounds(Transform t)
    {
        var renderers=t.GetComponentsInChildren<Renderer>(true);var b=new Bounds(t.position,Vector3.zero);
        bool first=true;foreach(var r in renderers){if(r is ParticleSystemRenderer||r is TrailRenderer)continue;if(first){b=r.bounds;first=false;}else b.Encapsulate(r.bounds);}return b;
    }
    public static Bounds LocalVisualBounds(Transform body,Transform frame)
    {
        Bounds result=default;bool first=true;
        foreach(var mesh in body.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!mesh.sharedMesh)continue;var b=mesh.sharedMesh.bounds;
            for(int i=0;i<8;i++)
            {
                var corner=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                var p=frame.InverseTransformPoint(mesh.transform.TransformPoint(corner));
                if(first){result=new Bounds(p,Vector3.zero);first=false;}else result.Encapsulate(p);
            }
        }
        return result;
    }
    public static Transform Visual(GameObject prefab,Transform parent,string name,Vector3 size,float yaw=0f)
    {
        var wrapper=new GameObject(name).transform;wrapper.gameObject.SetActive(false);wrapper.SetParent(parent,false);
        var t=Instantiate(prefab,wrapper).transform;t.localPosition=Vector3.zero;t.localRotation=Quaternion.Euler(0,yaw,0);
        foreach(var c in t.GetComponentsInChildren<Collider>(true))c.enabled=false;
        foreach(var s in t.GetComponentsInChildren<MonoBehaviour>(true))s.enabled=false;
        foreach(var p in t.GetComponentsInChildren<ParticleSystem>(true))p.gameObject.SetActive(false);
        var b=LocalVisualBounds(t,wrapper);float factor=Mathf.Min(size.x/Mathf.Max(.01f,b.size.x),size.y/Mathf.Max(.01f,b.size.y),size.z/Mathf.Max(.01f,b.size.z));
        t.localScale*=factor;b=LocalVisualBounds(t,wrapper);t.localPosition-=b.center;t.gameObject.SetActive(true);wrapper.gameObject.SetActive(true);return wrapper;
    }
    public static Transform Cube(Transform parent,string name,Vector3 scale,Material material)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.GetComponent<Collider>().enabled=false;
        go.transform.SetParent(parent,false);go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;return go.transform;
    }
    static Transform Effect(GameObject prefab,Transform parent,string name,Vector3 local,float scale)
    {
        if(!prefab)return null;var fx=new GameObject(name).transform;fx.gameObject.SetActive(false);fx.SetParent(parent,false);fx.localPosition=local;fx.localScale=Vector3.one*scale;
        Instantiate(prefab,fx);
        foreach(var script in fx.GetComponentsInChildren<MonoBehaviour>(true))script.enabled=false;
        foreach(var p in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main=p.main;main.loop=true;main.playOnAwake=true;main.stopAction=ParticleSystemStopAction.None;main.useUnscaledTime=false;
            if(name.Contains("smoke")||p.name.ToLowerInvariant().Contains("smoke")){main.startSizeMultiplier*=.45f;main.startLifetimeMultiplier*=.65f;main.maxParticles=Mathf.Min(main.maxParticles,32);var emission=p.emission;emission.rateOverTimeMultiplier*=.55f;}
            p.Play();
        }
        fx.gameObject.SetActive(true);return fx;
    }
    Vector3 RoadAt(float d,out Vector3 right)
    {
        owner.Route.Sample(d,false,out var p,out var f);right=Vector3.Cross(Vector3.up,f);return p;
    }
    internal static void PoseRoadMark(HighwayRoute route,Transform marker,float d,float x,bool bypass)
    {
        route.Sample(d,bypass,out var center,out var forward);
        var tangent=route.Point(d+.5f,bypass)-route.Point(d-.5f,bypass);
        float height=PavementHeight(d,x,bypass)+.03f;
        marker.SetPositionAndRotation(center+Vector3.Cross(Vector3.up,forward)*x+Vector3.up*height,Quaternion.LookRotation(tangent));
    }
    void Pose(Transform t,float distance,float lane,float height,bool branch)
    {owner.Route.Sample(distance,branch,out var p,out var f);t.SetPositionAndRotation(p+Vector3.Cross(Vector3.up,f)*lane+Vector3.up*height,Quaternion.LookRotation(f));}
    public void HideTelegraphs()
    {
        HideBalcony();
        foreach(var m in movers)if(m)m.HideTelegraphs();
        foreach(var mark in coneLandings.Values)if(mark)mark.gameObject.SetActive(false);
        if(cargoLaneCue)cargoLaneCue.gameObject.SetActive(false);
        if(curveAccidentCue)curveAccidentCue.gameObject.SetActive(false);
        if(fireInnerMark)fireInnerMark.gameObject.SetActive(false);
        if(fireOuterMark)fireOuterMark.gameObject.SetActive(false);
        if(fireSafe)fireSafe.gameObject.SetActive(false);
    }
    void OnDisable(){HideTelegraphs();RestoreOverheads();RestoreGuides(); RestoreNovemberWeather();}
    void OnDestroy(){RestoreSharedInstancing();DisposeNovember();RestoreDayPaint();RestoreGuides();cruiser?.Dispose();fireVisual?.Dispose();if(dark)Destroy(dark);if(warning)Destroy(warning);if(bodyWhite)Destroy(bodyWhite);if(glass)Destroy(glass);if(concrete)Destroy(concrete);}
}
