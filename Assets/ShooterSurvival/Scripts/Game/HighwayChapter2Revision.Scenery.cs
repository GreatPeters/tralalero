using System.Collections.Generic;
using UnityEngine;

public sealed partial class HighwayChapter2Revision
{
    enum GroundPattern { Meadow, Gravel, Strata, Asphalt }
    readonly List<Texture2D> groundTextures = new();
    readonly List<GameObject> signFrames = new();
    Renderer meadowRenderer;
    Material originalMeadow, meadowFinish;

    // Wrap lattice coordinates before hashing so the last texels interpolate into the first.
    static float GroundNoise(int x, int y, int cells, int size)
    {
        float u = x * cells / (float)size, v = y * cells / (float)size;
        int ix = (int)u, iy = (int)v;
        float Hash(int a, int b)
        {
            uint h = unchecked((uint)(a % cells) * 2246822519u + (uint)(b % cells) * 3266489917u + 97u);
            h = unchecked((h ^ (h >> 15)) * 668265263u);
            return ((h ^ (h >> 13)) & 65535u) / 65535f;
        }
        float sx = Mathf.SmoothStep(0f, 1f, u-ix), sy = Mathf.SmoothStep(0f, 1f, v-iy);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix,iy),Hash(ix+1,iy),sx),
                          Mathf.Lerp(Hash(ix,iy+1),Hash(ix+1,iy+1),sx),sy);
    }

    Material GroundFinish(GroundPattern pattern, Vector2 repeats)
    {
        int size = pattern == GroundPattern.Meadow ? 256 : 128;
        var texture = new Texture2D(size,size,TextureFormat.RGBA32,true) {
            name = "Highway " + pattern, wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear, anisoLevel = 4
        };
        var pixels = new Color32[size*size];
        var grain = new System.Random(1729);
        for(int y=0; y<size; y++)
        for(int x=0; x<size; x++)
        {
            float field = GroundNoise(x,y,4,size), detail = GroundNoise(x,y,24,size);
            float grit = (float)grain.NextDouble();
            float u = (float)x/size, v = (float)y/size;
            Color color;
            if(pattern == GroundPattern.Meadow)
            {
                float stripe = Mathf.Sin(2*Mathf.PI*(3*u + .16f*Mathf.Sin(2*Mathf.PI*v)));
                float mix = .52f*field + .24f*detail + .09f*grit + .075f*(1f+stripe);
                color = Color.Lerp(new Color(.36f,.42f,.25f),new Color(.50f,.53f,.32f),mix);
            }
            else if(pattern == GroundPattern.Gravel || pattern == GroundPattern.Asphalt)
            {
                float pebble = .20f*field + .46f*detail + .34f*grit;
                color = pattern==GroundPattern.Asphalt
                    ? Color.Lerp(new Color(.215f,.23f,.235f),new Color(.26f,.27f,.28f),pebble)
                    : Color.Lerp(new Color(.46f,.39f,.30f),new Color(.78f,.70f,.54f),pebble);
            }
            else
            {
                float bed = Mathf.Repeat(5*v + .08f*Mathf.Sin(2*Mathf.PI*u) + .055f*field,1);
                float seam = Mathf.SmoothStep(0,1,bed/.12f)*Mathf.SmoothStep(0,1,(1-bed)/.29f);
                color = Color.Lerp(new Color(.33f,.265f,.20f),new Color(.67f,.56f,.43f),
                    .36f*seam + .22f*detail + .12f*grit + .30f*v);
            }
            pixels[y*size+x]=color;
        }
        if(pattern==GroundPattern.Strata)texture.wrapModeV=TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        groundTextures.Add(texture);
        bool insidePit=pattern==GroundPattern.Gravel || pattern==GroundPattern.Strata;
        var finish=Look5Lit(texture,Color.white,insidePit ? .15f : 0f);
        finish.name=texture.name;
        finish.SetTextureScale("_BaseMap",repeats);
        finish.SetTextureScale("_EmissionMap",repeats);
        return finish;
    }

    void PrepareRoadsideScenery()
    {
        var map=owner.transform.Find("HighwayChapter2_20260927");
        if(map)
        {
            var city=map.Find("Korean city scenery");
            if(city)
            {
                foreach(int index in new[]{2,12,19})
                {
                    Vector3 shift=index==19 ? Vector3.back*18f : Vector3.left*12f;
                    ShiftApartment(city.Find("Apartment complex "+index),shift);
                    ShiftApartment(city.Find("Toon apartment silhouettes 20/Apartment "+index),shift);
                }
            }
            var ground=map.Find("Korean city scenery/Landscape base");
            if(ground && ground.TryGetComponent(out meadowRenderer) && meadowRenderer.enabled && ground.gameObject.activeInHierarchy)
            {
                originalMeadow=meadowRenderer.sharedMaterial;
                var size=meadowRenderer.bounds.size;
                meadowFinish=GroundFinish(GroundPattern.Meadow,new Vector2(size.x/22f,size.z/22f));
                meadowRenderer.sharedMaterial=meadowFinish;
            }
            FrameSign(map.Find("Fork sign/Green board"));
            FrameSign(map.Find("Rest stop approach/Green board"));
        }
        if(map)WatchOverheads(map);
        foreach(var sceneRoot in owner.gameObject.scene.GetRootGameObjects())
        {
            if(sceneRoot.name!="ChapterApproach_20261015")continue;
            var sign=sceneRoot.transform.Find("Destination sign face");
            FrameSign(sign);
            if(sign)
            {
                var support=new GameObject("Destination gantry hardware").transform;
                support.SetParent(root,false);
                support.SetPositionAndRotation(sign.position,sign.rotation);
                for(int chord=-1;chord<=1;chord+=2)
                    Surface(support,"Gantry truss chord",new Vector3(0,.06f+chord*.22f,.18f),new Vector3(20.18f,.12f,.26f),dark);
                for(int bay=0;bay<10;bay++)
                {
                    var span=new Vector3(2f,bay%2==0?.44f:-.44f,0);
                    var brace=Surface(support,"Gantry diagonal",new Vector3(-9f+2f*bay,.06f,.18f),
                        new Vector3(span.magnitude,.075f,.12f),dark);
                    brace.localRotation=Quaternion.FromToRotation(Vector3.right,span);
                }
                for(int side=-1;side<=1;side+=2)
                    Surface(support,"Sign mounting bracket",new Vector3(side*2.75f,.04f,.13f),new Vector3(.16f,.82f,.20f),dark);
                CacheOverhead(support);
                CacheOverhead(sign);
            }
            BuildArrival(sceneRoot.transform);
            break;
        }
    }

    readonly List<(Transform node,Vector3 original)> shiftedApartments=new();
    readonly List<Renderer> overheadRenderers=new();
    readonly HashSet<Renderer> cameraHidden=new();
    Camera roadCamera;
    void ShiftApartment(Transform node,Vector3 shift)
    {
        if(!node)return;
        shiftedApartments.Add((node,node.position));node.position+=shift;
    }
    void CacheOverhead(Transform group)
    {
        if(!group)return;
        foreach(var renderer in group.GetComponentsInChildren<Renderer>(true))
            if(renderer.enabled && !renderer.forceRenderingOff)overheadRenderers.Add(renderer);
    }
    void WatchOverheads(Transform map)
    {
        CacheOverhead(map.Find("Fork sign"));
        CacheOverhead(map.Find("Rest stop approach"));
        var toll=map.Find("Toll exit without barriers");
        if(toll)foreach(Transform piece in toll)
        {
            if(piece.name=="Curved canopy assembly")continue;
            var renderer=piece.GetComponent<Renderer>();
            if(renderer && renderer.bounds.max.y>=toll.position.y+5f)CacheOverhead(piece);
        }
        roadCamera=Camera.main;
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=BeforeRoadCamera;
    }
    void BeforeRoadCamera(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
    {
        if(!isActiveAndEnabled || !owner || !owner.Player || camera!=roadCamera)return;
        UpdateOverheadVisibility(camera.transform.position,owner.Player.transform.position+Vector3.up);
    }
    void UpdateOverheadVisibility(Vector3 eye,Vector3 torso)
    {
        Vector3 delta=torso-eye;
        var ray=new Ray(eye,delta.normalized);
        float length=delta.magnitude;
        foreach(var renderer in overheadRenderers)
        {
            if(!renderer)continue;
            var bounds=renderer.bounds;
            bounds.Expand(1f);
            bool blocks=renderer.gameObject.activeInHierarchy && bounds.IntersectRay(ray,out float distance) && distance<=length;
            if(blocks && !renderer.forceRenderingOff){renderer.forceRenderingOff=true;cameraHidden.Add(renderer);}
            else if(!blocks && cameraHidden.Remove(renderer))renderer.forceRenderingOff=false;
        }
    }
    void RestoreOverheads()
    {
        foreach(var r in cameraHidden)if(r)r.forceRenderingOff=false;
        cameraHidden.Clear();
    }

    void FrameSign(Transform board)
    {
        if(!board)return;
        var frame=new GameObject("White sign border").transform;
        frame.SetParent(board,false);
        signFrames.Add(frame.gameObject);
        // Board is a scaled unit cube. Inset each line by the same number of metres.
        Vector3 scale=board.lossyScale;
        float width=.055f/Mathf.Abs(scale.x), height=.055f/Mathf.Abs(scale.y);
        for(int side=-1;side<=1;side+=2)
        {
            Surface(frame,"Horizontal border",new Vector3(0,side*(.5f-2*height),-.515f),new Vector3(1-3*width,height,.02f),bodyWhite);
            Surface(frame,"Vertical border",new Vector3(side*(.5f-2*width),0,-.515f),new Vector3(width,1-3*height,.02f),bodyWhite);
        }
    }

    void BuildArrival(Transform approach)
    {
        var hall=approach.Find("Hall");
        var store=approach.Find("Store");
        if(!hall || !store)return;
        var lot=new GameObject("Rest area parking and wooded ridge").transform;
        lot.SetParent(root,false);
        lot.SetPositionAndRotation(approach.position,approach.rotation);
        float edge=Mathf.Max(hall.localPosition.x,store.localPosition.x)+10f;
        float rear=Mathf.Max(hall.localPosition.z,store.localPosition.z)+8f;
        const float near=-19f, inner=6f;
        var asphalt=GroundFinish(GroundPattern.Asphalt,new Vector2((edge-inner)/3.5f,(rear-near)/3.5f));
        // Meet the existing forecourt from below; its shoulder/dashes retain their own surface.
        Surface(lot,"Parking apron",new Vector3((edge+inner)*.5f,-.060f,(near+rear)*.5f),
            new Vector3(edge-inner,.16f,rear-near),asphalt);
        const float bayX=16f, first=-6f, spacing=3.30f;
        for(int i=0;i<=7;i++)
            Surface(lot,"White parking divider",new Vector3(bayX,.05f,first+i*spacing),new Vector3(5.6f,.018f,.105f),bodyWhite);
        Surface(lot,"Bay end line",new Vector3(bayX+2.75f,.05f,first+3.5f*spacing),new Vector3(.105f,.018f,7*spacing),bodyWhite);
        int[] occupied={0,2,4,6};
        string[] sources={"V01_compact_car","V07_taxi","V03_black_suv","V02_white_sedan"};
        for(int i=0;i<occupied.Length;i++)
        {
            Transform body=null;
            foreach(var car in owner.oppositeCars)
            {
                if(car)body=car.Find(sources[i]);
                if(body)break;
            }
            if(!body && sedan)body=sedan.body;
            if(!body)continue;
            var stall=new GameObject("Occupied bay "+(occupied[i]+1)).transform;
            stall.SetParent(lot,false);
            stall.localPosition=new Vector3(bayX,.035f,first+(occupied[i]+.5f)*spacing);
            stall.localRotation=Quaternion.Euler(0,i==1?-90:90,0);
            var shell=Visual(body.gameObject,stall,"Parked highway car",new Vector3(2.08f,1.72f,4.4f));
            CenterAndGround(shell,stall);
        }
        var ridge=Look5Lit(null,new Color(.34f,.42f,.33f));
        var pine=Look5Lit(null,new Color(.25f,.36f,.245f));
        var leaf=Look5Lit(null,new Color(.37f,.46f,.285f));
        var bark=Look5Lit(null,new Color(.32f,.28f,.21f));
        var hillMesh=BuildFoliageMesh(true);
        var crown=BuildFoliageMesh(false);
        void Foliage(Mesh mesh,string name,Vector3 position,Vector3 scale,Material finish,int yaw)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(lot,false);
            go.transform.localPosition=position;go.transform.localRotation=Quaternion.Euler(0,yaw,0);go.transform.localScale=scale;
            go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=finish;
        }
        for(int i=0;i<3;i++)
            Foliage(hillMesh,"Wooded hill",new Vector3(-19f+i*34f,-1.2f,rear+24f+i%2*6f),
                new Vector3(29f,7f+i%2*2f,15f),ridge,9+i*11);
        for(int i=0;i<11;i++)
        {
            float x=-11f+i*5.7f, z=rear+6f+(i*7%11);
            float height=2.25f+(i*3%5)*.29f;
            Surface(lot,"Distant trunk",new Vector3(x,.9f,z),new Vector3(.35f,1.9f,.35f),bark);
            Foliage(crown,"Tree crown",new Vector3(x,1.25f,z),new Vector3(height*.75f,height,height*.68f),i%2==0?pine:leaf,i*31);
        }
    }

    Mesh BuildFoliageMesh(bool hill)
    {
        var vertices=new List<Vector3>();
        var triangles=new List<int>();
        // Independent faces give the small distant clusters flat-shaded planes.
        void Triangle(Vector3 a,Vector3 b,Vector3 c)
        {
            int n=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
        }
        Vector3 Ring(int i,float y,float radius,float turn)
        {
            float angle=(i+turn)*Mathf.PI/4;
            return new Vector3(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius);
        }
        float baseRadius=hill ? 1f : .63f, middleRadius=hill ? .72f : 1f;
        for(int i=0;i<8;i++)
        {
            var a=Ring(i,0,baseRadius,0);var b=Ring(i+1,0,baseRadius,0);
            var c=Ring(i,.42f,middleRadius,.25f);var d=Ring(i+1,.42f,middleRadius,.25f);
            Triangle(a,c,b);Triangle(b,c,d);Triangle(c,new Vector3(.12f,1,0),d);
            Triangle(Vector3.zero,a,b);
        }
        var mesh=new Mesh{name="Faceted highway foliage"};
        mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        tunnelMeshes.Add(mesh);
        return mesh;
    }

    void DisposeRoadsideScenery()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=BeforeRoadCamera;
        RestoreOverheads();overheadRenderers.Clear();
        foreach(var item in shiftedApartments)if(item.node)item.node.position=item.original;
        shiftedApartments.Clear();
        if(meadowRenderer && meadowRenderer.sharedMaterial==meadowFinish)meadowRenderer.sharedMaterial=originalMeadow;
        meadowRenderer=null;originalMeadow=meadowFinish=null;
        foreach(var frame in signFrames)if(frame){frame.SetActive(false);Destroy(frame);}
        signFrames.Clear();
        foreach(var texture in groundTextures)if(texture)Destroy(texture);
        groundTextures.Clear();
    }
}
