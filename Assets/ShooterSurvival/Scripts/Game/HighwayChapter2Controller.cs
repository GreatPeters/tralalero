using System;
using System.Collections.Generic;
using System.Linq;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;

[DefaultExecutionOrder(150)]
[DisallowMultipleComponent]
public sealed class HighwayChapter2Controller : MonoBehaviour
{
    [Serializable] public sealed class MysteryGate
    {
        public Transform root;
        public TMP_Text[] questions;
        public Transform[] icons;
        [NonSerialized] public bool claimed;
        [NonSerialized] internal bool pendingCoins, coinGrantInFlight, coinOutcomeUncertain;
        [NonSerialized] internal int pendingCoinAmount;
        [NonSerialized] internal float coinRetryDelay;
    }
    public HighwayChapter2UI ui;
    public HighwayChapter2Feedback feedback;
    public Transform[] oppositeCars = Array.Empty<Transform>();
    public Transform logTruck, singleLog, workRoot;
    public Transform[] workers = Array.Empty<Transform>(), thrownCones = Array.Empty<Transform>();
    public WaterDeerCrossing deer;
    public RoadPotholeHazard hole;
    public MysteryGate[] mysteryGates = Array.Empty<MysteryGate>();
    public Transform[] uniqueCards = Array.Empty<Transform>();
    public TMP_Text[] uniqueNames = Array.Empty<TMP_Text>();
    public SpriteRenderer[] uniqueIcons = Array.Empty<SpriteRenderer>();
    public Renderer[] tollRoof = Array.Empty<Renderer>();
    private readonly List<(Renderer renderer,Material[] original,Material[] blend,int[] colorIds,Color[] colors,bool wasEnabled)> canopyBlend=new();
    private MaterialPropertyBlock canopyProperties;
    private float lastCanopyOpacity=-1f;
    public HighwayUniquePickup[] exitPickups = Array.Empty<HighwayUniquePickup>();
    public Transform shieldAura;
    private readonly Transform[] choiceRows = new Transform[3];
    private readonly bool[] choiceDone = new bool[3];
    public int AddedBonusChoices { get; private set; }
    public float TollChoiceStation => S("tollAt") - 2f;
    public static float AddedBonusStation(int row) => row == 0 ? 850f : 1494f;
    public const float BonusPadHalfSpacing = 2.45f, BonusChoiceDeadZone = .85f;
    private const float BonusPadWidth = 2.55f, BonusPickupMargin = .35f;
    public static HighwayChapter2Controller Active { get; private set; }
    public HighwayRoute Route { get; private set; }
    public HighwayExcavatorEncounter Excavator { get; private set; }
    public HighwayChapter2Revision Revision { get; private set; }
    public PlayerScript Player { get; private set; }
    public IReadOnlyList<HighwayVehicleEnemy> Vehicles => vehicles;
    public IReadOnlyList<HighwayVehicleEnemy> ActiveVehicles => activeVehicles;
    public int RoadChoice { get; private set; } = -1;
    public int ExitChoice { get; private set; } = -1;
    public HighwayUniqueBonus LeftBonus { get; private set; }
    public HighwayUniqueBonus RightBonus { get; private set; }
    public HighwayUniqueBonus? GrantedBonus { get; private set; }
    public bool PopupPending => ui != null && ui.Pending;
    public bool Running { get; private set; }
    public bool RushActive => Route != null && HighwayChapter2Rules.IsRushSegment(Running,RoadChoice,Route.Distance,S("forkAt"),S("mergeAt"));
    // Rush keeps its 1.6x clock at X1. The player's forward boost is independent of the clock cap.
    public const float RushTimeScale = 1.6f;
    public float SpeedMultiplier => RushActive ? HighwayChapter2Rules.RushPlayerBoost : 1f;
    public bool LogActive { get; private set; }
    public HighwayPrimaryHazard PrimaryHazard { get; private set; }
    public int TankerChains { get; private set; }
    public int DestroyedVehicles { get; private set; }
    public int RandomBonuses { get; private set; }
    public int LogsReleased { get; private set; }
    public int ShieldBlocks { get; private set; }
    public int VehicleProjectileHits { get; private set; }
    public readonly List<string> Timeline = new();
    private HighwayVehicleEnemy[] vehicles = Array.Empty<HighwayVehicleEnemy>();
    private readonly HashSet<int> clearedAccidents = new();
    private readonly HashSet<HighwayVehicleEnemy> nearMissed = new();
    private readonly List<HighwayVehicleEnemy> moving = new();
    private readonly List<HighwayVehicleEnemy> activeVehicles=new();
    private readonly Dictionary<HighwayVehicleEnemy,int> authoredOrder=new();
    private readonly List<(float distance,int order,HighwayVehicleEnemy vehicle)> shotTargets=new();
    private void BindVehicles(bool reset)
    {
        vehicles=GetComponentsInChildren<HighwayVehicleEnemy>(true);
        authoredOrder.Clear(); activeVehicles.Clear();
        for(int i=0;i<vehicles.Length;i++)
        {
            var car=vehicles[i];
            authoredOrder.Add(car,i);
            car.Defeated=OnVehicleDefeated; car.ProjectileHit=OnProjectileHit;
            car.MembershipChanged=VehicleMembershipChanged;
            if(reset)car.ResetForRun();
            if(car.Active && !car.Dead)activeVehicles.Add(car);
        }
    }
    private void VehicleMembershipChanged(HighwayVehicleEnemy car)
    {
        if(!car.Active){activeVehicles.Remove(car);return;}
        // Preserve the authored tie order for damage and clearance snapshots.
        int order=authoredOrder[car], index=activeVehicles.Count;
        while(index>0 && authoredOrder[activeVehicles[index-1]]>order)index--;
        activeVehicles.Insert(index,car);
    }
    internal void RestoreTrafficMembership()
    {
        activeVehicles.Clear();
        foreach(var car in vehicles)if(car.Active && !car.Dead)activeVehicles.Add(car);
    }
    private readonly Dictionary<int,List<HighwayVehicleEnemy>> trafficSections=new();
    private readonly Dictionary<Vector2Int,List<HighwayVehicleEnemy>> trafficCells=new();
    private readonly List<List<HighwayVehicleEnemy>> usedSections=new();
    private float largestFootprint, longestHalfLength;
    private static int TrafficSection(float distance)=>Mathf.FloorToInt(distance/24f);
    private static Vector2Int TrafficCell(Vector3 p)=>new(TrafficSection(p.x),TrafficSection(p.z));
    private void IndexVehicle(HighwayVehicleEnemy car)
    {
        AddToIndex(trafficSections,TrafficSection(car.Distance),car);
        AddToIndex(trafficCells,TrafficCell(car.transform.position),car);
        largestFootprint=Mathf.Max(largestFootprint,car.footprint.magnitude);
        longestHalfLength=Mathf.Max(longestHalfLength,car.HalfLength);
    }
    private void AddToIndex<TKey>(Dictionary<TKey,List<HighwayVehicleEnemy>> index,TKey key,HighwayVehicleEnemy car)
    {
        if(!index.TryGetValue(key,out var list))index.Add(key,list=new List<HighwayVehicleEnemy>());
        if(list.Count==0)usedSections.Add(list);
        list.Add(car);
    }
    private readonly List<HighwayVehicleEnemy[]> trafficGroups = new();
    private readonly List<HighwayVehicleEnemy[]> activeTrafficGroups = new();
    private readonly List<HighwayVehicleEnemy[]> approachGroups = new();
    private readonly List<Vector2> occupiedTollLanes = new();
    private readonly HashSet<int> contactedTollGroups = new();
    private float passageRadius;
    internal float TrafficPlayerRadius=>Mathf.Max(0,passageRadius-.25f);
    private float elapsed, quietUntil;
    private float fastCollisionReadyAt;
    public const float FastCollisionGraceSeconds = .85f;
    private bool clockOwned, shieldReady, logDone, logReleased, logHit;
    private float logBegan, logStation, logLane, lastBounce, nextCone;
    private float logTruckDistance;
    private bool rainLogPass;
    internal bool RainLogCue => rainLogPass && LogActive && elapsed-logBegan<1.9f;
    internal float RainLogVisibility => !RainLogCue ? 0f :
        Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.25f,elapsed-logBegan)) *
        (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.35f,1.9f,elapsed-logBegan)));
    private BoxCollider logCollider;
    private Vector3 logCentreOffset, logBaseScale;
    private bool logScaleCached;
    private float logRadius = 1f, logHalfLength = 2.5f;
    private Collider playerCollider;
    private float[] oppositeDistances = Array.Empty<float>();
    private bool[] oppositeHeld = Array.Empty<bool>();
    private int[] oppositeOrder = Array.Empty<int>();
    private readonly List<float>[] oppositeLanes={new(),new(),new()};
    private Comparison<int> compareOpposite;
    private readonly List<Vector3> oppositeMedianEdge = new(), oppositeOuterEdge = new();
    private Vector2[] oppositeExtents = Array.Empty<Vector2>();
    private bool workContact;
    private readonly HashSet<ExtraHelpBuffScript> logHelpers = new(), workHelpers = new();
    private readonly Dictionary<Collider,Vector3> logContactPositions = new();
    private readonly List<ConeFlight> cones = new();
    const float ConeWindup=.28f;
    private Transform[] workerHands;
    private Animator[] workerAnimators;
    private float[] workerIdleHeights;
    static readonly int ThrowState=Animator.StringToHash("attack_once");
    private sealed class ConeFlight { public Transform hand; public Animator animator; public bool released; public Transform t; public Vector3 from, to; public float began; public bool hit; public readonly HashSet<ExtraHelpBuffScript> helpers = new(); }
    private struct Window { public float from, to; public HighwayPrimaryHazard kind; public int group; }
    private readonly List<Window> windows = new();
    private static float S(string key) => HighwayChapter2Data.Value(key);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Active = null;
    public static HighwayChapter2Controller For(PlayerScript player)
        => Active != null && player != null && Active.gameObject.scene == player.gameObject.scene ? Active : null;

    private void Awake()
    {
        if (gameObject.scene.name != "HighWay") { enabled = false; return; }
        Active = this; Route = GetComponent<HighwayRoute>();
        Excavator = GetComponent<HighwayExcavatorEncounter>();
        Player = FindFirstObjectByType<PlayerScript>();
        BindVehicles(false);
        if (ui != null) { ui.Chosen = Choose; ui.Cancelled = RestoreClock; }
    }

    private void Start()
    {
        if (!Running && enabled)
        {
            var scenery = GetComponent<HighwayChapter2Revision>() ?? gameObject.AddComponent<HighwayChapter2Revision>();
            scenery.PrepareStaticBackground();
        }
    }

    public void BeginRun()
    {
        if(Player){Player.DamageTaken-=OnPlayerDamaged;Player.DamageTaken+=OnPlayerDamaged;}
        Active = this; Running = true; elapsed = quietUntil = fastCollisionReadyAt = 0;
        RoadChoice = ExitChoice = -1; GrantedBonus = null; shieldReady = false;
        TankerChains = DestroyedVehicles = RandomBonuses = LogsReleased = ShieldBlocks = VehicleProjectileHits = 0;
        clearedAccidents.Clear(); contactedTollGroups.Clear(); nearMissed.Clear(); Timeline.Clear(); RestoreClock();
        GetComponent<EncounterPlacementController>()?.BeginNewRun();
        BindVehicles(true);
        trafficGroups.Clear();trafficGroups.AddRange(vehicles.GroupBy(v=>v.group).Select(g=>g.ToArray()));
        approachGroups.Clear();
        // Rows still enter atomically. Split their motion only so the faster left lane isn't slowed back to the row minimum.
        var truck=vehicles.FirstOrDefault(v=>v.kind==HighwayVehicleKind.Box&&v.body!=null&&v.ContactCollider is BoxCollider);
        foreach(var row in trafficGroups)
        {
            var escortFormation=new HashSet<HighwayVehicleEnemy>();
            foreach(var tanker in row)
            {
                if(!HighwayChapter2Rules.HasFuelExplosion(tanker.kind))continue;
                foreach(var neighbour in row)
                {
                    if(neighbour.routeChoice!=tanker.routeChoice||neighbour.Boss!=null||neighbour.accidentFront
                        ||HighwayChapter2Rules.HasFuelExplosion(neighbour.kind)
                        ||!HighwayChapter2Rules.IsTankerEscortSlot(tanker.station,tanker.laneIndex,neighbour.station,neighbour.laneIndex))continue;
                    if(neighbour.MakeTankerEscort(truck)){escortFormation.Add(tanker);escortFormation.Add(neighbour);}
                }
            }
            if(escortFormation.Count>0)
            {
                var formation=escortFormation.ToArray();
                // Preserve the left-lane boost while keeping escorts alongside the tanker, inside blast range.
                float approach=formation.Max(x=>HighwayChapter2Rules.ApproachSpeed(x.laneIndex,x.speed));
                foreach(var v in formation)v.FormationApproachSpeed=approach;
                approachGroups.Add(formation);
            }
            approachGroups.AddRange(row.Where(v=>!escortFormation.Contains(v)).GroupBy(v=>HighwayChapter2Rules.IsLeftmostApproaching(v.laneIndex,v.speed)).Select(g=>g.ToArray()));
        }
        SetTollCanopyOpacity(1f);
        Player.originalMoveSpeed = S("runSpeed");
        ui?.ResetForRun(); feedback?.Prepare(Player);
        PrepareBonusChoices();
        RebindNormalBonusPads();
        foreach (var gate in mysteryGates) { gate.claimed = gate.pendingCoins = gate.coinGrantInFlight = gate.coinOutcomeUncertain = false; gate.pendingCoinAmount = 0; gate.coinRetryDelay = 0; gate.root.gameObject.SetActive(true); }
        rainLogPass = false; logDone = logReleased = logHit = LogActive = false; logHelpers.Clear(); workHelpers.Clear();
        logCollider=singleLog!=null?singleLog.GetComponent<BoxCollider>():null;playerCollider=Player.GetComponent<Collider>();
        passageRadius = .25f + (playerCollider is CapsuleCollider capsule
            ? capsule.radius * Mathf.Max(Mathf.Abs(capsule.transform.lossyScale.x), Mathf.Abs(capsule.transform.lossyScale.z))
            : playerCollider ? playerCollider.bounds.extents.x : .7f);
        if (logCollider != null)
        {
            // The log model's pivot is on its bottom edge; roll it about the cylinder axis instead.
            if(!logScaleCached){logBaseScale=singleLog.localScale;logScaleCached=true;}
            singleLog.localScale=logBaseScale*HighwayChapter2Rules.LogSizeBoost;
            var scale = singleLog.lossyScale;
            logCentreOffset = Vector3.Scale(logCollider.center, scale);
            logRadius = Mathf.Min(logCollider.size.x * scale.x, logCollider.size.y * scale.y) * .5f;
            logHalfLength = logCollider.size.z * scale.z * .5f;
        }
        oppositeDistances = new float[oppositeCars.Length];
        oppositeHeld = new bool[oppositeCars.Length];
        oppositeOrder = Enumerable.Range(0, oppositeCars.Length).ToArray();
        PrepareOppositeDeck();
        for (int i = 0; i < oppositeDistances.Length; i++) oppositeDistances[i] = (i / 3) * S("oppositeGap") - S("trafficRecycleBehind");
        if (logTruck != null) logTruck.gameObject.SetActive(false);
        if (singleLog != null) singleLog.gameObject.SetActive(false);
        foreach (var cone in thrownCones) cone.gameObject.SetActive(false);
        workerHands=new Transform[workers.Length];workerAnimators=new Animator[workers.Length];
        for(int i=0;i<workers.Length;i++)
        {
            if(!workers[i])continue;
            workerAnimators[i]=workers[i].GetComponentInChildren<Animator>(true);
            workerHands[i]=workers[i].GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="RightHand");
        }
        cones.Clear(); nextCone = 0; workContact = false; deer?.ResetForRun();
        if (hole != null) { hole.gameObject.SetActive(false); hole.gameObject.SetActive(true); }
        BuildWindows();
        Excavator?.BeginRun();
        Revision = GetComponent<HighwayChapter2Revision>() ?? gameObject.AddComponent<HighwayChapter2Revision>();
        Revision.Prepare(this);
        workerIdleHeights=workers.Select(w=>w && w.childCount>0?w.GetChild(0).localPosition.y:0f).ToArray();
        // Post-toll cars can wait independently at their start. Keep the authored group ID for contact damage.
        float tollAt = S("tollAt");
        trafficGroups.Clear();
        trafficGroups.AddRange(vehicles.GroupBy(v => (v.group, individual: v.station >= tollAt && !v.Boss && !v.accidentFront ? v : null))
            .Select(g => g.ToArray()));
        approachGroups.Clear();
        foreach (var row in trafficGroups)
            approachGroups.AddRange(row.GroupBy(v => v.FormationApproachSpeed >= 0 ? 0 : HighwayChapter2Rules.IsLeftmostApproaching(v.laneIndex, v.speed) ? 1 : 2).Select(g => g.ToArray()));
    }

    private void BuildWindows()
    {
        windows.Clear();
        for (int i = 1; i <= 4; i++) windows.Add(new Window { from = S("crash" + i) - S("crashLead"), to = S("crash" + i) + S("crashTail"), kind = HighwayPrimaryHazard.Accident, group = i });
        windows.Add(new Window { from = S("swarmStart"), to = S("swarmEnd"), kind = HighwayPrimaryHazard.Swarm, group = 6 });
        windows.Add(new Window { from = S("logStart"), to = S("logEnd"), kind = HighwayPrimaryHazard.Log });
        windows.Add(new Window { from = S("deerAt") - S("deerLead"), to = S("deerAt") + S("deerTail"), kind = HighwayPrimaryHazard.Deer });
        windows.Add(new Window { from = S("holeAt") - S("holeLead"), to = S("holeAt") + S("holeTail"), kind = HighwayPrimaryHazard.Hole });
        windows.Add(new Window { from = S("workAt") - S("workLead"), to = S("workAt") + S("workTail"), kind = HighwayPrimaryHazard.Work });
    }

    public bool WindowEnabled(int group) => group != 2 && group != 3 || RoadChoice == 0;
    public bool UsesBranch(HighwayVehicleEnemy vehicle)
        => vehicle.routeChoice == HighwayVehicleRoute.Open || vehicle.routeChoice == HighwayVehicleRoute.Common && ExitChoice == 1 && vehicle.Distance >= S("tollAt");
    private bool RouteEnabled(HighwayVehicleEnemy vehicle)
        => vehicle.routeChoice == HighwayVehicleRoute.Common || vehicle.routeChoice == HighwayVehicleRoute.Jam && RoadChoice == 0 || vehicle.routeChoice == HighwayVehicleRoute.Open && RoadChoice == 1;

    private void Update()
    {
        if (!Running || Player == null || Route == null) return;
        // Only death/clear ends the chapter run. A pause (settings, app switch) used to set Running=false here,
        // and nothing restarted it, so forks, traffic and the open-road section stayed off after resuming.
        if (Player.currentHealth <= 0 || CanvasScript.isGameOver) { Running = false; HideTelegraphs(); Revision?.EndNovemberEffects(); ui?.SetRush(false); GameSpeed.SetSectionScale(1f); RestoreClock(); return; }
        if (!TimeManager.isGameRunning) return;
        GameSpeed.SetSectionScale(RushActive ? Mathf.Min(RushTimeScale, 2f / GameSpeed.UserScale) : 1f);
        float dt = Time.deltaTime * Mathf.Max(0, TimeManager.timeFactor);
        if (dt <= 0) return;
        elapsed += dt;
        float pd = Route.Distance;
        if (RoadChoice < 0 && pd >= (Revision != null ? Revision.ChoiceStation : S("forkAt") - S("popupAhead")) && !PopupPending) OpenChoice(false);
        ui?.SetRush(RushActive);
        for (int i = 0; i < choiceRows.Length; i++)
        {
            float at = i == 2 ? TollChoiceStation : AddedBonusStation(i);
            var row = choiceRows[i];
            bool show = !choiceDone[i] && pd >= at - (i == 2 ? 45f : 48f) && pd <= at;
            if (row && row.gameObject.activeSelf != show) row.gameObject.SetActive(show);
        }
        PrimaryHazard = HighwayPrimaryHazard.None;
        foreach (var window in windows) if (WindowEnabled(window.group) && pd >= window.from && pd <= window.to) PrimaryHazard = window.kind;
        // The rubble stops the player at 309m. Reveal the next threat only
        // after that block clears, but before the camera leaves the tunnel.
        if (!Revision || !Revision.WaitingForRubble || pd >= HighwayChapter2Revision.TunnelCollapse + 1f) Excavator?.Tick(pd,elapsed);
        TickLog(dt); TickWorkers(dt); TickBonuses(dt); TickOpposite(dt); TickTraffic(dt); Revision?.Tick(dt);
        if (shieldAura != null)
        {
            shieldAura.gameObject.SetActive(shieldReady);
            shieldAura.position = Player.transform.position + Vector3.up * 1.1f;
        }
        float canopyDelta=pd-(S("tollAt")+S("crashQueueGap"));
        float roofWindow=S("tollRoofHide");
        // The elevated camera trails the player, so the roof still occludes
        // the foreground after the player has passed the midpoint.
        float opacity=Mathf.Max(Mathf.InverseLerp(-roofWindow+4f,-roofWindow-3f,canopyDelta),
            Mathf.InverseLerp(roofWindow+9f,roofWindow+18f,canopyDelta));
        SetTollCanopyOpacity(opacity);
    }

    private void LateUpdate()
    {
        if(!Running)return;
        if(Revision && workerIdleHeights!=null && Route.Distance>=S("workAt")-S("workLead")-15f &&
           Route.Distance<=S("workAt")+S("workTail")+30f)
        {
            for(int i=0;i<workerAnimators.Length;i++)
            {
                var anim=workerAnimators[i];if(!anim)continue;
                var state=anim.GetCurrentAnimatorStateInfo(0);
                var model=workers[i].GetChild(0);var position=model.localPosition;
                position.y=workerIdleHeights[i]+(state.shortNameHash==ThrowState?Revision.WorkerThrowLift(state.normalizedTime):0);
                model.localPosition=position;
            }
            // Animator evaluates after Update. Sample the presented hand on the release frame.
            foreach(var cone in cones)
                if(cone.hand && (!cone.released || cone.began==elapsed))cone.t.position=cone.from=cone.hand.position;
        }
    }

    private void SetTollCanopyOpacity(float opacity)
    {
        if(canopyBlend.Count==0)
        {
            canopyProperties=new MaterialPropertyBlock();
            foreach(var r in tollRoof)
            {
                if(!r)continue;
                var authored=r.sharedMaterials;
                var fade=new Material[authored.Length];var ids=new int[fade.Length];var colors=new Color[fade.Length];
                for(int i=0;i<fade.Length;i++)
                {
                    var m=authored[i];
                    if(!m || !m.HasProperty("_Surface") || !m.HasProperty("_BaseColor"))continue;
                    var t=new Material(m);
                    t.SetFloat("_Surface",1);t.SetFloat("_Blend",0);t.SetFloat("_ZWrite",0);
                    t.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    t.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    t.SetOverrideTag("RenderType","Transparent");
                    t.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    t.DisableKeyword("_ALPHAPREMULTIPLY_ON");t.DisableKeyword("_ALPHATEST_ON");
                    t.SetShaderPassEnabled("ShadowCaster",false);
                    t.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
                    fade[i]=t;ids[i]=Shader.PropertyToID("_BaseColor");colors[i]=m.GetColor(ids[i]);
                }
                canopyBlend.Add((r,authored,fade,ids,colors,r.enabled));
            }
        }
        if(Mathf.Abs(lastCanopyOpacity-opacity)<.001f)return;
        bool blended=opacity>0&&opacity<1, wasBlended=lastCanopyOpacity>0&&lastCanopyOpacity<1;
        foreach(var state in canopyBlend)
        {
            var r=state.renderer;if(!r)continue;
            bool supported=System.Array.TrueForAll(state.blend,m=>m!=null);
            r.enabled=state.wasEnabled&&opacity>(supported?0f:.35f);
            if(!supported)continue;
            if(blended!=wasBlended)r.sharedMaterials=blended?state.blend:state.original;
            if(!blended&&!wasBlended)continue;
            for(int i=0;i<state.blend.Length;i++)
            {
                r.GetPropertyBlock(canopyProperties,i);
                var c=state.colors[i];c.a*=blended?opacity:1f;
                canopyProperties.SetColor(state.colorIds[i],c);
                r.SetPropertyBlock(canopyProperties,i);
            }
        }
        lastCanopyOpacity=opacity;
    }
    private void OnDestroy()
    {
        foreach(var state in canopyBlend)
            foreach(var m in state.blend)if(m)Destroy(m);
    }

    private void OpenChoice(bool toll)
    {
        clockOwned = true;
        GameSpeed.SetEventScale(S("popupSlow"));
        ui.Open(toll, LeftBonus, RightBonus);
        Timeline.Add((toll ? "exit popup " : "branch popup ") + Route.Distance.ToString("F1"));
    }
    public void Choose(int index)
    {
        if (index < 0 || index > 1) return;
        bool toll = ui != null && ui.TollChoice;
        if (toll)
        {
            if (ExitChoice >= 0) return;
            ExitChoice = index; Route.SelectFork(1, index == 1);
            ui.Publish(index == 0 ? "하이패스 방향입니다. 통과 차로를 확인하세요." : "일반 요금소 방향입니다. 앞차를 조심하세요.");
        }
        else
        {
            if (RoadChoice >= 0) return;
            RoadChoice = index; Route.SelectFork(0, index == 1);
            if (choiceRows[0]) PoseChoiceRow(0);
            ui.Publish(index == 0 ? "전방 정체! 앞차를 부수고 길을 여세요." : "도로가 한산합니다. 빠르게 달려볼까요?");
        }
        RebindNormalBonusPads();
        Timeline.Add((toll ? "exit " : "road ") + index + " at " + Route.Distance.ToString("F1"));
        RestoreClock();
    }
    public void RebindNormalBonusPads()
    {
        var pairs=GetComponentsInChildren<BonusWallChoicePair>(true).Where(pair=>pair.Left && pair.Right)
            .OrderBy(pair=>pair.Left.name,StringComparer.Ordinal).ToArray();
        int count=Mathf.Min(pairs.Length,HighwayChapter2Data.Count("normalBonusCount"));
        for(int i=0;i<count;i++)
        {
            float at=S("normalBonus"+(i+1));
            var fork=Array.Find(Route.forks,f=>at>=f.start && at<=f.end);
            if(fork==null)continue;
            bool selectedDeck=(fork==Route.forks[0] ? RoadChoice : ExitChoice)==1;
            Route.Sample(at,selectedDeck,out var center,out var heading);
            var offset=Vector3.Cross(Vector3.up,heading)*S("normalBonusLane");
            var rotation=Quaternion.LookRotation(heading);
            pairs[i].Left.transform.SetPositionAndRotation(center+Vector3.up*.08f-offset,rotation);
            pairs[i].Right.transform.SetPositionAndRotation(center+Vector3.up*.08f+offset,rotation);
        }
    }
    private void RestoreClock()
    {
        if (!clockOwned) return;
        GameSpeed.ClearEventScale(); clockOwned = false;
    }

    public float ConstrainLane(float lane, float distance, float step)
    {
        if (PopupPending) return Mathf.MoveTowards(lane, 0, step);
        return lane;
    }

    private void PrepareBonusChoices()
    {
        AddedBonusChoices = 0;
        Array.Clear(choiceDone, 0, choiceDone.Length);
        LeftBonus = HighwayUniqueBonus.LargerMissile;
        RightBonus = HighwayUniqueBonus.Lifesteal;
        foreach (var legacy in uniqueCards) if (legacy) legacy.gameObject.SetActive(false);
        foreach (var pickup in exitPickups) if (pickup) pickup.enabled = false;
        var amber = new Color(1f, .58f, .12f);
        var aqua = new Color(.21f, .88f, .84f);
        for (int i = 0; i < choiceRows.Length; i++)
        {
            if (choiceRows[i]) { choiceRows[i].gameObject.SetActive(false); Destroy(choiceRows[i].gameObject); }
            choiceRows[i] = null;
            if (EndlessRun.Active) continue;
            var row = new GameObject(i == 2 ? "Toll Bonus Wall Choice" : "Highway Bonus Wall Choice " + (i + 1)).transform;
            row.SetParent(transform, false); row.gameObject.SetActive(false); choiceRows[i] = row;
            // The first pair is repositioned onto the selected running deck when the branch is chosen.
            PoseChoiceRow(i);
            if (i == 2)
            {
                AddChoicePad(row, -BonusPadHalfSpacing, ui?.BonusSprite(LeftBonus), "미사일 크기\n+50%", amber);
                AddChoicePad(row, BonusPadHalfSpacing, ui?.BonusSprite(RightBonus), "흡혈 +1\n타격당 체력 +1", aqua);
                // Preserve anchor references for editor route QA and older scene wiring.
                for (int j = 0; j < Mathf.Min(2, exitPickups.Length); j++)
                    if (exitPickups[j]) exitPickups[j].transform.position = row.TransformPoint(new Vector3(j == 0 ? -BonusPadHalfSpacing : BonusPadHalfSpacing, 0, 0));
            }
            else
            {
                int atk = i == 0 ? 8 : 12, hp = i == 0 ? 12 : 18;
                AddChoicePad(row, -BonusPadHalfSpacing, Resources.Load<Sprite>("WallBonusIcons/WallBonus_AttackPercent"), "공격력 +" + atk + "%", amber);
                AddChoicePad(row, BonusPadHalfSpacing, Resources.Load<Sprite>("WallBonusIcons/WallBonus_Health"), "체력 " + hp + "% 회복", aqua);
            }
        }
    }

    private void PoseChoiceRow(int index)
    {
        float station = index == 2 ? TollChoiceStation : AddedBonusStation(index);
        Route.Sample(station, index == 0 && RoadChoice == 1, out var center, out var fwd);
        choiceRows[index].SetPositionAndRotation(center + Vector3.up * .14f, Quaternion.LookRotation(fwd));
    }

    private static void AddChoicePad(Transform root, float offset, Sprite icon, string caption, Color accent)
    {
        var pad = new GameObject("Bonus Pad").transform;
        pad.SetParent(root, false); pad.localPosition = new Vector3(offset, 0f, 0f);
        BonusPadVisual.Ensure(pad)?.Configure(null, accent, BonusPadVisual.Mode.Normal, BonusPadWidth);
        var hologram = new GameObject("Hologram").transform;
        hologram.SetParent(pad, false); hologram.localPosition = Vector3.up * 2.05f;
        hologram.gameObject.AddComponent<NoryangjinFaceCamera>();
        if (icon != null)
        {
            var sprite = new GameObject("Bonus Icon").AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(hologram, false); sprite.sprite = icon;
            sprite.transform.localScale = Vector3.one * (1.28f / Mathf.Max(.01f, Mathf.Max(icon.bounds.size.x, icon.bounds.size.y)));
        }
        var text = new GameObject("Bonus Caption").AddComponent<TextMeshPro>();
        text.transform.SetParent(hologram, false); text.transform.localPosition = Vector3.down * .95f;
        text.font = Resources.Load<TMP_FontAsset>("UI/GmarketHarbor SDF");
        MaterText.Set(text, caption); text.fontSize = 4.2f; text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center; text.color = Color.white;
        text.outlineWidth = .22f; text.outlineColor = new Color32(8, 12, 20, 255);
        text.rectTransform.sizeDelta = new Vector2(3.65f, 1.65f);
    }

    private static int TollSide(float lane) => lane <= -BonusChoiceDeadZone ? 0 : lane >= BonusChoiceDeadZone ? 1 : -1;
    public static int BonusSide(float lane) =>
        Mathf.Abs(Mathf.Abs(lane) - BonusPadHalfSpacing) <= BonusPadWidth * .5f + BonusPickupMargin ? TollSide(lane) : -1;

    // Use a swept progress crossing, independent of trigger cadence at X1, X2 or low FPS.
    public void ResolveBonusCrossing(float from, float to, float lane)
    {
        if (!Running || !TimeManager.isGameRunning || to <= from) return;
        for (int i = 0; i < choiceDone.Length; i++)
        {
            float at = i == 2 ? TollChoiceStation : AddedBonusStation(i);
            if (choiceDone[i] || from >= at || to < at) continue;
            choiceDone[i] = true;
            if (choiceRows[i]) choiceRows[i].gameObject.SetActive(false);
            int side = i == 2 ? TollSide(lane) : BonusSide(lane);
            if (i == 2)
            {
                if (ExitChoice >= 0) continue;
                ExitChoice = side == 1 ? 1 : 0;
                Route.SelectFork(1, ExitChoice == 1);
                RebindNormalBonusPads();
                if (!EndlessRun.Active && side >= 0) GrantUnique();
                Timeline.Add("exit pickup " + side + " at " + at.ToString("F1"));
                continue;
            }
            if (side < 0 || EndlessRun.Active) continue;
            int value = side == 0 ? (i == 0 ? 8 : 12) : (i == 0 ? 12 : 18);
            if (side == 0) Player.ApplyRunAttackPercent(value);
            else Player.Heal(Player.MaxHealth * value / 100f);
            AddedBonusChoices++;
            ui?.PublishReward(side == 0 ? "보너스: 공격력 +" + value + "%" : "보너스: 체력 " + value + "% 회복");
            Timeline.Add("wall " + i + " side " + side + " at " + at.ToString("F1"));
        }
    }

    // Legacy pick-up prefabs remain wired in the scene; all selection now happens in the route sweep.
    public bool TryCollectExit(int index, PlayerScript player) => false;

    internal bool IsPostTollTraffic(HighwayVehicleEnemy vehicle)
        => Route != null && Route.Distance >= S("tollAt") && !vehicle.Boss && !vehicle.accidentFront;

    public bool TryApplyFastTrafficImpact(PlayerScript player, float damage)
    {
        if (player != Player || !Running || elapsed < fastCollisionReadyAt) return false;
        fastCollisionReadyAt = elapsed + FastCollisionGraceSeconds;
        player.ApplyDamage(damage, PlayerDamageCause.Traffic);
        return true;
    }

    internal void ApplyPostTollTrafficImpact(PlayerScript player, float damage, int group)
    {
        if (player == Player && Running && !contactedTollGroups.Contains(group) &&
            TryApplyFastTrafficImpact(player, Mathf.Min(damage, player.MaxHealth * .08f)))
            contactedTollGroups.Add(group);
    }

    public bool IsProtected(float meeting, int ownGroup = 0)
    {
        if (meeting <= quietUntil || PopupPending || (Revision != null && Revision.ProtectTraffic(meeting,ownGroup))) return true;
        float ahead=S("popupAhead"), quiet=S("popupQuiet");
        bool NearChoice(float fork)=>meeting >= fork-ahead-quiet && meeting <= fork+quiet;
        if(NearChoice(S("forkAt")) || NearChoice(S("tollAt")))return true;
        // The late two-route row is hand-placed between the hole and roadwork.
        // Keep both original hazard windows strict, but trim their generic 23m buffer for this row only.
        float margin=ownGroup==HighwayChapter2Revision.LateDecisionRow?0f:S("separation");
        foreach (var window in windows)
            if (WindowEnabled(window.group) && (ownGroup == 0 || window.group != ownGroup)
                && HighwayChapter2Rules.ConflictsWithWindow(meeting, window.from, window.to, margin)) return true;
        return false;
    }

    private void TickTraffic(float dt)
    {
        float pd = Route.Distance;
        moving.Clear(); moving.AddRange(activeVehicles);
        foreach(var list in usedSections)list.Clear();
        usedSections.Clear();
        largestFootprint=longestHalfLength=0;
        foreach(var car in moving)IndexVehicle(car);
        foreach (var group in trafficGroups)
        {
            var candidate=group[0];
            if (candidate.Spawned || pd < candidate.spawnAt || !RouteEnabled(candidate)) continue;
            if (candidate.Distance >= S("tollAt") && !candidate.Boss && !candidate.accidentFront)
            {
                // A deferred car must still be visible for a full dodge before its front bumper arrives.
                float lead = (Player.ForwardMoveSpeed + candidate.ApproachSpeed) * GameSpeed.UserScale * 1.5f;
                if (candidate.Distance - pd < lead + candidate.HalfLength + passageRadius) { candidate.Skip(); continue; }
            }
            if (candidate.Distance < pd + S("crashLead") && candidate.speed > 0) { foreach(var car in group)car.Skip(); continue; }
            bool protectedMeeting=false;
            foreach(var vehicle in group)
            {
                if (vehicle.ApproachSpeed <= 0) continue;
                float meeting=OncomingLaneTraffic.MeetingDistance(pd,vehicle.Distance,Player.ForwardMoveSpeed,vehicle.ApproachSpeed);
                if(IsProtected(meeting,vehicle.group)){protectedMeeting=true;break;}
            }
            if(protectedMeeting)continue;
            if (candidate.group == 6 && (pd < S("swarmStart") - S("crashQueueGap") || pd > S("swarmEnd"))) continue;
            if (LogActive && candidate.speed > 0) continue;
            bool fits=true;foreach(var car in group)if(!SpawnFits(car)||(Excavator?.SuppressesTraffic(car.Distance,car.Distance,car.HalfLength,pd)??false)){fits=false;break;}if(!fits||!GroupClearAt(group,0,true))continue;
            float coins = candidate.routeChoice == HighwayVehicleRoute.Jam ? S("jamCoin") : candidate.routeChoice == HighwayVehicleRoute.Open ? S("openCoin") : 1;
            // Admit the whole front row atomically. A destroyed member opens its lane.
            foreach(var car in group)
            {
                car.Activate(car.routeChoice==HighwayVehicleRoute.Open,coins);
                car.Place(Route,UsesBranch(car));
                if(car.Active){moving.Add(car);IndexVehicle(car);}
            }
        }
        activeTrafficGroups.Clear();
        foreach(var group in approachGroups)
            foreach(var car in group)if(car.Active&&!car.Dead){activeTrafficGroups.Add(group);break;}
        activeTrafficGroups.Sort((a,b)=>FrontDistance(a).CompareTo(FrontDistance(b)));
        float gap=Mathf.Max(7f,S("followGap"));
        foreach(var group in activeTrafficGroups)
        {
            float travel=float.PositiveInfinity;
            foreach(var car in group)
            {
                if(!car.Active||car.Dead)continue;
                float patternFactor=LogActive||PopupPending?1:car.Boss?.TrafficSpeedFactor(dt,car.Distance-pd<=car.Boss.revealDistance&&car.Distance>=pd-3)??1;
                float next=car.Distance-(LogActive||PopupPending?0:car.ApproachSpeed*dt*Mathf.Clamp01(patternFactor));
                // A more distant leader cannot tighten this proposed step. Include a
                // metre of rounding margin and retain exact branch and hull comparisons.
                int first=TrafficSection(next-car.HalfLength-longestHalfLength-gap-1f);
                int last=TrafficSection(car.Distance);
                for(int s=first;s<=last;s++)
                {
                    if(!trafficSections.TryGetValue(s,out var section))continue;
                    foreach(var leader in section)
                    {
                        if(Array.IndexOf(group,leader)>=0||!leader.Active||leader.Dead||leader.Distance>=car.Distance||UsesBranch(leader)!=UsesBranch(car)||Mathf.Abs(car.Lane-leader.Lane)>=car.HalfWidth+leader.HalfWidth+.1f)continue;
                        next=HighwayChapter2Rules.FollowingDistance(next,car.Distance,leader.Distance,car.HalfLength,leader.HalfLength,gap);
                    }
                }
                if(Excavator?.SuppressesTraffic(car.Distance,next,car.HalfLength,pd)??false)
                {
                    if(Excavator.SuppressesTraffic(car.Distance,car.Distance,car.HalfLength,pd)){car.Retire();continue;}
                    next=car.Distance; // stage incoming traffic outside the quarantine, not in the arena
                }
                if(car.Distance>S("workAt")&&Mathf.Abs(car.Lane-HighwayChapter2Data.Lane(S("workLane")))<car.HalfWidth+1)
                    next=Mathf.Min(car.Distance,Mathf.Max(next,S("workAt")+S("workTail")+car.HalfLength+S("followGap")));
                if(car.Distance>S("holeAt")&&Mathf.Abs(car.Lane-HighwayChapter2Data.Lane(S("holeLane")))<car.HalfWidth+1.2f)
                    next=Mathf.Min(car.Distance,Mathf.Max(next,S("holeAt")+car.HalfLength+S("followGap")));
                travel=Mathf.Min(travel,Mathf.Max(0,car.Distance-next));
            }
            if(float.IsPositiveInfinity(travel))continue;
            if(travel>0&&!GroupClearAt(group,travel,false))
            {
                float low=0,high=travel;
                for(int attempt=0;attempt<7;attempt++){float mid=(low+high)*.5f;if(GroupClearAt(group,mid,false))low=mid;else high=mid;}
                travel=low;
            }
            // Shared braking still preserves the lane cohort until a member is actually destroyed.
            foreach(var car in group)
            {
                if(!car.Active||car.Dead)continue;
                int previous=TrafficSection(car.Distance);
                var oldCell=TrafficCell(car.transform.position);
                car.Distance-=travel;car.Place(Route,UsesBranch(car));
                int section=TrafficSection(car.Distance);
                var cell=TrafficCell(car.transform.position);
                if(previous!=section){trafficSections[previous].Remove(car);AddToIndex(trafficSections,section,car);}
                if(oldCell!=cell){trafficCells[oldCell].Remove(car);AddToIndex(trafficCells,cell,car);}
                if(car.Distance<0||car.Distance<pd-S("trafficRecycleBehind"))car.Retire();
            }
        }
    }

    public void RetireTrafficInRevisionWindow(float playerDistance, HighwayChapter2Revision revision)
    {
        float speed=Player.ForwardMoveSpeed;
        foreach(var row in trafficGroups)
        {
            bool protectedMember=false, scripted=false;
            foreach(var v in row)
            {
                if(!v.Active||v.Dead)continue;
                if(v.Boss||v.accidentFront||v.speed<=0){scripted=true;break;}
                if(revision.ProtectTraffic(OncomingLaneTraffic.MeetingDistance(playerDistance,v.Distance,speed,v.ApproachSpeed),v.group))protectedMember=true;
            }
            if(!scripted&&protectedMember)foreach(var v in row)if(v.Active&&!v.Dead)v.Retire();
        }
    }

    private static float FrontDistance(HighwayVehicleEnemy[] group)
    {float result=float.PositiveInfinity;foreach(var car in group)if(car.Active&&!car.Dead)result=Mathf.Min(result,car.Distance);return result;}

    private bool GroupClearAt(HighwayVehicleEnemy[] group,float travel,bool spawning)
    {
        foreach(var car in group)
        {
            if(!spawning&&(!car.Active||car.Dead))continue;
            car.SamplePose(Route,car.Distance-travel,UsesBranch(car),out var position,out var rotation);
            // Row members share the proposed motion, including a row that has yet
            // to spawn. External obstacles stay at their current world pose.
            foreach(var other in group)
            {
                if(other==car || other.Dead || !spawning && !other.Active)continue;
                other.SamplePose(Route,other.Distance-travel,UsesBranch(other),out var p,out var q);
                if(VehiclePenetrates(car,position,rotation,other,p,q))return false;
            }
            float radius=car.footprint.magnitude+largestFootprint+1.01f;
            var low=TrafficCell(position-Vector3.one*radius);
            var high=TrafficCell(position+Vector3.one*radius);
            for(int x=low.x;x<=high.x;x++)
            for(int z=low.y;z<=high.y;z++)
            {
                if(!trafficCells.TryGetValue(new Vector2Int(x,z),out var cell))continue;
                foreach(var other in cell)
                {
                    if(!other.Active || other.Dead || Array.IndexOf(group,other)>=0)continue;
                    if(VehiclePenetrates(car,position,rotation,other,other.transform.position,other.transform.rotation))return false;
                }
            }
        }
        return true;
    }

    private static bool VehiclePenetrates(HighwayVehicleEnemy car,Vector3 position,Quaternion rotation,
        HighwayVehicleEnemy other,Vector3 otherPosition,Quaternion otherRotation)
    {
        float reach=car.footprint.magnitude+other.footprint.magnitude+1;
        if((position-otherPosition).sqrMagnitude>reach*reach)return false;
        var a=car.ContactCollider;var b=other.ContactCollider;
        return a && b && Physics.ComputePenetration(a,position,rotation,b,otherPosition,otherRotation,out _,out float depth) && depth>.015f;
    }

    private bool SpawnFits(HighwayVehicleEnemy candidate)
    {
        bool reservePassage = candidate.Distance >= S("tollAt") && !candidate.Boss && !candidate.accidentFront;
        bool branch = UsesBranch(candidate);
        float gap = Mathf.Max(7f,S("followGap"));
        occupiedTollLanes.Clear();
        foreach (var other in moving)
        {
            if (!other.Active || other.Dead || branch != UsesBranch(other)) continue;
            if (Mathf.Abs(candidate.Distance-other.Distance) >= candidate.HalfLength+other.HalfLength+gap) continue;
            if (Mathf.Abs(candidate.Lane-other.Lane) < candidate.HalfWidth+other.HalfWidth+.1f) return false;
            if (reservePassage) occupiedTollLanes.Add(new Vector2(other.Lane, other.HalfWidth));
        }
        return !reservePassage || HighwayChapter2Rules.LeavesPassage(candidate.Lane, candidate.HalfWidth,
            occupiedTollLanes, S("laneWidth"), passageRadius);
    }

    private void OnVehicleDefeated(HighwayVehicleEnemy vehicle)
    {
        DestroyedVehicles++;
        Route.Sample(vehicle.Distance, UsesBranch(vehicle), out _, out var forward);
        feedback?.DestroyVehicle(vehicle, forward);
        if (vehicle.accidentFront && clearedAccidents.Add(vehicle.group))
        {
            quietUntil = Route.Distance + S("accidentQuietSeconds") * S("runSpeed");
            Timeline.Add("accident " + vehicle.group + " opened at " + Route.Distance.ToString("F1"));
            ui?.Publish("통과할 길이 열렸습니다!");
        }
        if (!HighwayChapter2Rules.HasFuelExplosion(vehicle.kind)) return;
        TankerChains++;
        float radius = S("tankerRadius") * (GrantedBonus == HighwayUniqueBonus.Shatter ? S("shatterMultiplier") : 1);
        int count = 0;
        foreach (var adjacent in vehicles)
        {
            if (adjacent == vehicle || adjacent.Dead || !adjacent.Active || UsesBranch(adjacent) != UsesBranch(vehicle)) continue;
            if (Vector3.Distance(adjacent.transform.position, vehicle.transform.position) > radius) continue;
            adjacent.Combat.ReceiveVehicleDamage(adjacent.Combat.CurrentHealth); count++;
        }
        if (count > 0) ui?.Publish("연쇄 폭발! 차량 " + count + "대를 정리했습니다.");
    }

    private void OnProjectileHit(HighwayVehicleEnemy vehicle, BulletScript projectile)
    {
        if(projectile!=null&&projectile.HasDamagePayload)VehicleProjectileHits++;
        // The shipped shark's default projectile is internally named Water. Both upgrades transform
        // that real weapon too; restricting them to the unused Bomb pool made the rewards inert.
        if (projectile == null || !projectile.HasDamagePayload || !GrantedBonus.HasValue) return;
        if (GrantedBonus == HighwayUniqueBonus.ChainMissile)
        {
            shotTargets.Clear();
            float radius=S("chainRadius");
            foreach(var v in activeVehicles)
            {
                if(v==vehicle || v.Dead || UsesBranch(v)!=UsesBranch(vehicle))continue;
                var delta=v.transform.position-vehicle.transform.position;
                if(delta.magnitude<=radius)shotTargets.Add((delta.sqrMagnitude,authoredOrder[v],v));
            }
            shotTargets.Sort((a,b)=>a.distance!=b.distance?a.distance.CompareTo(b.distance):a.order.CompareTo(b.order));
            Vector3 from = vehicle.transform.position + Vector3.up;
            int count=Mathf.Min(HighwayChapter2Data.Count("chainBounces"),shotTargets.Count);
            for(int i=0;i<count;i++)
            {
                var target=shotTargets[i].vehicle;
                feedback?.ChainMissile(from, target.transform.position + Vector3.up);
                target.Combat.ReceiveVehicleDamage(projectile.LaunchDamage * S("chainDamage"), projectile); from = target.transform.position + Vector3.up;
            }
        }
        else if (GrantedBonus == HighwayUniqueBonus.Shatter)
        {
            feedback?.Shatter(vehicle.transform.position + Vector3.up);
            float radius = S("chainRadius") * S("shatterMultiplier");
            shotTargets.Clear();
            foreach(var v in activeVehicles)if(v!=vehicle && !v.Dead)shotTargets.Add((0,0,v));
            foreach (var item in shotTargets)
            {
                var target=item.vehicle;
                if (Vector3.Distance(target.transform.position, vehicle.transform.position) <= radius)
                    target.Combat.ReceiveVehicleDamage(projectile.LaunchDamage * S("chainDamage"), projectile);
            }
        }
    }

    public bool ConsumeShield(float damage, PlayerDamageCause cause)
    {
        if (!Running || !shieldReady || cause == PlayerDamageCause.Hole || damage < Player.MaxHealth * S("shieldThreshold")) return false;
        shieldReady = false; ShieldBlocks++; ui?.Publish("황금 방패가 큰 충격을 막았다!"); return true;
    }
    public float MagnetRadius => Running && GrantedBonus == HighwayUniqueBonus.CoinMagnet ? S("magnetRadius") : 0;

    private void GrantUnique()
    {
        if (EndlessRun.Active) { foreach (var card in uniqueCards) card.gameObject.SetActive(false); return; }
        GrantedBonus = ExitChoice == 0 ? LeftBonus : RightBonus;
        shieldReady = GrantedBonus == HighwayUniqueBonus.GoldenShield;
        if (GrantedBonus == HighwayUniqueBonus.LargerMissile)
            Player.CombatGrowth.Select(RunCombatGrowth.Kind.WideProjectile);
        else if (GrantedBonus == HighwayUniqueBonus.Lifesteal)
            Player.CombatGrowth.Select(RunCombatGrowth.Kind.Lifesteal);
        foreach (var card in uniqueCards) card.gameObject.SetActive(false);
        ui.PublishReward("요금소 통과! " + HighwayChapter2UI.BonusName(GrantedBonus.Value) + " 획득");
        Timeline.Add("unique " + GrantedBonus + " at " + Route.Distance.ToString("F1"));
    }

    private void TickBonuses(float dt)
    {
        for (int i = 0; i < mysteryGates.Length; i++)
        {
            var gate = mysteryGates[i]; if (gate.claimed || gate.coinOutcomeUncertain) continue;
            if (gate.pendingCoins)
            {
                gate.coinRetryDelay = Mathf.Max(0, gate.coinRetryDelay - Mathf.Max(0, dt));
                if (gate.coinRetryDelay <= 0) TryGrantGateCoins(gate);
                continue;
            }
            for (int j = 0; j < gate.icons.Length; j++)
            {
                var icon = gate.icons[j]; if (icon == null) continue;
                int corner=j%4;
                icon.localPosition = new Vector3(corner%2==0?-1.25f:1.25f,(corner<2?1.8f:-1.8f)+Mathf.Sin(elapsed*2+j)*.06f,-.57f);
                icon.localRotation = Quaternion.Euler(0,0,Mathf.Sin(elapsed+j)*4);
            }
            foreach (var question in gate.questions) if (question != null) question.color = Color.Lerp(new Color(1, .7f, .06f), Color.white, (Mathf.Sin(elapsed * 5) + 1) * .16f);
            if (Route.Distance < S("mystery" + (i + 1))) continue;
            if (EndlessRun.Active) { gate.claimed = true; RandomBonuses++; gate.root.gameObject.SetActive(false); continue; }
            int outcome = HighwayChapter2Rules.BonusOutcome(UnityEngine.Random.value, S("largeChance"), S("normalChance"), S("coinChance"), S("missChance"));
            if (outcome == 2)
            {
                // Preserve the rolled amount across rejected wallet attempts. No reroll or bonus change.
                gate.pendingCoinAmount = HighwayChapter2Data.Count("mysteryCoins");
                gate.pendingCoins = true; TryGrantGateCoins(gate); continue;
            }
            gate.claimed = true; RandomBonuses++; gate.root.gameObject.SetActive(false);
            string message;
            if (outcome < 2)
            {
                float percent = S(outcome == 0 ? "largePercent" : "normalPercent");
                int stat = UnityEngine.Random.Range(0, 3);
                if (stat == 0) { Player.ApplyRunAttackPercent(percent); message = "공격력 +" + percent + "%"; }
                else if (stat == 1) { Player.ApplyRunHealthBonus(percent, true); message = "체력 +" + percent + "%"; }
                else { BulletScript.AddMissileDurationPercent(percent); message = "미사일 사거리 +" + percent + "%"; }
            }
            else { Player.ApplyDamage(Player.MaxHealth * S("missDamage"), PlayerDamageCause.NegativeBonus); message = "꽝! 체력 -5%"; }
            ui.PublishReward("랜덤 보너스: " + message); Timeline.Add("random " + outcome + " at " + Route.Distance.ToString("F1"));
        }
    }

    private void TryGrantGateCoins(MysteryGate gate)
    {
        if (!gate.pendingCoins || gate.claimed || gate.coinGrantInFlight || gate.coinOutcomeUncertain) return;
        gate.coinGrantInFlight = true;
        try
        {
            if (MoneyScript.S == null || !MoneyScript.S.TryGetCoinPreservingWriteExceptions(gate.pendingCoinAmount))
            { gate.coinRetryDelay = 1f; return; }
            gate.claimed = true; gate.pendingCoins = false; RandomBonuses++;
        }
        catch (Exception error)
        {
            // Unexpected partial outcomes need diagnosis, not a blind duplicate payment.
            gate.coinOutcomeUncertain = true; Debug.LogException(error); return;
        }
        finally { gate.coinGrantInFlight = false; }
        try { if (gate.root != null) gate.root.gameObject.SetActive(false); }
        catch (Exception error) { Debug.LogException(error); }
        try { DamagePopupFX.ShowCoin(Player.transform.position + Vector3.up * 2, gate.pendingCoinAmount); }
        catch (Exception error) { Debug.LogException(error); }
        try { ui?.PublishReward("랜덤 보너스: 코인 +" + gate.pendingCoinAmount); }
        catch (Exception error) { Debug.LogException(error); }
        Timeline.Add("random 2 at " + Route.Distance.ToString("F1"));
    }

    private void PrepareOppositeDeck()
    {
        oppositeExtents = new Vector2[oppositeCars.Length];
        for (int i = 0; i < oppositeCars.Length; i++)
        {
            var car = oppositeCars[i];
            if (!car) continue;
            var bounds = HighwayChapter2Revision.LocalVisualBounds(car, car);
            var extent = Vector3.Scale(bounds.extents + new Vector3(Mathf.Abs(bounds.center.x), 0,
                Mathf.Abs(bounds.center.z)), car.lossyScale);
            oppositeExtents[i] = new Vector2(Mathf.Abs(extent.x), Mathf.Abs(extent.z));
        }
        oppositeMedianEdge.Clear(); oppositeOuterEdge.Clear();
        var roads = transform.Find("Roads/Chapter2Roads");
        // The northbound mesh has one quad per route sample interval, ordered outer/median at each end.
        // Read the collider mesh so static batching of the visible road cannot change these coordinates.
        for (int section = 0; roads; section++)
        {
            var strip = roads.Find("Opposite_" + section);
            var mesh = strip ? strip.GetComponent<MeshCollider>()?.sharedMesh : null;
            if (!mesh || !mesh.isReadable) break;
            var vertices = mesh.vertices;
            for (int i = 0; i + 3 < vertices.Length; i += 4)
            {
                if (oppositeMedianEdge.Count == 0)
                {
                    oppositeOuterEdge.Add(strip.TransformPoint(vertices[i]));
                    oppositeMedianEdge.Add(strip.TransformPoint(vertices[i + 1]));
                }
                oppositeOuterEdge.Add(strip.TransformPoint(vertices[i + 2]));
                oppositeMedianEdge.Add(strip.TransformPoint(vertices[i + 3]));
            }
        }
    }

    private Vector3 OppositeLanePoint(float station, float inset)
    {
        float sample = Mathf.Clamp01(station / Route.length) * (oppositeMedianEdge.Count - 1);
        int i = Mathf.Min((int)sample, oppositeMedianEdge.Count - 2);
        var median = Vector3.Lerp(oppositeMedianEdge[i], oppositeMedianEdge[i + 1], sample - i);
        var outer = Vector3.Lerp(oppositeOuterEdge[i], oppositeOuterEdge[i + 1], sample - i);
        return Vector3.MoveTowards(median, outer, inset);
    }

    private static bool InBufferedTunnel(float station, float halfLength = 0f)
        => station + halfLength >= 132f - 3f && station - halfLength <= HighwayChapter2Revision.TunnelTo + 3f;

    private void TickOpposite(float dt)
    {
        compareOpposite ??= (a,b)=>oppositeDistances[b].CompareTo(oppositeDistances[a]);
        Array.Sort(oppositeOrder,compareOpposite);
        foreach(var laneDistances in oppositeLanes)laneDistances.Clear();
        for(int k=oppositeOrder.Length-1;k>=0;k--)
        {
            int j=oppositeOrder[k];
            if(!oppositeHeld[j])oppositeLanes[j%3].Add(oppositeDistances[j]);
        }
        foreach (int i in oppositeOrder)
        {
            var car = oppositeCars[i]; if (car == null) continue;
            int lane = i % 3;
            var positions=oppositeLanes[lane];
            if(!oppositeHeld[i])positions.RemoveAt(positions.BinarySearch(oppositeDistances[i]));
            bool reserveLogLane = lane == 0 && Route.Distance >= S("logStart") - S("trafficVisibleAhead")
                && (!logDone || logTruck != null && logTruck.gameObject.activeSelf);
            if (oppositeHeld[i])
            {
                if (reserveLogLane) continue;
                oppositeHeld[i] = false; oppositeDistances[i] = Route.Distance - S("trafficRecycleBehind");
            }
            float before = oppositeDistances[i], d = before + S("oppositeSpeed") * dt;
            int low=0,high=positions.Count;
            while(low<high)
            {
                int mid=(low+high)/2;
                if(positions[mid]<=before)low=mid+1;else high=mid;
            }
            if(low<positions.Count)d=Mathf.Min(d,Mathf.Max(before,positions[low]-S("oppositeGap")));
            if (lane == 0 && logTruck != null && logTruck.gameObject.activeSelf && logTruckDistance > before)
                d = Mathf.Min(d, Mathf.Max(before, logTruckDistance - S("oppositeGap")));
            if((Excavator?.SuppressesTraffic(before,d,4f,Route.Distance)??false) ||
               HighwayChapter2Revision.ReservesOppositeCrashTraffic(Route.Distance,before,d))
            {
                oppositeDistances[i]=Route.Distance-S("trafficRecycleBehind");
                InsertDistance(positions,oppositeDistances[i]);
                car.gameObject.SetActive(false);
                continue;
            }
            if (d > Mathf.Min(Route.length, Route.Distance + S("trafficVisibleAhead")))
            { oppositeDistances[i] = Route.Distance - S("trafficRecycleBehind"); oppositeHeld[i] = reserveLogLane; if(!reserveLogLane)InsertDistance(positions,oppositeDistances[i]); car.gameObject.SetActive(false); continue; }
            oppositeDistances[i] = d;
            InsertDistance(positions,d);
            var extent = oppositeExtents[i];
            if (d < extent.y || d + extent.y > Route.length || InBufferedTunnel(Route.Distance) || InBufferedTunnel(d, extent.y) ||
                oppositeMedianEdge.Count < 2 || oppositeMedianEdge.Count != Route.centers.Length)
            { car.gameObject.SetActive(false); continue; }
            float inset = Mathf.Max(S("medianShoulder") + S("laneWidth") * (lane + .5f), extent.x + .4f);
            float axle = Mathf.Max(.5f, extent.y);
            var rear = OppositeLanePoint(d - axle, inset);
            var front = OppositeLanePoint(d + axle, inset);
            car.SetPositionAndRotation((rear + front) * .5f, Quaternion.LookRotation(front - rear));
            car.gameObject.SetActive(true);
        }
    }

    private static void InsertDistance(List<float> positions,float distance)
    {
        int index=positions.BinarySearch(distance);
        positions.Insert(index<0?~index:index,distance);
    }

    private void TickLog(float dt)
    {
        if (logTruck == null || singleLog == null) return;
        if (!LogActive && logDone && Revision != null)
        {
            if (Revision.RequestSecondLog(Route.Distance))
            { rainLogPass = false; logDone = logReleased = logHit = false; logHelpers.Clear(); }
            else if (Revision.RequestRainLog(Route.Distance))
            { rainLogPass = true; logDone = logReleased = logHit = false; logHelpers.Clear(); }
        }
        float releaseDelay = rainLogPass ? .85f : S("logReleaseSeconds");
        if (!LogActive && !logDone && Route.Distance >= S("logStart"))
        {
            LogActive = true; logBegan = elapsed;
            // The first drop stays outside the d132 tunnel portal, even with a clear opposing lane.
            float lead = rainLogPass ? 17f : LogsReleased == 0 ? 25f : S("crashLead");
            logTruckDistance = Route.Distance + lead;
            // The preceding northbound convoy drove out of view naturally; its rentals stay held until this truck passes.
            logTruck.gameObject.SetActive(true);
            logLane = UnityEngine.Random.Range(-S("laneWidth"), S("laneWidth"));
            Timeline.Add("single log event " + Route.Distance.ToString("F1"));
        }
        if (logTruck.gameObject.activeSelf)
        {
            float desired = logTruckDistance + (rainLogPass && !logReleased ? 2.5f : S("logTruckSpeed")) * dt;
            for (int i = 0; i < oppositeDistances.Length; i += 3)
                if (!oppositeHeld[i] && oppositeDistances[i] > logTruckDistance) desired = Mathf.Min(desired, Mathf.Max(logTruckDistance, oppositeDistances[i] - S("oppositeGap")));
            logTruckDistance = desired;
            Route.Sample(logTruckDistance, false, out var truckCentre, out var truckForward);
            float lane = -S("laneWidth") * 2 - S("medianShoulder") * 2 - S("medianWidth");
            logTruck.SetPositionAndRotation(truckCentre + Vector3.Cross(Vector3.up, truckForward) * lane, Quaternion.LookRotation(truckForward));
            if (logDone && logTruckDistance - Route.Distance > S("trafficVisibleAhead")) logTruck.gameObject.SetActive(false);
        }
        if (!LogActive) return;
        float age = elapsed - logBegan;
        bool wasReleased=logReleased;
        if (!logReleased && age >= releaseDelay)
        {
            logReleased = true; LogsReleased++; logStation = logTruckDistance; lastBounce = -1;
            logContactPositions.Clear();
            singleLog.gameObject.SetActive(true); if(!(Revision?.RainActive ?? false))ui?.PublishWarning("트럭에서 통나무가 떨어졌다!");
        }
        if (!logReleased) return;
        float t = age - releaseDelay, duration = S("logSeconds");
        float u = Mathf.Clamp01(t / Mathf.Max(.1f, duration * .3f));
        float fromLane = -S("laneWidth") * 2 - S("medianShoulder") * 2 - S("medianWidth");
        float laneNow = Mathf.Lerp(fromLane, logLane, Mathf.SmoothStep(0, 1, u));
        if (u >= 1) laneNow += Mathf.Sin(t * 3.7f) * .55f + Mathf.Sin(t * 6.1f) * .2f;
        // Height of the log's underside above the road: an arc off the truck, then shrinking bounces.
        float bounce = u < 1 ? .25f + Mathf.Sin(u * Mathf.PI) * S("logBounceHeight")
            : Mathf.Abs(Mathf.Sin(t * 4.3f)) * Mathf.Lerp(1.4f, .15f, Mathf.Clamp01(t / duration));
        float speed=S("logSpeed")*HighwayChapter2Rules.LogSpeedBoost;
        float d = logStation - speed * t;
        Route.Sample(d, false, out var p, out var forward);
        HighwayChapter2Rules.RollingLogPose(p, forward, laneNow, t, bounce, speed, logRadius, logHalfLength, logCentreOffset,
            out var pivot, out var rotation, out var centre);
        var previousRotation=wasReleased ? singleLog.rotation : rotation;
        var previousCentre=wasReleased ? singleLog.position+previousRotation*logCentreOffset : centre;
        singleLog.SetPositionAndRotation(pivot, rotation);
        if (bounce < .25f && t - lastBounce > .35f) { lastBounce = t; var contact = centre - Vector3.up * (logRadius - .05f); feedback?.Dust(contact); feedback?.WoodChips(contact); }
        foreach (var helper in ExtraHelpBuffScript.ActiveHelpers)
            if (HelperHazardContact.Eligible(helper,Player) && !logHelpers.Contains(helper) && SweptHit(helper.GetComponent<Collider>()))
                HelperHazardContact.Once(helper,Player,logHelpers,HighwayChapter2Rules.RollingLogDamageFraction);
        if (!logHit && SweptHit(playerCollider))
        { logHit = true; Player.ApplyDamage(Player.MaxHealth * HighwayChapter2Rules.RollingLogDamageFraction, PlayerDamageCause.Other); }
        if (t >= duration)
        {
            LogActive = false; logDone = true; singleLog.gameObject.SetActive(false);
            if(rainLogPass)ui?.ReleaseHazard();
        }

        bool SweptHit(Collider contact)
        {
            if(!logCollider || !logCollider.enabled || !contact || !contact.enabled)return false;
            var position=contact.transform.position;
            if(!logContactPositions.TryGetValue(contact,out var previous))previous=position;
            logContactPositions[contact]=position;
            float travel=((centre-previousCentre)-(position-previous)).magnitude;
            int steps=Mathf.Clamp(Mathf.CeilToInt(travel/.4f),1,32);
            for(int i=1;i<=steps;i++)
            {
                float fraction=i/(float)steps;
                var roll=Quaternion.Slerp(previousRotation,rotation,fraction);
                var logPivot=Vector3.Lerp(previousCentre,centre,fraction)-roll*logCentreOffset;
                if(Physics.ComputePenetration(logCollider,logPivot,roll,contact,Vector3.Lerp(previous,position,fraction),
                    contact.transform.rotation,out _,out _))return true;
            }
            return false;
        }
    }

    private void TickWorkers(float dt)
    {
        float pd = Route.Distance;
        bool active = pd >= S("workAt") - S("workLead") && pd <= S("workAt") + S("workTail");
        if (active && elapsed >= nextCone && workers.Length > 0)
        {
            var available = thrownCones.FirstOrDefault(t => t != null && !t.gameObject.activeSelf);
            if (available != null)
            {
                int index = Mathf.FloorToInt(elapsed / S("coneInterval")) % workers.Length;
                var worker = workers[index];
                var animation = workerAnimators[index];
                if (animation != null && animation.HasState(0, Animator.StringToHash("attack_once"))) animation.Play("attack_once", 0, 0);
                float at = Mathf.Min(S("workAt") + S("workTail"), pd + S("runSpeed") * (S("coneFlight")+ConeWindup));
                Route.Sample(at, false, out var centre, out var forward);
                float lane = (index % 2 == 0 ? -1 : 0) * S("laneWidth");
                var hand=workerHands[index] ? workerHands[index] : worker;
                available.SetPositionAndRotation(hand.position,Quaternion.identity);
                var landing=centre+Vector3.Cross(Vector3.up,forward)*lane+Vector3.up*.01f;
                Revision?.ShowConeLanding(available,landing);
                cones.Add(new ConeFlight { t=available,hand=hand,animator=animation,from=hand.position,
                    to=landing,began=elapsed });
                available.gameObject.SetActive(true); nextCone = elapsed + S("coneInterval");
                feedback?.Dust(worker.position);
            }
        }
        for (int i = cones.Count - 1; i >= 0; i--)
        {
            var cone=cones[i];
            if(!cone.t || !cone.t.gameObject.activeSelf)
            {
                Revision?.HideConeLanding(cone.t);cones.RemoveAt(i);continue;
            }
            if(!cone.hand)cone.released=true; // A suspended pre-windup-version flight already has a launch point.
            if(!cone.released)
            {
                if(cone.hand)cone.from=cone.hand.position;
                cone.t.position=cone.from;
                if(elapsed-cone.began<ConeWindup)continue;
                cone.released=true;cone.began=elapsed;
            }
            float u=(elapsed-cone.began)/S("coneFlight");
            if(u>=1 || cone.hit)Revision?.HideConeLanding(cone.t);
            if(u>=1.3f)
            {
                cone.t.gameObject.SetActive(false);cones.RemoveAt(i);
                if(cone.animator)cone.animator.Play("idle",0,0);
                continue;
            }
            float flight=Mathf.Clamp01(u);
            var rotation=Quaternion.Euler(360f*flight,0,0);
            var pivot=Vector3.up*.4975f;
            var basePoint=Vector3.Lerp(cone.from,cone.to,flight)+Vector3.up*(Mathf.Sin(flight*Mathf.PI)*2.5f);
            cone.t.SetPositionAndRotation(u>=1?cone.to:basePoint+pivot-rotation*pivot,u>=1?Quaternion.identity:rotation);
            foreach (var helper in ExtraHelpBuffScript.ActiveHelpers)
                if (HelperHazardContact.Eligible(helper,Player) && Vector3.Distance(cone.t.position,helper.transform.position+Vector3.up)<1.3f)
                    HelperHazardContact.Once(helper,Player,cone.helpers,S("coneDamage"));
            if (!cone.hit && Vector3.Distance(cone.t.position, Player.transform.position + Vector3.up) < 1.3f)
            { cone.hit = true; Revision?.HideConeLanding(cone.t); Player.ApplyDamage(Player.MaxHealth * S("coneDamage"), PlayerDamageCause.Other); feedback?.Dust(cone.t.position); }
        }
        if (active)
        {
            Route.Sample(S("workAt"),false,out var workCentre,out var workForward);
            workCentre+=Vector3.Cross(Vector3.up,workForward)*HighwayChapter2Data.Lane(S("workLane"));
            foreach (var helper in ExtraHelpBuffScript.ActiveHelpers)
                if (HelperHazardContact.Eligible(helper,Player) && HelperHazardContact.Footprint(helper.transform.position,workCentre,workForward,S("followGap"),S("vehicleWidth")*.5f))
                    HelperHazardContact.Once(helper,Player,workHelpers,S("coneDamage"));
        }
        float lateral=Mathf.Abs(RouteFrame.Lane(Player.transform.position,pd)-HighwayChapter2Data.Lane(S("workLane")));
        bool truckContact=Mathf.Abs(pd-(S("workAt")+20f))<=4.02f && lateral<=1.85f;
        if (!workContact && (truckContact || active && Mathf.Abs(pd-S("workAt"))<S("followGap") && lateral<S("vehicleWidth")*.5f))
        { workContact = true; Player.ApplyDamage(Player.MaxHealth * S("coneDamage"), PlayerDamageCause.Roadblock); }
    }

    void OnPlayerDamaged(float amount,PlayerDamageCause cause)
    {
        if(Player && Player.currentHealth<=0)HideTelegraphs();
    }
    void HideTelegraphs()
    {
        Revision?.HideTelegraphs();
        if(deer)deer.ResetForRun();
        ui?.ClearNotices();
    }
    private void OnDisable()
    {
        if(Player)Player.DamageTaken-=OnPlayerDamaged;
        HideTelegraphs(); RestoreClock(); Running = false;ui?.SetRush(false); GameSpeed.SetSectionScale(1f);
        if(canopyBlend.Count!=0)SetTollCanopyOpacity(1f);
        if (Active == this) Active = null;
    }
}
