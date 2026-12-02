using System;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyScript_space))]
public sealed class HighwayVehicleEnemy : MonoBehaviour
{
    public Transform body;
    public TMP_Text healthNumber;
    public Renderer[] lamps = Array.Empty<Renderer>();
    public TrailRenderer[] speedTrails = Array.Empty<TrailRenderer>();
    public ParticleSystem[] idleSmoke = Array.Empty<ParticleSystem>();
    public Material blurMaterial;
    public Vector2 footprint;
    public HighwayVehicleKind kind;
    public HighwayVehicleRoute routeChoice;
    public float station, laneIndex, spawnAt, speed;
    public int group;
    public bool accidentFront;
    public Action<HighwayVehicleEnemy> Defeated;
    internal Action<HighwayVehicleEnemy> MembershipChanged;
    public Action<HighwayVehicleEnemy, BulletScript> ProjectileHit;
    public EnemyScript_space Combat { get; private set; }
    public BossCombatant Boss { get; private set; }
    public float Distance { get; set; }
    public float Lane { get; private set; }
    public float FormationApproachSpeed { get; set; } = -1f;
    public float ApproachSpeed => FormationApproachSpeed>=0?FormationApproachSpeed:HighwayChapter2Rules.ApproachSpeed(laneIndex,speed) * (routeChoice == HighwayVehicleRoute.Open ? 1.2f : 1f);
    private Transform originalBody, escortBody;
    private Vector2 originalFootprint;
    private Vector3 originalColliderCenter, originalColliderSize;
    private bool originalBodyCached;
    private int reviewCoinReward=-1;
    public void ConfigureReviewTraffic(int row,float at,float approach,float velocity,float health,int coins)
    {
        group=row;station=Distance=at;spawnAt=approach;speed=velocity;
        reviewCoinReward=coins;ApplyHealthVariation(health,.07f);
    }
    public bool Active { get; private set; }
    public bool Spawned { get; private set; }
    public bool FastContact { get; private set; }
    public bool Dead => Combat != null && Combat.IsDead;
    public float HalfLength => footprint.y;
    public float HalfWidth => footprint.x;
    private Collider contact;
    float groundedLift;
    public void AlignVisualToRoad()
    {
        if (!body) return;
        var b = HighwayChapter2Revision.LocalVisualBounds(body, transform);
        if (b.size.y <= .05f) return;
        groundedLift = .125f - HighwayChapter2Data.Value("vehicleGroundClearance") - b.min.y;
        if (healthNumber && healthNumber.transform.parent != transform)
        {
            var label = healthNumber.transform.parent;
            label.localPosition = new Vector3(0f, b.max.y + .72f, -.15f);
            healthNumber.fontStyle = FontStyles.Bold;
            healthNumber.outlineColor = new Color32(15,22,28,255);
            healthNumber.outlineWidth = .24f;
        }
    }
    Transform ordinaryOpenBody, emergencyTriangle;
    Vector2 ordinaryFootprint;
    Vector3 ordinaryBoxCenter, ordinaryBoxSize;
    public void ConfigureSpeedRaceBody(Transform graphic)
    {
        if(!graphic||!body||routeChoice!=HighwayVehicleRoute.Open)return;
        if(contact is BoxCollider hull)
        {
            if(!ordinaryOpenBody){ordinaryFootprint=footprint;ordinaryBoxSize=hull.size;ordinaryBoxCenter=hull.center;}
            var fitted=HighwayChapter2Revision.LocalVisualBounds(graphic,transform);
            hull.center=fitted.center;
            hull.size=fitted.size;
            footprint=new Vector2(fitted.extents.x,fitted.extents.z);
        }
        if(!ordinaryOpenBody)ordinaryOpenBody=body;
        ordinaryOpenBody.gameObject.SetActive(false);
        body=graphic;
        speed=Mathf.Max(speed*1.28f,15f);
        spawnAt=Mathf.Min(spawnAt,station-110f);
        CacheBodyVisuals();
        AlignVisualToRoad();
        Show(false);
    }
    private EncounterPlacementRow placement;
    private MaterialPropertyBlock tint;
    private bool contacted;
    private MeshFilter[] bodyMeshes = Array.Empty<MeshFilter>();
    private Vector3 lastPosition;
    private MeshRenderer mainRenderer;
    private Camera viewCamera;
    private int displayedHealth=int.MinValue;
    public int VisibilityChecks { get; private set; }
    public bool HealthLabelVisible => healthNumber!=null&&healthNumber.transform.parent.gameObject.activeSelf;
    public Collider ContactCollider => contact;

    private void Awake()
    {
        Combat = GetComponent<EnemyScript_space>();
        Boss = GetComponent<BossCombatant>();
        contact = GetComponent<Collider>();
        tint = new MaterialPropertyBlock();
        emergencyTriangle=transform.Find("Red emergency triangle");
        if(emergencyTriangle)
        {
            var stripe=emergencyTriangle.Find("Reflective centre");
            if(stripe){stripe.localPosition=new Vector3(0,.13f,.055f);stripe.localScale=new Vector3(.38f,.075f,.012f);}
        }
        CacheBodyVisuals();
        viewCamera=Camera.main;
        lastPosition = transform.position;
    }

    private void CacheBodyVisuals()
    {
        bodyMeshes=body?body.GetComponentsInChildren<MeshFilter>(true):Array.Empty<MeshFilter>();
        mainRenderer=null;
        if(body!=null)foreach(var renderer in body.GetComponentsInChildren<MeshRenderer>(true))
            if(mainRenderer==null||renderer.bounds.size.sqrMagnitude>mainRenderer.bounds.size.sqrMagnitude)mainRenderer=renderer;
    }

    public bool MakeTankerEscort(HighwayVehicleEnemy truck)
    {
        if(placement==null||!placement.enabled||truck==null||!truck.body)return false;
        if(kind!=HighwayVehicleKind.Box)
        {
            if(contact is not BoxCollider myBox||truck.ContactCollider is not BoxCollider theirBox)return false;
            if(!originalBodyCached)
            {
                originalBodyCached=true;originalBody=body;originalFootprint=footprint;
                originalColliderCenter=myBox.center;originalColliderSize=myBox.size;
            }
            if(originalBody)originalBody.gameObject.SetActive(false);
            if(!escortBody)
            {
                escortBody=Instantiate(truck.body,transform,false);
                escortBody.name="Tanker escort truck body";
                foreach(var collider in escortBody.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            }
            body=escortBody;body.gameObject.SetActive(false);CacheBodyVisuals();
            footprint=truck.footprint;myBox.center=theirBox.center;myBox.size=theirBox.size;
        }
        kind=HighwayVehicleKind.Box;
        Combat.ApplyStat(placement.damage,placement.health*HighwayChapter2Rules.TankerEscortHealthBoost,placement.tier);
        return true;
    }

    public void ApplyHealthVariation(float multiplier,float minMultiplier=1f)
    {
        // Use authored bases: ApplyStat owns the single campaign-difficulty multiplication.
        if(placement!=null)Combat.ApplyStat(placement.damage,placement.health*Mathf.Clamp(multiplier,minMultiplier,5f),placement.tier);
    }

    public void UseEncounterLane(float index)
    {
        laneIndex=Mathf.Clamp(index,0,2);
        Lane=HighwayChapter2Data.Lane(laneIndex);
    }

    public void ConfigurePlacement(EncounterPlacementRow row)
    {
        placement = row;
        kind = row.vehicleKind; routeChoice = row.vehicleRoute;
        station = row.vehicleStation; laneIndex = row.vehicleLane; spawnAt = row.vehicleSpawnAt;
        speed = row.moveSpeed; group = row.vehicleGroup; accidentFront = row.vehicleFront;
        if (Combat == null) Combat = GetComponent<EnemyScript_space>();
        Combat.ApplyStat(row.damage, row.health, row.tier);
        Combat.ConfigureRewards(row.dropBonusAltar, row.coinReward);
    }

    public void ResetForRun()
    {
        gameObject.SetActive(true);
        if (Combat == null) Combat = GetComponent<EnemyScript_space>();
        // EnemyScript_space's existing OnEnable is the combat-life reset, including score/reward ownership.
        Combat.enabled = false; Combat.enabled = true;
        FormationApproachSpeed=-1f;reviewCoinReward=-1;
        if(originalBodyCached && contact is BoxCollider hull)
        {
            if(escortBody)escortBody.gameObject.SetActive(false);
            body=originalBody;footprint=originalFootprint;hull.center=originalColliderCenter;hull.size=originalColliderSize;
            CacheBodyVisuals();
        }
        if(ordinaryOpenBody)
        {
            if(body && body!=ordinaryOpenBody)body.gameObject.SetActive(false);
            body=ordinaryOpenBody;footprint=ordinaryFootprint;
            if(contact is BoxCollider box){box.center=ordinaryBoxCenter;box.size=ordinaryBoxSize;}
            CacheBodyVisuals();
        }
        if (placement != null) ConfigurePlacement(placement);
        Distance = station; Lane = HighwayChapter2Data.Lane(laneIndex);
        Active = Spawned = contacted = false;
        MembershipChanged?.Invoke(this);
        Show(false);
    }

    public void Activate(bool fast, float coinMultiplier)
    {
        if (Spawned || placement == null || !placement.enabled) return;
        FastContact = fast; Spawned = Active = true;
        MembershipChanged?.Invoke(this);
        Combat.ConfigureRewards(placement.dropBonusAltar, Mathf.RoundToInt((reviewCoinReward>=0?reviewCoinReward:placement.coinReward) * coinMultiplier));
        Show(true);
    }

    public void Retire()
    {
        bool wasActive=Active;
        Active = false;
        if(wasActive)MembershipChanged?.Invoke(this);
        Show(false);
    }
    public void Skip() { Spawned = true; Retire(); }

    private void Show(bool visible)
    {
        displayedHealth=int.MinValue;
        if (body != null) body.gameObject.SetActive(visible);
        if(emergencyTriangle)emergencyTriangle.gameObject.SetActive(visible);
        if (!visible && healthNumber != null) healthNumber.transform.parent.gameObject.SetActive(false);
        if (contact == null) contact = GetComponent<Collider>();
        if (contact != null) contact.enabled = visible && !Dead;
        foreach (var trail in speedTrails) if (trail != null) { trail.emitting = visible && FastContact; if (!visible) trail.Clear(); }
    }

    public void Place(HighwayRoute route, bool branch)
    {
        SamplePose(route,Distance,branch,out var position,out var rotation);transform.SetPositionAndRotation(position,rotation);
    }
    public void SamplePose(HighwayRoute route,float distance,bool branch,out Vector3 position,out Quaternion rotation)
    {
        route.Sample(distance,branch,out var centre,out var forward);
        var slope=route.Point(Mathf.Min(route.length,distance+.5f),branch)-route.Point(Mathf.Max(0,distance-.5f),branch);
        position=centre+Vector3.Cross(Vector3.up,forward)*HighwayChapter2Data.Lane(laneIndex)+Vector3.up*(HighwayChapter2Data.Value("vehicleGroundClearance")+groundedLift);
        rotation=Quaternion.LookRotation(slope.sqrMagnitude>.001f?-slope.normalized:-forward);
    }

    public bool ResolveFastContact(PlayerScript player)
    {
        if (!Active || contacted || Dead) return true;
        var owner = HighwayChapter2Controller.For(player);
        bool postToll = owner && owner.IsPostTollTraffic(this);
        if (!FastContact && !postToll) return false;
        contacted = true;
        float loss = HighwayChapter2Rules.ContactDamage(Combat.CurrentHealth, player.MaxHealth, FastContact, HighwayChapter2Data.Value("fastDamage"));
        if (postToll)
        {
            owner.ApplyPostTollTrafficImpact(player, loss, group);
            Retire(); // Contact consumes the car, including shielded hits and later members of the same row.
            return true;
        }
        if (owner == null) player.ApplyDamage(loss, PlayerDamageCause.Traffic);
        else if (!owner.TryApplyFastTrafficImpact(player, loss)) { Retire(); return true; }
        Combat.EnemyDeath();
        return true;
    }

    public void OnCombatDeath()
    {
        if (!Active) return;
        Active = false;
        MembershipChanged?.Invoke(this);
        Defeated?.Invoke(this);
        Show(false);
    }

    private void LateUpdate()
    {
        if (!Active || Dead) return;
        bool moved = (transform.position - lastPosition).sqrMagnitude > .0001f;
        lastPosition = transform.position;
        foreach (var trail in speedTrails) if (trail != null) trail.emitting = FastContact && moved;
        if (FastContact && moved && blurMaterial != null)
        {
            foreach (var mesh in bodyMeshes)
                for (int i = 1; i <= 2; i++)
                    Graphics.DrawMesh(mesh.sharedMesh, Matrix4x4.Translate(-transform.forward * ApproachSpeed * .025f * i) * mesh.transform.localToWorldMatrix,
                        blurMaterial, gameObject.layer, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }
        var player = HighwayChapter2Controller.Active != null ? HighwayChapter2Controller.Active.Player : null;
        bool clearView = player != null && Vector3.Dot(transform.position - player.transform.position, player.transform.forward) < HighwayChapter2Data.Value("clearViewAhead");
        foreach (var smoke in idleSmoke)
            if (smoke != null)
            {
                if (clearView) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                else if (!smoke.isPlaying) smoke.Play(true);
            }
        if (lamps.Length == 0) return;
        if (tint == null) tint = new MaterialPropertyBlock();
        for (int i = 0; i < lamps.Length; i++)
        {
            if (lamps[i] == null) continue;
            Color color = kind == HighwayVehicleKind.Police ? (i % 2 == 0 ? Color.red : Color.blue) : new Color(1, .55f, .02f);
            color *= Mathf.Repeat(Time.time * 3 + i * .5f, 1) < .5f ? 1 : .15f;
            tint.SetColor("_BaseColor", color); tint.SetColor("_EmissionColor", color * 2);
            lamps[i].SetPropertyBlock(tint);
        }
    }

    // Called with the final camera pose, just before the shared crowd/plate layout.
    internal void PrepareHealthLabel(Camera camera, PlayerScript player)
    {
        if (!healthNumber || !isActiveAndEnabled || Dead || !player) return;
        viewCamera = camera;
        bool visible = Vector3.Dot(transform.position-player.transform.position, player.transform.forward)>1f && BodyVisibleToPlayer();
        var labelRoot = healthNumber.transform.parent;
        if (labelRoot.gameObject.activeSelf != visible) labelRoot.gameObject.SetActive(visible);
        if (!visible || !healthNumber.isActiveAndEnabled || !healthNumber.canvas || !healthNumber.canvas.isActiveAndEnabled) return;
        int health = Mathf.CeilToInt(Combat.CurrentHealth);
        if (health != displayedHealth)
        {
            displayedHealth = health;
            var value = health.ToString("N0");
            if (healthNumber.text != value) MaterText.Set(healthNumber,value);
            var color = kind==HighwayVehicleKind.Tanker ? new Color(1,.86f,.1f) : Color.white;
            if (healthNumber.color != color) healthNumber.color = color;
        }
        if (EnemyHealthReadoutLayout.RotationChanged(labelRoot.rotation,camera.transform.rotation)) labelRoot.rotation = camera.transform.rotation;
    }

    private bool BodyVisibleToPlayer()
    {
        if(viewCamera==null)viewCamera=Camera.main;
        if(mainRenderer==null||viewCamera==null||!mainRenderer.enabled||mainRenderer.forceRenderingOff||!mainRenderer.gameObject.activeInHierarchy)return false;
        var chapter=HighwayChapter2Controller.Active;
        float labelDistance=Mathf.Max(70f, HighwayChapter2Data.Value("healthLabelDistance"));
        if(chapter==null||chapter.Player==null||(transform.position-chapter.Player.transform.position).sqrMagnitude>labelDistance*labelDistance)return false;
        VisibilityChecks++;
        var bounds=mainRenderer.bounds;float left=float.PositiveInfinity,right=float.NegativeInfinity,bottom=float.PositiveInfinity,top=float.NegativeInfinity;
        for(int i=0;i<8;i++)
        {
            var p=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
            var screen=viewCamera.WorldToViewportPoint(p);if(screen.z<=viewCamera.nearClipPlane)continue;
            left=Mathf.Min(left,screen.x);right=Mathf.Max(right,screen.x);bottom=Mathf.Min(bottom,screen.y);top=Mathf.Max(top,screen.y);
        }
        if(right<0||left>1||top<0||bottom>1||(top-bottom)*viewCamera.pixelHeight<HighwayChapter2Data.Value("healthLabelPixels"))return false;
        var target=healthNumber.transform.parent.position;var ray=target-viewCamera.transform.position;
        if(Physics.Raycast(viewCamera.transform.position,ray.normalized,out var hit,Mathf.Max(0,ray.magnitude-.1f),~0,QueryTriggerInteraction.Ignore)
            &&hit.collider.GetComponentInParent<PlayerScript>()==null)return false;
        var sight=new Ray(viewCamera.transform.position,ray.normalized);
        var active=chapter.ActiveVehicles;
        for(int i=0;i<active.Count;i++)
        {
            var other=active[i];
            if(other!=this&&other.Active&&!other.Dead&&other.ContactCollider!=null&&other.ContactCollider.enabled
                &&other.ContactCollider.Raycast(sight,out _,Mathf.Max(0,ray.magnitude-.1f)))return false;
        }
        return true;
    }
}
