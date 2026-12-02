using System.Collections.Generic;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// This chapter owns the clocks and geometry; no global gameplay rules outside HighWay.
public sealed partial class HighwayChapter2Revision
{
    public const float TunnelFrom=247f, TunnelTo=332f, TunnelCollapse=316f, TunnelStop=309f;
    // Visual tunnel starts earlier; original combat/work-lane stations stay authored.
    public const float TunnelVisualFrom=TunnelTo-200f;
    public const float RubbleHealth=15000f, RubbleSeconds=15f, RainSeconds=15f;
    public const float RainAt=1419f, LeftClosureFrom=1251f, LeftClosureTo=1270f;
    const float BalconyRailFrom=1308f, BalconyRailTo=1422f, BalconyRailInner=5f, BalconyRailOuter=9.5f;
    static readonly float[] RoadsterTriggers={474f,618f,925f,993f};
    public static bool IsRoadsterMeeting(float d)
    {
        foreach(float t in RoadsterTriggers) if(d>=t+22f&&d<=t+49f)return true;
        return false;
    }
    public static float TunnelCameraWeight(float d)
        => Mathf.SmoothStep(0,1,Mathf.InverseLerp(TunnelVisualFrom-10f,TunnelVisualFrom+10f,d))
         * (1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(TunnelTo+1f,TunnelTo+12f,d)));
    // Wave A fitted this trigger to CruiserRider. Preserve its measured size across visual swaps.
    static readonly Vector3 MotorcycleColliderSize = new(1.21074748f, 2.45f, 3.132664f);
    const string CruiserDirectory = "Highway/MeshyCruiser/";
    // Root-local compressed FBX vertices. Yaw aligns the lower tire centroids,
    // then pitch levels their contacts. Offsets center the uniformly scaled mesh on the mover.
    // Front/rear contact XZ coordinates are in metres after this fitting transform.
    static readonly (string asset, float yaw, float pitch, float scale, Vector3 offset, Vector2 front, Vector2 rear)[] HarleyFits =
    {
        ("HarleyAjusshiA", -90.426827f, -2.715099f, 194.17493f, new Vector3(.03448858f, 1.18673084f, -.03422900f), new Vector2(.03588f, 1.35146f), new Vector2(.16884f, -.88526f)),
        ("HarleyAjusshiB", -25.039524f,   .970305f, 164.97096f, new Vector3(-.01508491f, 1.22810307f, -.00892092f), new Vector2(.14696f, 1.08242f), new Vector2(.15481f, -1.01916f)),
        ("HarleyAjusshiC", -90.030877f,  -.214709f, 181.40288f, new Vector3(-.00312998f, 1.22013877f,  .02376985f), new Vector2(.00041f, 1.25983f), new Vector2(.03472f, -1.25646f))
    };
    const int MotorcycleRows = 6;
    readonly HighwayRevisionMover[] motorcyclePool = new HighwayRevisionMover[MotorcycleRows * 2];
    static readonly Vector3 BottleSize=new(.33f,.81f,.33f);
    static readonly Vector3 RoadsterSize=new(2.25f,1.35f,4.7f);
    readonly List<Material> novemberMaterials=new();
    readonly List<Renderer> hiddenOriginalPaint=new();
    readonly List<GameObject> hiddenScenery=new();
    // Derived rendering data is rebuilt with the scene, not serialized in a suspended run.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<HighwayChapter2Revision,
        List<(MeshFilter filter,Mesh original,Mesh clipped)>> bottleClipsByRun=new();
    List<(MeshFilter filter,Mesh original,Mesh clipped)> bottleSceneryClips=>bottleClipsByRun.GetOrCreateValue(this);
    readonly List<(Renderer renderer,bool hidden)> tunnelMuteRenderers=new();
    readonly List<(Canvas canvas,bool enabled)> tunnelMuteCanvases=new();
    bool tunnelMutesActive;
    Transform tunnel, tunnelFire, rainSheet;
    readonly HighwayRevisionMover[] tunnelTrafficPool=new HighwayRevisionMover[12];
    const float FireRearStart=6.8f, FireRearEnd=.35f;
    public static float TunnelFireStation(float elapsed)
        => Mathf.Lerp(TunnelStop-FireRearStart,TunnelStop-FireRearEnd,Mathf.Clamp01(elapsed/RubbleSeconds));
    NoryangjinBreakable rubble;
    ParticleSystem rain;
    TMP_Text escapeTime;
    float escapeElapsed, rainElapsed;
    float rainLogWarnedAt;
    bool collapseStarted, timerArmed, rainStarted, rainLogUsed, ownsFog;
    Color oldFogColor;
    FogMode oldFogMode;
    bool oldFog;
    float oldFogDensity, oldFogStart, oldFogEnd;
    Camera tunnelCamera;
    CameraClearFlags oldClear;
    Color oldCameraColor;
    GameObject roadsterPrefab;
    Material tunnelRoofFinish, tunnelPanels, tunnelLight;
    readonly List<Mesh> tunnelMeshes=new();
    static readonly Color TunnelConcrete=Color.white, TunnelPanelColor=Color.white, TunnelWhite=new(1f,.98f,.91f);
    readonly Material[] roadsterFinish=new Material[5];
    public bool RubbleBlocksTraffic=>collapseStarted && rubble && rubble.Alive;
    internal bool WaitingForRubble=>rubble && (!collapseStarted || rubble.Alive);
    public bool RainActive => rainStarted && rainElapsed<RainSeconds;
    public void EndNovemberEffects()
    {
        MuteDistantRewardLabels(false);
        RestoreNovemberWeather();
        if(escapeTime)escapeTime.transform.parent.gameObject.SetActive(false);
        if(rainSheet)rainSheet.gameObject.SetActive(false);
        if(tunnelFire)tunnelFire.gameObject.SetActive(false);
    }

    Material NovemberMaterial(Color color)
    {var m=Material(color);novemberMaterials.Add(m);return m;}
    void DisposeNovember()
    {
        foreach(var entry in policeHoodHeights)
            if(entry.Key){var p=entry.Key.localPosition;p.y=entry.Value;entry.Key.localPosition=p;}
        policeHoodHeights.Clear();
        RestoreStaticBackground();
        DisposeRoadsideScenery();
        MuteDistantRewardLabels(false);
        tunnelMuteRenderers.Clear();tunnelMuteCanvases.Clear();
        RestoreNovemberWeather();
        if(escapeTime)Destroy(escapeTime.transform.parent.gameObject);
        escapeTime=null;
        foreach(var v in hiddenOriginalPaint)if(v)v.enabled=true;
        hiddenOriginalPaint.Clear();
        foreach(var obj in hiddenScenery)if(obj)obj.SetActive(true);
        hiddenScenery.Clear();
        foreach(var item in bottleSceneryClips)
        {
            if(item.filter&&item.filter.sharedMesh==item.clipped)item.filter.sharedMesh=item.original;
            var collider=item.filter?item.filter.GetComponent<MeshCollider>():null;
            if(collider&&collider.sharedMesh==item.clipped)collider.sharedMesh=item.original;
            if(item.clipped)Destroy(item.clipped);
        }
        bottleSceneryClips.Clear();
        foreach(var m in novemberMaterials)if(m)Destroy(m);
        novemberMaterials.Clear();
        foreach(var mesh in tunnelMeshes)if(mesh)Destroy(mesh);
        tunnelMeshes.Clear();trafficConeMesh=petMesh=petHighlight=barrierMesh=null;
        tunnelCutawayFinishes.Clear();
        System.Array.Clear(roadsterFinish,0,roadsterFinish.Length);
        bottleShell=bottleCap=null;
    }
    void PrepareNovember()
    {
        // WarmMovers has already built the shared motorcycle/bottle assets.
        escapeElapsed=rainElapsed=0;
        rainLogWarnedAt=-1f;
        collapseStarted=timerArmed=rainStarted=rainLogUsed=false;
        var seam=NovemberMaterial(new Color(.21f,.225f,.22f));
        var cement=NovemberMaterial(new Color(.52f,.52f,.45f));
        var rock=new[]{NovemberMaterial(new Color(.32f,.32f,.30f)),NovemberMaterial(new Color(.255f,.26f,.24f)),
            NovemberMaterial(new Color(.40f,.37f,.32f))};
        tunnel=new GameObject("Guryong tunnel - common route").transform;tunnel.SetParent(root,false);
        Pose(tunnel,TunnelFrom,0,0,false);
        BuildLook5Road();
        BuildLook5Worksite();
        foreach(var renderer in tunnel.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=renderer.name=="Tunnel running surface";
        }
        PrepareTunnelFire();
        // Fixed absolute HP, same combat path and comic pause as chapter bosses.
        var pile=new GameObject("Tunnel collapse rubble boss");pile.transform.SetParent(root,false);
        Pose(pile.transform,TunnelCollapse,0,.12f,false);
        if(!BuildLook5Rubble(pile.transform))
        {
            var rng=new System.Random(728);
            for(int row=0;row<3;row++)
            for(int col=0;col<7-row;col++)
            {
                var b=GameObject.CreatePrimitive(PrimitiveType.Cube);b.name="Broken concrete slab";
                b.GetComponent<Collider>().enabled=false;b.GetComponent<Renderer>().sharedMaterial=(row+col)%4==0?cement:rock[(row+col)%rock.Length];
                var t=b.transform;t.SetParent(pile.transform,false);
                float x=(col-(6-row)*.5f)*(1.87f+row*.28f);
                t.localPosition=new Vector3(x,.42f+row*.9f+(float)rng.NextDouble()*.46f,(float)rng.NextDouble()*1.2f-.6f);
                t.localScale=new Vector3(2.28f+(float)rng.NextDouble()*.4f,1.28f+(float)rng.NextDouble()*.45f,1.62f);
                t.localRotation=Quaternion.Euler(rng.Next(-37,38),rng.Next(0,180),rng.Next(-30,31));
            }
            var crackGlow=NovemberMaterial(new Color(.83f,.40f,.16f));
            for(int col=0;col<5;col++)
            {
                var origin=new Vector3(-4.6f+col*2.3f,1.6f+(col%2)*.55f,-1.14f);
                for(int segment=0;segment<3;segment++)
                {
                    var crack=Surface(pile.transform,"Glowing fracture on the firing face",
                        origin+new Vector3((segment%2==0?1:-1)*.11f,segment*.34f,0),
                        new Vector3(.043f,.39f,.018f),crackGlow);
                    crack.localRotation=Quaternion.Euler(0,0,segment%2==0?33f:-23f);
                }
            }
        }
        // Keep child meshes noncolliding. One bullet-only volume spans both playable lanes.
        rubble=pile.AddComponent<NoryangjinBreakable>();
        rubble.armOnRunStart=false;rubble.showHealth=true;rubble.halfWidth=6.45f;rubble.halfDepth=1.45f;rubble.coins=0;
        rubble.healthLabelHeight=4.5f;rubble.healthLabelFrontOffset=2f;
        rubble.Bind(null);
        rubble.Broke+=target=>owner.feedback?.Shatter(target.transform.position);
        var rubbleHitbox=pile.transform.Find(NoryangjinBreakable.BlockHitVolumeName).GetComponent<BoxCollider>();
        rubbleHitbox.size=new Vector3(13.4f,4.2f,3.2f);rubbleHitbox.center=new Vector3(0,2.1f,0);
        var boss=pile.AddComponent<BossCombatant>();
        boss.encounterId="ch2-tunnel-rubble";boss.displayName="터널 돌무더기";boss.revealDistance=24f;boss.projectileWeaknessMultiplier=4.6f;
        rubble.ResetForRun();pile.SetActive(false);
        CreateEscapeTimer();
        foreach(var wall in FindObjectsByType<AuthoredBonusWall>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(wall.gameObject.scene!=gameObject.scene)continue;
            foreach(var r in wall.GetComponentsInChildren<Renderer>(true))tunnelMuteRenderers.Add((r,r.forceRenderingOff));
            foreach(var c in wall.GetComponentsInChildren<Canvas>(true))
                if(c.renderMode==RenderMode.WorldSpace)tunnelMuteCanvases.Add((c,c.enabled));
        }

        roadsterPrefab=Resources.Load<GameObject>("Highway/Nov28/roadster");
        for(int i=0;i<9;i++)
        {
            var m=CreateMover(roadsterPrefab?roadsterPrefab:(sedan?sedan.body.gameObject:null),"Open road supercar",RoadsterSize,HighwayRevisionMover.Motion.Roadster);
            if(m)FitRoadster(m.transform,i);
        }
        PrepareTunnelTraffic();
        PrepareRain();
        PrepareLeftClosure(cement);
        PrepareGuidePaint();
        PrepareBottleGuardrail();
        ImproveWorkCutFaces(rock,seam);
        ImproveFatalPothole(rock,seam);
    }
    Transform AddNovemberCruiser(Transform parent, ref int variant)
    {
        for (int offset = 0; offset < HarleyFits.Length; offset++)
        {
            int candidate = (variant + offset) % HarleyFits.Length;
            var fit = HarleyFits[candidate];
            var harley = Resources.Load<GameObject>(CruiserDirectory + fit.asset);
            if (!harley) continue;
            variant = candidate; // CreateMover needs this rider's measured tire contacts.
            var visual = new GameObject("Meshy cruiser rider").transform;
            visual.SetParent(parent, false);
            var model = Instantiate(harley, visual, false).transform;
            model.localRotation = Quaternion.AngleAxis(fit.pitch, Vector3.right) * Quaternion.AngleAxis(fit.yaw, Vector3.up);
            model.localScale = Vector3.one * fit.scale;
            model.localPosition = fit.offset;
            return visual;
        }
        cruiser ??= new HighwayCruiserVisual();
        cruiser.AddTo(parent);
        return null;
    }

    internal static void BindAlbedo(Transform model,string path)
    {
        var finish=Resources.Load<Material>(path+"_Body");
        var atlas=Resources.Load<Texture2D>(path+"_albedo");
        foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            var slots=renderer.sharedMaterials;
            for(int i=0;i<slots.Length;i++)
                if(!slots[i] || slots[i].mainTexture!=atlas)slots[i]=finish;
            renderer.sharedMaterials=slots;
        }
    }

    static void CenterAndGround(Transform graphic,Transform parent)
    {
        var b=LocalVisualBounds(graphic,parent);
        graphic.localPosition+=new Vector3(-b.center.x,-b.min.y,-b.center.z);
    }
    Material ImportedFinish(string asset,Color tint)
    {
        var preset=Resources.Load<Material>("Highway/TunnelVehiclePaint/Ivory");
        var m=preset ? new Material(preset) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        novemberMaterials.Add(m);
        var tex=Resources.Load<Texture2D>("Highway/Nov28/"+asset);
        m.name="Highway "+asset;
        m.SetTexture("_BaseMap",tex);
        m.SetColor("_BaseColor",tint);
        SetVehicleFinish(m);
        if(m.HasProperty("_OutlineWidth"))m.SetFloat("_OutlineWidth",.70f);
        return m;
    }
    // The traffic pool and scene cars share their paint. Clone once per original atlas/material,
    // including inactive cars, so their existing palette, texture transforms and lamp slots survive.
    readonly Dictionary<Material,Material> dayFinishes=new();
    readonly Dictionary<Renderer,Material[]> dayOriginals=new();

    static void SetVehicleFinish(Material mat)
    {
        if(mat.HasProperty("_FlatSpecularSize"))
        {
            mat.SetInt("_SpecularEnabled",1);mat.EnableKeyword("DR_SPECULAR_ON");
            mat.SetColor("_FlatSpecularColor",new Color(.64f,.70f,.74f,.20f));
            mat.SetFloat("_FlatSpecularSize",.105f);mat.SetFloat("_FlatSpecularEdgeSmoothness",.65f);
            mat.SetInt("_RimEnabled",1);mat.EnableKeyword("DR_RIM_ON");
            mat.SetColor("_FlatRimColor",new Color(.66f,.73f,.76f,.13f));
            mat.SetFloat("_FlatRimSize",.19f);mat.SetFloat("_FlatRimEdgeSmoothness",.55f);
        }
        else if(mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness",.38f);
            if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",.07f);
        }
    }

    void PrepareDayPaint()
    {
        foreach(var v in owner.Vehicles)
            if(v.body && v.kind!=HighwayVehicleKind.Tanker && v.body.name!="Speed race roadster shell")Apply(v.body);
        foreach(var car in owner.oppositeCars)if(car)Apply(car);

        void Apply(Transform body)
        {
            foreach(var r in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(dayOriginals.ContainsKey(r))continue;
                var slots=r.sharedMaterials;
                Material[] originals=null;
                for(int i=0;i<slots.Length;i++)
                {
                    var mat=slots[i];
                    if(!mat || !mat.HasProperty("_FlatSpecularSize") || !mat.HasProperty("_BaseMap") || !mat.GetTexture("_BaseMap"))continue;
                    if(!dayFinishes.TryGetValue(mat,out var finish))
                    {
                        if(dayFinishes.ContainsValue(mat))continue;
                        finish=new Material(mat){name=mat.name+" (highway daylight)"};
                        SetVehicleFinish(finish);dayFinishes.Add(mat,finish);
                    }
                    originals??=(Material[])slots.Clone();
                    slots[i]=finish;
                }
                if(originals!=null){dayOriginals.Add(r,originals);r.sharedMaterials=slots;}
            }
        }
    }

    void RestoreDayPaint()
    {
        foreach(var pair in dayOriginals)if(pair.Key)pair.Key.sharedMaterials=pair.Value;
        dayOriginals.Clear();
        foreach(var finish in dayFinishes.Values)if(finish)Destroy(finish);
        dayFinishes.Clear();
    }
    static void SetFinish(MeshRenderer r,Material m)
    {
        var ms=r.sharedMaterials;for(int i=0;i<ms.Length;i++)ms[i]=m;
        r.sharedMaterials=ms;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
    }
    void ReplaceSpeedRaceCar(HighwayVehicleEnemy vehicle)
    {
        if(vehicle.routeChoice!=HighwayVehicleRoute.Open||vehicle.kind!=HighwayVehicleKind.Sedan||
           vehicle.Boss||vehicle.accidentFront||vehicle.FormationApproachSpeed>=0||vehicle.speed<=0f||!vehicle.body)return;
        if(!roadsterPrefab)roadsterPrefab=Resources.Load<GameObject>("Highway/Nov28/roadster");
        if(!roadsterPrefab)return;
        const string name="Speed race roadster shell";
        var body=vehicle.transform.Find(name);
        if(!body)body=Visual(roadsterPrefab,vehicle.transform,name,RoadsterSize,-90f);
        int color=Mathf.Abs(vehicle.group*3+Mathf.RoundToInt(vehicle.laneIndex))%roadsterFinish.Length;
        PaintRoadster(body,color);
        CenterAndGround(body,vehicle.transform);
        vehicle.ConfigureSpeedRaceBody(body);
    }
    void PaintRoadster(Transform t,int palette)
    {
        var finish=roadsterFinish[palette];
        if(!finish)finish=roadsterFinish[palette]=ImportedFinish("paint"+palette,Color.white);
        foreach(var r in t.GetComponentsInChildren<MeshRenderer>(true)) SetFinish(r,finish);
    }
    void FitRoadster(Transform parent,int index)
    {
        var graphic=parent.Find("Visual");if(!graphic)return;
        if(!roadsterPrefab && graphic.Find("Low nose"))return;
        CenterAndGround(graphic,parent);
        Color[] colors={new(1f,.24f,.15f),new(.24f,.83f,.98f),new(1f,.73f,.12f),new(.60f,.34f,1f),new(.34f,1f,.59f)};
        if(roadsterPrefab)
        {
            PaintRoadster(graphic,index%colors.Length);
        }
        else
        {
            // A drivable placeholder only if the generated mesh cannot be imported.
            var mat=NovemberMaterial(colors[index%colors.Length]);
            Surface(graphic,"Low nose",new Vector3(0,.50f,1.03f),new Vector3(2.0f,.28f,1.8f),mat);
            foreach(var r in graphic.GetComponentsInChildren<MeshRenderer>(true))
                if(r.name.Contains("body",System.StringComparison.OrdinalIgnoreCase))SetFinish(r,mat);
        }
    }
    void AddBottleVisual(Transform parent)
    {
        if(!bottleShell)
        {
            bottleShell=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            novemberMaterials.Add(bottleShell);
            bottleShell.SetFloat("_Surface",1f);bottleShell.SetFloat("_Blend",0f);
            bottleShell.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            bottleShell.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            bottleShell.SetFloat("_ZWrite",0f);bottleShell.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            bottleShell.SetOverrideTag("RenderType","Transparent");bottleShell.renderQueue=3000;
            bottleShell.SetColor("_BaseColor",new Color(.87f,.95f,.99f,.48f));bottleShell.SetFloat("_Smoothness",.72f);
            bottleCap=NovemberMaterial(new Color(.88f,.94f,.96f));
        }
        if(!petMesh)BuildBottleMeshes();
        MeshPart(parent,"Clear PET body",petMesh,bottleShell);
        MeshPart(parent,"PET white reflection",petHighlight,bottleCap);
        var cap=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name="White screw cap";cap.transform.SetParent(parent,false);
        cap.transform.localPosition=Vector3.up*.395f;cap.transform.localScale=new Vector3(.122f,.0415f,.122f);
        cap.GetComponent<Collider>().enabled=false;cap.GetComponent<Renderer>().sharedMaterial=bottleCap;
    }
    Material bottleShell,bottleCap;
    Mesh petMesh,petHighlight,barrierMesh;
    Transform MeshPart(Transform parent,string name,Mesh mesh,Material finish)
    {
        var node=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        node.transform.SetParent(parent,false);node.GetComponent<MeshFilter>().sharedMesh=mesh;
        node.GetComponent<MeshRenderer>().sharedMaterial=finish;return node.transform;
    }
    Mesh FinishMesh(string name,List<Vector3> vertices,List<int> triangles)
    {
        var mesh=new Mesh{name=name};
        mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        tunnelMeshes.Add(mesh);return mesh;
    }
    void BuildBottleMeshes()
    {
        const int sides=24;
        Vector2[] profile={new(0,-.245f),new(.105f,-.245f),new(.128f,-.218f),
            new(.128f,-.185f),new(.134f,-.174f),new(.128f,-.16f),new(.128f,-.10f),
            new(.134f,-.089f),new(.128f,-.075f),new(.128f,-.015f),new(.134f,-.004f),
            new(.128f,.01f),new(.128f,.213f),new(.117f,.252f),new(.065f,.308f),new(.055f,.33f),new(.055f,.37f)};
        var v=new List<Vector3>();var tris=new List<int>();
        Vector3 Point(float angle,float y,float r)=>new(r*Mathf.Cos(angle),y,r*Mathf.Sin(angle));
        for(int row=0;row<profile.Length;row++)
        for(int j=0;j<sides;j++)
        {
            var ring=profile[row];v.Add(Point(2*Mathf.PI*j/sides,ring.y,ring.x));
            if(row==0)continue;
            int a=(row-1)*sides+j,b=(row-1)*sides+(j+1)%sides;
            tris.AddRange(new[]{a,a+sides,b,b,a+sides,b+sides});
        }
        petMesh=FinishMesh("PET lathe",v,tris);
        v.Clear();tris.Clear();
        for(int face=0;face<2;face++)
        for(int i=0;i<=12;i++)
        {
            float t=i/12f,angle=.52f+face*Mathf.PI+.38f*t*t;
            float y=Mathf.Lerp(-.12f,.205f,t),radius=.1295f;
            for(int n=1;n<profile.Length;n++)
            {
                if(y>profile[n].y)continue;
                radius=Mathf.Lerp(profile[n-1].x,profile[n].x,Mathf.InverseLerp(profile[n-1].y,profile[n].y,y))+.0015f;
                break;
            }
            float width=.02f+.065f*Mathf.Sin(t*Mathf.PI);
            int k=v.Count;v.Add(Point(angle-width,y,radius));v.Add(Point(angle+width,y,radius));
            if(i>0)tris.AddRange(new[]{k-2,k,k-1,k-1,k,k+1});
        }
        petHighlight=FinishMesh("Curved PET reflection",v,tris);
    }

    Transform JerseyBarrier(Transform parent,string name,Vector3 size,Material finish)
    {
        if(!barrierMesh)
        {
            Vector2[] profile={new(-.5f,0),new(.5f,0),new(.5f,.13f),new(.22f,.55f),
                new(.22f,1),new(-.22f,1),new(-.22f,.55f),new(-.5f,.13f)};
            var v=new List<Vector3>();var tris=new List<int>();
            for(int i=0;i<profile.Length;i++)
            {
                var a=profile[i];var b=profile[(i+1)%profile.Length];int k=v.Count;
                v.Add(new(a.x,a.y,-.5f));v.Add(new(b.x,b.y,-.5f));v.Add(new(b.x,b.y,.5f));v.Add(new(a.x,a.y,.5f));
                tris.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            for(int side=-1;side<=1;side+=2)
            {
                int k=v.Count;v.Add(new(0,.28f,side*.5f));
                foreach(var p in profile)v.Add(new(p.x,p.y,side*.5f));
                for(int i=0;i<profile.Length;i++)
                {
                    int a=k+1+i,b=k+1+(i+1)%profile.Length;
                    tris.AddRange(side>0?new[]{k,a,b}:new[]{k,b,a});
                }
            }
            barrierMesh=FinishMesh("Sloped Jersey barrier",v,tris);
        }
        var block=MeshPart(parent,name,barrierMesh,finish);block.localScale=size;
        for(int side=-1;side<=1;side+=2)
            Surface(block,"Side reflector strip",new Vector3(side*.222f,.76f,0),new Vector3(.012f,.13f,.42f),warning);
        return block;
    }
    void CreateEscapeTimer()
    {
        if(escapeTime)Destroy(escapeTime.transform.parent.gameObject);
        var canvas=owner.ui?owner.ui.GetComponentInParent<Canvas>():FindFirstObjectByType<Canvas>();
        if(!canvas)return;
        var panel=new GameObject("Tunnel fire timer",typeof(RectTransform),typeof(Image));panel.transform.SetParent(canvas.transform,false);
        var rect=panel.GetComponent<RectTransform>();
        rect.anchorMin=new Vector2(.26f,.715f);rect.anchorMax=new Vector2(.74f,.765f);rect.offsetMin=rect.offsetMax=Vector2.zero;
        var image=panel.GetComponent<Image>();image.sprite=HarborSettingsStyle.Rounded;image.type=Image.Type.Sliced;
        image.color=new Color(.10f,.055f,.035f,.94f);image.raycastTarget=false;
        var go=new GameObject("Escape remaining",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(panel.transform,false);
        escapeTime=go.GetComponent<TextMeshProUGUI>();escapeTime.rectTransform.anchorMin=Vector2.zero;escapeTime.rectTransform.anchorMax=Vector2.one;
        escapeTime.rectTransform.offsetMin=escapeTime.rectTransform.offsetMax=Vector2.zero;escapeTime.raycastTarget=false;
        escapeTime.font=owner.ui&&owner.ui.font?owner.ui.font:Resources.Load<TMP_FontAsset>("UI/GmarketHarbor SDF");
        escapeTime.enableAutoSizing=true;escapeTime.fontSizeMin=14;escapeTime.fontSizeMax=36;
        escapeTime.fontStyle=FontStyles.Bold;escapeTime.alignment=TextAlignmentOptions.Center;
        panel.SetActive(false);
    }
    void PrepareRain()
    {
        rainSheet=new GameObject("Highway localized rain").transform;rainSheet.SetParent(root,false);
        rain=rainSheet.gameObject.AddComponent<ParticleSystem>();
        var main=rain.main;main.loop=true;main.playOnAwake=false;main.maxParticles=300;
        main.simulationSpace=ParticleSystemSimulationSpace.Local;main.startLifetime=.51f;
        main.startSpeed=22f;main.startSize=.10f;main.startColor=new Color(.76f,.87f,.94f,.6f);
        var emission=rain.emission;emission.rateOverTime=450;
        var shape=rain.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(19,40,1);
        var renderer=rain.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Stretch;
        var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if(shader){var m=new Material(shader);novemberMaterials.Add(m);m.SetColor("_BaseColor",new Color(.62f,.75f,.83f,.65f));renderer.sharedMaterial=m;}
        renderer.lengthScale=2.2f;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        rainSheet.gameObject.SetActive(false);
    }
    public bool RequestRainLog(float d)
    {
        if(!RainActive||rainLogUsed)return false;
        if(rainLogWarnedAt<0f)
        {
            owner.ui?.HoldHazard("폭우 속 통나무 트럭 접근! 낙하에 대비하세요.");
            rainLogWarnedAt=rainElapsed;
        }
        // Allow 1.15 real seconds at x2 before the truck even begins its release.
        if(rainElapsed-rainLogWarnedAt<2.3f)return false;
        rainLogUsed=true;return true;
    }
    void ControlFog(float amount,bool trapped,float boreDepth=0,bool drivingBore=false)
    {
        if(!ownsFog)
        {
            oldFog=RenderSettings.fog;oldFogColor=RenderSettings.fogColor;oldFogMode=RenderSettings.fogMode;
            oldFogDensity=RenderSettings.fogDensity;oldFogStart=RenderSettings.fogStartDistance;oldFogEnd=RenderSettings.fogEndDistance;
            tunnelCamera=Camera.main;
            if(tunnelCamera){oldClear=tunnelCamera.clearFlags;oldCameraColor=tunnelCamera.backgroundColor;}
            ownsFog=true;
        }
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogColor=trapped?new Color(.115f,.092f,.072f):new Color(.68f,.73f,.76f);
        float truckReadability=trapped?0f:owner.RainLogVisibility;
        RenderSettings.fogStartDistance=trapped?Mathf.Lerp(13f,8f,boreDepth):Mathf.Lerp(33f,Mathf.Lerp(30f,36f,truckReadability),amount);
        RenderSettings.fogEndDistance=trapped?Mathf.Lerp(43f,32f,boreDepth):Mathf.Lerp(160f,Mathf.Lerp(118f,155f,truckReadability),amount);
        if(drivingBore)
        {
            RenderSettings.fogColor=Color.Lerp(oldFogColor,new Color(.22f,.255f,.27f),amount);
            RenderSettings.fogStartDistance=Mathf.Lerp(oldFogStart,36f,amount);
            RenderSettings.fogEndDistance=Mathf.Lerp(oldFogEnd,78f,amount);
        }
        if(tunnelCamera){tunnelCamera.clearFlags=CameraClearFlags.SolidColor;tunnelCamera.backgroundColor=RenderSettings.fogColor;}
    }
    void RestoreNovemberWeather()
    {
        if(!ownsFog)return;ownsFog=false;
        RenderSettings.fog=oldFog;RenderSettings.fogMode=oldFogMode;RenderSettings.fogColor=oldFogColor;
        RenderSettings.fogDensity=oldFogDensity;RenderSettings.fogStartDistance=oldFogStart;RenderSettings.fogEndDistance=oldFogEnd;
        if(tunnelCamera){tunnelCamera.clearFlags=oldClear;tunnelCamera.backgroundColor=oldCameraColor;}
    }
    void MuteDistantRewardLabels(bool muted)
    {
        if(muted==tunnelMutesActive)return;
        tunnelMutesActive=muted;
        foreach(var item in tunnelMuteRenderers)if(item.renderer)item.renderer.forceRenderingOff=muted||item.hidden;
        foreach(var item in tunnelMuteCanvases)if(item.canvas)item.canvas.enabled=!muted&&item.enabled;
    }
    public static float LeftClosureEdge => -.5f*HighwayChapter2Data.Value("laneWidth");
    void PrepareLeftClosure(Material m)
    {
        float edge=LeftClosureEdge;
        BuildRoadStrip("Continuous left lane closure",LeftClosureFrom,LeftClosureTo,3f*edge,edge,.025f,m,root);
        float length=(LeftClosureTo-LeftClosureFrom)/5;
        for(int i=0;i<5;i++)
        {
            var block=JerseyBarrier(root,"53% closed lane concrete",new Vector3(.62f,.92f,length),m);
            Pose(block,LeftClosureFrom+(i+.5f)*length,edge-.31f,.025f,false);
        }
    }
    void PrepareGuidePaint()
    {
        var rose=NovemberMaterial(new Color(1f,.29f,.63f));var lime=NovemberMaterial(new Color(.40f,.89f,.36f));
        foreach(var item in guideState)
            if(item.renderer&&item.enabled){item.renderer.enabled=false;hiddenOriginalPaint.Add(item.renderer);}
        // The blue strips are road meshes, not ForkGuide objects. Keep toll signs intact.
        var toll=owner.transform.Find("HighwayChapter2_20260927/Toll exit without barriers");
        if(toll)foreach(Transform child in toll)
            if(child.name.StartsWith("Hi-pass blue ribbon",System.StringComparison.Ordinal)||
                child.name=="Combined Hi-pass road blue")
                HideScenery(child);
        // Older toll layouts have separate paint renderers outside the combined toll assembly.
        foreach(var strip in owner.GetComponentsInChildren<MeshRenderer>(false))
        {
            var paint=strip.sharedMaterial;
            if(!strip.enabled||!paint||(paint.name!="HipassBlue"&&paint.name!="Hi-pass road blue"))continue;
            var bounds=strip.bounds;
            float d=owner.Route.NearestDistance(bounds.center);
            if(bounds.size.y<1.5f&&Mathf.Abs(bounds.center.y-owner.Route.Point(d).y)<1f)
            {strip.enabled=false;hiddenOriginalPaint.Add(strip);}
        }
        foreach(var fork in owner.Route.forks)
        {
            for(int lane=1;lane<=2;lane++)
            for(int i=0;i<7;i++)
            {
                var arrow=Arrows(root,lane==1?"Middle lane pink guidance":"Right lane green guidance",lane==1?rose:lime,true);
                float d=fork.start-42f+i*5.5f,x=HighwayChapter2Data.Lane(lane);
                PoseRoadMark(owner.Route,arrow,d,x,false);
            }
        }
    }
    void HideScenery(Transform piece)
    {
        if(!piece.gameObject.activeSelf)return;
        hiddenScenery.Add(piece.gameObject);
        piece.gameObject.SetActive(false);
    }
    // The road-facing rails were also baked into two decorative materials.
    // Keep the rest of those shared batches, including the structural sound-wall pieces,
    // and replace only triangles in the affected right-hand corridor with the straight rail.
    void ClipBottleSceneryRails(Transform map)
    {
        owner.Route.Sample(1370f,false,out var mid,out var fwd);
        var right=Vector3.Cross(Vector3.up,fwd);
        owner.Route.Sample(2300f,false,out var entry,out var entryForward);
        var entryRight=Vector3.Cross(Vector3.up,entryForward);
        // Both edges of the opposing straight are parallel from 840 to 1060.
        owner.Route.Sample(840f,false,out var start,out var axis);
        var end=owner.Route.Point(1060f);
        var outward=-Vector3.Cross(Vector3.up,axis);
        Vector3 CorridorPoint(Vector3 point)
        {
            var offset=point-start;
            float along=Vector3.Dot(offset,axis);
            return new Vector3(Vector3.Dot(offset,outward),point.y-Mathf.Lerp(start.y,end.y,along/220f),along);
        }
        var corridor=new Bounds(new Vector3(16.5f,2.55f,110f),new Vector3(15.7f,4.95f,220f));
        var oppositeRegion=new Bounds((start+end)*.5f+outward*16.5f+Vector3.up*2.5f,new Vector3(18f,9f,222f));
        foreach(var filter in map.GetComponentsInChildren<MeshFilter>(false))
        {
            if(!filter.transform.parent||!filter.transform.parent.name.StartsWith("Toon highway finishes",System.StringComparison.Ordinal)||
               (filter.name!="Toon batch Toon satin aluminium"&&filter.name!="Toon batch Toon petrol enamel"&&filter.name!="Toon batch Toon warm limestone"))continue;
            var source=filter.sharedMesh;var renderer=filter.GetComponent<MeshRenderer>();
            if(!source||!source.isReadable||!renderer||!renderer.enabled)continue;
            var bounds=renderer.bounds;var relative=bounds.center-mid;
            float d=1370f+Vector3.Dot(relative,fwd), across=Vector3.Dot(relative,right);
            float longitudinalExtent=Vector3.Dot(bounds.extents,new Vector3(Mathf.Abs(fwd.x),0,Mathf.Abs(fwd.z)));
            float lateralExtent=Vector3.Dot(bounds.extents,new Vector3(Mathf.Abs(right.x),0,Mathf.Abs(right.z)));
            bool bottle=d+longitudinalExtent>=BalconyRailFrom&&d-longitudinalExtent<=BalconyRailTo&&
                across+lateralExtent>=BalconyRailInner&&across-lateralExtent<=BalconyRailOuter;
            bool opposite=bounds.Intersects(oppositeRegion);
            if(!bottle&&!opposite&&!bounds.Intersects(new Bounds(entry+entryForward*18f,new Vector3(70f,20f,70f))))continue;
            var vertices=source.vertices;
            var world=filter.transform.localToWorldMatrix;
            Mesh clipped=null;
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                if(source.GetTopology(sub)!=MeshTopology.Triangles)continue;
                var indices=source.GetTriangles(sub);
                var keep=new List<int>(indices.Length);
                for(int i=0;i<indices.Length;i+=3)
                {
                    Vector3 a=world.MultiplyPoint3x4(vertices[indices[i]]), b=world.MultiplyPoint3x4(vertices[indices[i+1]]),
                        c=world.MultiplyPoint3x4(vertices[indices[i+2]]);
                    Vector3 local=(a+b+c)/3-mid;
                    float station=1370f+Vector3.Dot(local,fwd), lane=Vector3.Dot(local,right);
                    float heightSpan=Mathf.Max(a.y,Mathf.Max(b.y,c.y))-Mathf.Min(a.y,Mathf.Min(b.y,c.y));
                    bool limestone=filter.name=="Toon batch Toon warm limestone";
                    bool oldRail=In(station,BalconyRailFrom,BalconyRailTo)&&In(lane,BalconyRailInner,limestone?7.2f:BalconyRailOuter)&&
                        local.y>=.16f&&local.y<=4.35f&&heightSpan<=(limestone?.48f:1.15f);
                    if(limestone)
                        oldRail&=(a-b).sqrMagnitude<1f&&(a-c).sqrMagnitude<1f&&(b-c).sqrMagnitude<1f;
                    // The last two sound-wall panels also have trim in these shared batches.
                    var arrival=(a+b+c)/3-entry;
                    float along=Vector3.Dot(arrival,entryForward),side=Vector3.Dot(arrival,entryRight);
                    bool entryTrim=along>=-9f&&along<=40f&&side>=1f&&side<=14f&&arrival.y>=0&&arrival.y<=5f;
                    if(opposite)
                    {
                        var triangle=new Bounds(CorridorPoint(a),Vector3.zero);
                        triangle.Encapsulate(CorridorPoint(b));triangle.Encapsulate(CorridorPoint(c));
                        if(corridor.Intersects(triangle))continue;
                    }
                    if(oldRail||entryTrim)continue;
                    keep.Add(indices[i]);keep.Add(indices[i+1]);keep.Add(indices[i+2]);
                }
                if(keep.Count==indices.Length)continue;
                if(!clipped){clipped=Instantiate(source);clipped.name=source.name+" (bottle rail repair)";}
                clipped.SetTriangles(keep,sub,false);
            }
            if(!clipped)continue;
            filter.sharedMesh=clipped;bottleSceneryClips.Add((filter,source,clipped));
            var collider=filter.GetComponent<MeshCollider>();
            if(collider&&collider.sharedMesh==source)collider.sharedMesh=clipped;
        }
    }
    void PrepareBottleGuardrail()
    {
        var map=GameObject.Find("Noryangjin_MapTool");if(!map)return;
        owner.Route.Sample(2300f,false,out var entry,out var entryForward);
        var entryRight=Vector3.Cross(Vector3.up,entryForward);
        foreach(var piece in map.GetComponentsInChildren<Transform>(true))
        {
            bool wall=piece.name.StartsWith("Sound wall 1_",System.StringComparison.Ordinal);
            bool rail=piece.parent&&piece.parent.name.StartsWith("Curved_Guardrail",System.StringComparison.Ordinal)&&piece.localPosition.x>0;
            if(!wall&&!rail)continue;
            var rel=piece.position-entry;
            if(In(Vector3.Dot(rel,entryForward),-6f,44f)&&In(Vector3.Dot(rel,entryRight),1f,14f))
                HideScenery(piece);
        }
        // Only the right shoulder of this existing straight block; preserve both adjacent bends.
        owner.Route.Sample(1370f,false,out var mid,out var forward);
        foreach(var r in map.GetComponentsInChildren<MeshRenderer>(true))
        {
            if(!r.enabled||r.transform==root||r.transform.IsChildOf(root))continue;
            bool curved=false;
            for(var parent=r.transform;parent&&parent!=map.transform;parent=parent.parent)
                if(parent.name.Contains("Curved_Guardrail",System.StringComparison.OrdinalIgnoreCase))
                {curved=true;break;}
            if(!curved&&!r.name.Contains("rail",System.StringComparison.OrdinalIgnoreCase))continue;
            Vector3 p=r.bounds.center;
            Vector3 rel=p-mid;float station=1370f+Vector3.Dot(rel,forward);
            float right=Vector3.Dot(rel,Vector3.Cross(Vector3.up,forward));
            if(Mathf.Abs(rel.y)>2.4f)continue;
            if(!In(station,BalconyRailFrom,BalconyRailTo)||!In(right,BalconyRailInner,BalconyRailOuter))continue;
            HideScenery(r.transform);
        }
        ClipBottleSceneryRails(map.transform);
        var finish=NovemberMaterial(new Color(.55f,.60f,.62f));
        for(float d=BalconyRailFrom+3f;d<BalconyRailTo;d+=6f)
        {
            for(int side=0;side<2;side++)
            {
                var beam=Cube(root,"Straight bottle guardrail beam",new Vector3(.19f,.12f,6.02f),finish);
                Pose(beam,d,7.2f,.60f+side*.22f,false);
            }
            var post=Cube(root,"Straight bottle guardrail post",new Vector3(.2f,.81f,.21f),finish);
            Pose(post,d,7.2f,.475f,false);
        }
    }
    void ImproveWorkCutFaces(Material[] texture,Material ledge)
    {
        if(!pit)return;
        for(int s=-1;s<=1;s+=2)
        for(int i=0;i<12;i++)
        {
            float z=-9.7f+i*1.73f;
            var edge=Surface(pit,"Jagged exposed pavement cut",new Vector3(s*1.72f,-.20f,z),new Vector3(.29f,.57f,1.40f),texture[i%texture.Length]);
            edge.localRotation=Quaternion.Euler(i%2==0?12:-12,11*s,i%2==0?16:-16);
            Surface(pit,"Cut asphalt edge lip",new Vector3(s*1.83f,.085f,z),new Vector3(.24f,.13f,1.71f),ledge);
        }
        for(int i=0;i<5;i++)
        {
            var position=new Vector3(i%2==0?-2.15f:2.15f,.15f,-8f+i*4f);
            Vector3 world=pit.TransformPoint(position);
            bool occupied=false;
            if(owner.workRoot)foreach(Transform taper in owner.workRoot)
                if(taper.name.StartsWith("Taper cone",System.StringComparison.Ordinal) &&
                   Vector3.ProjectOnPlane(taper.position-world,Vector3.up).sqrMagnitude<=.60f*.60f){occupied=true;break;}
            if(occupied)continue;
            var cone=new GameObject("Cone above excavation rim").transform;cone.SetParent(pit,false);
            cone.localPosition=position;
            Surface(cone,"Cone black foot",new Vector3(0,.035f,0),new Vector3(.46f,.07f,.46f),dark);
            AddConeBody(cone,Vector3.up*.07f,Vector3.one,warning,bodyWhite);
            GroundWorkCone(cone);
        }
    }
    void ImproveFatalPothole(Material[] texture,Material ledge)
    {
        if(!owner.hole)return;
        owner.hole.UseHighwayRim();
        var hole=owner.hole.transform;
        foreach(Transform cone in hole)
        {
            if(!cone.name.StartsWith("Pothole cone ",System.StringComparison.Ordinal))continue;
            var local=cone.localPosition;
            var bounds=LocalVisualBounds(cone,hole);
            local.y+=.145f-bounds.min.y;cone.localPosition=local;
        }
        var rim=new GameObject("Pothole broken asphalt rim").transform;rim.SetParent(root,false);
        rim.SetPositionAndRotation(hole.position+Vector3.up*.145f,hole.rotation);
        for(int i=0;i<12;i++)
        {
            float angle=i*30f;
            var edge=Surface(rim,"Broken asphalt slab",Quaternion.Euler(0,angle,0)*new Vector3(0,-.045f,RoadPotholeHazard.RimRadius),
                new Vector3(.58f,.19f,.42f),i%3==0?ledge:texture[i%texture.Length]);
            edge.localRotation=Quaternion.Euler(i%2==0?11:-8,angle+10,-8);
        }
    }
    float ConstrainNovember(PlayerScript player,float from,float to,float lane)
    {
        bool touches(float a,float b)=>HighwayExcavatorEncounter.TouchesSpan(from,to,a,b);
        const float footprintMargin=.3f;
        if(lane-footprintMargin <= LeftClosureEdge)
        {
            if(touches(PortalPitFrom,PortalPitTo) || touches(TunnelFrom,TunnelCollapse))
            {player.DieFromFatalHazard(true,PlayerDamageCause.Hole);return from;}
            if(touches(LeftClosureFrom,LeftClosureTo))
            {player.DieFromFatalHazard(false,PlayerDamageCause.Roadblock);return from;}
        }
        if(rubble&&rubble.Alive&&from<TunnelCollapse&&to>=TunnelStop)return Mathf.Max(from,TunnelStop);
        return to;
    }
    void TickNovember(float d,float dt)
    {
        if(!rubble)return;
        TickLook5Collapse(d);
        UpdateTunnelCutaway(d);
        if(!collapseStarted&&d>=294f&&d<=TunnelStop)
        {
            foreach(var car in tunnelTrafficPool)if(car && car.gameObject.activeSelf)car.ClearRubbleOverlap();
            collapseStarted=true;rubble.gameObject.SetActive(true);rubble.ArmFixed(RubbleHealth);
            owner.feedback?.Shatter(rubble.transform.position);
        }
        if(collapseStarted&&rubble.Alive&&d>=TunnelStop-.12f)
        {
            timerArmed=true;escapeElapsed=Mathf.Min(RubbleSeconds,escapeElapsed+dt);
            // Fire starts behind the player and advances without following their side-to-side motion.
            SetTunnelFire(TunnelFireStation(escapeElapsed));
            if(escapeTime)
            {
                escapeTime.transform.parent.gameObject.SetActive(true);
                escapeTime.color=escapeElapsed>11f?new Color(1,.42f,.25f):new Color(1,.85f,.58f);
                escapeTime.SetText("탈출 {0:0.0}초  ·  연사 권장",Mathf.Max(0,RubbleSeconds-escapeElapsed));
            }
            if(escapeElapsed>=RubbleSeconds) owner.Player.DieFromFatalHazard(false,PlayerDamageCause.Other);
        }
        else
        {
            if(tunnelFire)tunnelFire.gameObject.SetActive(false);
            if(escapeTime)escapeTime.transform.parent.gameObject.SetActive(false);
        }
        SpawnTunnelTraffic(d);
        if(owner.RoadChoice==1)SpawnRoadsters(d);
        if(!rainStarted && d>=RainAt){rainStarted=true;rainElapsed=0;}
        if(RainActive)rainElapsed=Mathf.Min(RainSeconds,rainElapsed+dt);
        if(rainSheet)
        {
            if(RainActive)
            {
                rainSheet.position=owner.Player.transform.position+owner.Player.transform.forward*12+Vector3.up*10;
                rainSheet.rotation=Quaternion.LookRotation(new Vector3(.12f,-1f,.12f))*Quaternion.Euler(0,0,0);
                if(!rainSheet.gameObject.activeSelf){rainSheet.gameObject.SetActive(true);rain.Play();}
            }
            else if(rainSheet.gameObject.activeSelf){rain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);rainSheet.gameObject.SetActive(false);}
        }
        bool trapped=collapseStarted&&rubble.Alive&&d>=TunnelStop-6f&&d<TunnelTo-1f;
        // Keep the original arched meshes behind the debris. Camera depth fog hides the exit,
        // rather than a flat opaque object cutting through the roof and walls.
        bool collapseDepth=d>=Look5FallAt&&d<TunnelTo-1f&&(!collapseStarted||rubble.Alive);
        float depth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Look5FallAt,TunnelStop,d));
        float localDim=collapseDepth?Mathf.Lerp(.18f,1f,depth):0f;
        MuteDistantRewardLabels(collapseDepth);
        float fireGlow=trapped?Mathf.Clamp01(.22f+.40f*escapeElapsed/RubbleSeconds+.10f*Mathf.Sin(escapeElapsed*8f)):0;
        var warmRoof=Color.Lerp(new Color(.25f,.21f,.17f),new Color(.42f,.29f,.19f),fireGlow);
        var warmWall=Color.Lerp(new Color(.43f,.39f,.33f),new Color(.53f,.37f,.23f),fireGlow);
        if(tunnelRoofFinish)tunnelRoofFinish.color=Color.Lerp(TunnelConcrete,warmRoof,localDim);
        if(tunnelPanels)tunnelPanels.color=Color.Lerp(TunnelPanelColor,warmWall,localDim);
        if(tunnelLight)tunnelLight.color=Color.Lerp(TunnelWhite,new Color(.48f,.36f,.24f),localDim);
        if(collapseDepth||RainActive)
        {
            float blend=Mathf.Min(Mathf.Clamp01(rainElapsed/.65f),Mathf.Clamp01((RainSeconds-rainElapsed)/.9f));
            ControlFog(blend,collapseDepth,depth);
        }
        else
        {
            float bore=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(TunnelVisualFrom+3f,TunnelVisualFrom+15f,d))
              *(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(TunnelTo-11f,TunnelTo+1f,d)));
            if(bore>.001f)ControlFog(bore,false,0f,true);
            else RestoreNovemberWeather();
        }
    }

    void PrepareTunnelFire()
    {
        tunnelFire=new GameObject("Flames following the tunnel collapse").transform;
        tunnelFire.SetParent(root,false);
        var red=NovemberMaterial(new Color(.97f,.293f,.036f));
        var amber=NovemberMaterial(new Color(1f,.47f,.045f));
        var yellow=NovemberMaterial(new Color(1f,.78f,.18f));
        // Rounded tapered fire volumes avoid a flat wall of crossed cards.
        // Each lobe reuses this low-poly mesh and does not cast shadows.
        var verts=new List<Vector3>();var tris=new List<int>();
        const int sides=9, rings=7;
        for(int i=0;i<rings;i++)
        {
            float h=i/(float)(rings-1);
            float width=Mathf.Lerp(.51f,.028f,Mathf.Pow(h,1.36f));
            float bend=Mathf.Sin(h*4f)*h*.22f;
            for(int j=0;j<sides;j++)
            {
                float a=j*2f*Mathf.PI/sides;
                float edge=width*(1f+.08f*Mathf.Sin(a*3+h*7));
                verts.Add(new Vector3(Mathf.Cos(a)*edge+bend,h,Mathf.Sin(a)*edge*.75f+.14f*h*h));
            }
        }
        for(int i=0;i<rings-1;i++)
        for(int j=0;j<sides;j++)
        {
            int a=i*sides+j,b=i*sides+(j+1)%sides,c=a+sides,d=b+sides;
            tris.AddRange(new[]{a,c,b,b,c,d});
        }
        var mesh=new Mesh{name="Rounded low-poly rolling flame"};
        mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        tunnelMeshes.Add(mesh);
        for(int i=0;i<11;i++)
        {
            var tongue=new GameObject("Rolling flame column").transform;tongue.SetParent(tunnelFire,false);
            void Layer(string name,Material finish,Vector3 position,Vector3 scale)
            {
                var node=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(tongue,false);node.transform.localPosition=position;node.transform.localScale=scale;
                node.GetComponent<MeshFilter>().sharedMesh=mesh;
                var mr=node.GetComponent<MeshRenderer>();mr.sharedMaterial=finish;
                mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
            }
            Layer("Red flame mantle",red,Vector3.zero,Vector3.one);
            Layer("Amber flame lobe",amber,new Vector3(.015f,0,-.285f),new Vector3(.77f,.79f,.75f));
            if((i&1)==0)Layer("Yellow flame core",yellow,new Vector3(-.05f,0,-.53f),new Vector3(.46f,.49f,.54f));
        }
        tunnelFire.gameObject.SetActive(false);
    }
    void SetTunnelFire(float at)
    {
        if(!tunnelFire)return;
        Pose(tunnelFire,at,0,.145f,false);tunnelFire.gameObject.SetActive(true);
        for(int i=0;i<tunnelFire.childCount;i++)
        {
            var t=tunnelFire.GetChild(i);
            float wave=Mathf.Sin(escapeElapsed*(5f+i*.27f)+i*1.7f)*.5f+.5f;
            t.localScale=new Vector3(1.18f,Mathf.Lerp(1.85f,2.83f,wave),Mathf.Lerp(.74f,1.30f,wave));
            t.localPosition=new Vector3((i-5)*1.04f,0,-.18f-(i%3)*.28f);
            t.localRotation=Quaternion.Euler(0,(i%3-1)*15f,Mathf.Sin(escapeElapsed*5f+i)*8f);
        }
    }

    void PrepareTunnelTraffic()
    {
        if(!sedan||!sedan.body)return;
        GameObject FindVisual(string prefix)
        {
            foreach(var northbound in owner.oppositeCars)
            {
                if(!northbound)continue;
                foreach(Transform child in northbound)
                    if(child.name.StartsWith(prefix,System.StringComparison.OrdinalIgnoreCase))return child.gameObject;
            }
            return null;
        }
        var compact=FindVisual("V01_compact_car");
        var suv=FindVisual("V03_black_suv");
        var size=RegularSedanSize();
        var finishes=new Material[6];
        string[] names={"SlateBlue","Mint","Graphite","WineRed","Champagne","Ivory"};
        for(int i=0;i<finishes.Length;i++)
            finishes[i]=Resources.Load<Material>("Highway/TunnelVehiclePaint/"+names[i]);
        for(int i=0;i<tunnelTrafficPool.Length;i++)
        {
            int pick=i%6;
            GameObject source=(pick==1||pick==5)?compact:pick==2?suv:sedan.body.gameObject;
            if(!source)source=sedan.body.gameObject;
            var mover=CreateMover(source,"Tunnel dense traffic",size,HighwayRevisionMover.Motion.TunnelTraffic);
            tunnelTrafficPool[i]=mover;
            if(!mover)continue;
            var graphic=mover.transform.Find("Visual");
            if(!graphic)continue;
            graphic.name=source==compact?"Compact mint":source==suv?"SUV charcoal":
                pick==0?"Sedan slate blue":pick==3?"Sedan wine":pick==4?"Sedan sand":"Sedan ivory";
            // Each shared paint preset keeps the original baked vehicle texture.
            // Only swap matching body slots; leave other surfaces and the original
            // renderer state untouched. Reuse the same preset across pooled cars.
            var finish=source==compact?finishes[1]:source==suv?finishes[2]:
                pick==1||pick==2||pick==5?finishes[5]:finishes[pick];
            if(!finish)continue;
            var texture=finish.GetTexture("_BaseMap");
            if(!texture)continue;
            foreach(var renderer in graphic.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats=renderer.sharedMaterials;bool changed=false;
                for(int m=0;m<mats.Length;m++)
                {
                    var mat=mats[m];
                    if(!mat||!mat.HasProperty("_BaseMap")||mat.GetTexture("_BaseMap")!=texture)continue;
                    mats[m]=finish;changed=true;
                }
                if(changed)renderer.sharedMaterials=mats;
            }
        }
    }

    void SpawnTunnelTraffic(float d)
    {
        if(!sedan)return;
        for(int row=0;row<5;row++)
        {
            float trigger=235f+row*8.8f;
            if(d<trigger||d>trigger+6f||!played.Add(410+row))continue;
            for(int lane=1;lane<=2;lane++)
            {
                var m=tunnelTrafficPool[row*2+lane-1];if(!m||m.gameObject.activeSelf)continue;
                m.gameObject.SetActive(true);
                // Alternate the merging source and keep even the nearest cars in successive rows a hull apart.
                int mergeLane=1+row%2;
                float station=274f+row*11.8f+(lane==2?6f:0f);
                m.Begin(owner,HighwayRevisionMover.Motion.TunnelTraffic,station,HighwayChapter2Data.Lane(lane),5.5f,0f,
                    row*4+(lane==mergeLane?1:2));
            }
        }
    }
    void SpawnRoadsters(float d)
    {
        for(int row=0;row<4;row++)
        {
            float trigger=RoadsterTriggers[row];
            if(d<trigger||d>trigger+10f||!played.Add(430+row))continue;
            int free=row%3;
            for(int lane=0;lane<3;lane++)
            {
                if(lane==free)continue;
                var m=NewMover(null,"Open road supercar",RoadsterSize);if(!m)continue;
                FitRoadster(m.transform,row*2+lane);
                m.Begin(owner,HighwayRevisionMover.Motion.Roadster,d+110f+lane*19f,
                    HighwayChapter2Data.Lane(lane),25f+lane*2.2f,0f,row+lane);
            }
        }
    }
}







