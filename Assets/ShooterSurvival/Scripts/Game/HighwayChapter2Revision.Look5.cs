using System.Collections.Generic;
using UnityEngine;

public sealed partial class HighwayChapter2Revision
{
    const string Look5Assets="Highway/Look5/";
    const float Look5FallAt=286.8f, Look5LandAt=294f;
    Transform look5Damage, fallingDebris;
    Transform[] look5Falls;
    ParticleSystem[] look5Dust;

    Material Look5Lit(Texture2D texture,Color tint,float emission=0)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        novemberMaterials.Add(m);
        m.SetColor("_BaseColor",tint);
        if(texture)m.SetTexture("_BaseMap",texture);
        m.SetFloat("_Smoothness",.12f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        if(emission>0)
        {
            m.EnableKeyword("_EMISSION");
            if(texture)m.SetTexture("_EmissionMap",texture);
            m.SetColor("_EmissionColor",tint*emission);
        }
        return m;
    }

    Transform Look5Fit(GameObject prefab,Transform parent,string title,Vector3 dimensions)
    {
        var item=Visual(prefab,parent,title,dimensions,180f);
        var b=LocalVisualBounds(item,item);
        if(b.size.x<.01f||b.size.y<.01f||b.size.z<.01f)
        {Destroy(item.gameObject);return null;}
        item.localScale=new Vector3(dimensions.x/b.size.x,dimensions.y/b.size.y,dimensions.z/b.size.z);
        return item;
    }

    bool BuildLook5Rubble(Transform pile)
    {
        var prefab=Resources.Load<GameObject>(Look5Assets+"rubble");
        if(!prefab)return false;
        var b=Look5Fit(prefab,pile,"Look 5 Meshy concrete rubble",new Vector3(12.64f,3.78f,3.55f));
        if(!b)return false;
        b.localPosition=new Vector3(0,1.84f,.04f);
        var tex=Resources.Load<Texture2D>(Look5Assets+"rubble-tex");
        var finish=Look5Lit(tex,new Color(.94f,.92f,.87f),.27f);
        foreach(var r in b.GetComponentsInChildren<MeshRenderer>(true))SetFinish(r,finish);
        var slab=Resources.Load<GameObject>(Look5Assets+"slab");
        if(slab)
        {
            var accent=Look5Lit(Resources.Load<Texture2D>(Look5Assets+"slab-tex"),new Color(.90f,.91f,.94f),.26f);
            var front=Look5Lit(Resources.Load<Texture2D>(Look5Assets+"slab-tex"),new Color(1f,.94f,.84f),.36f);
            // Intersect each rotated slab with the base pile. The positions are visual only.
            var sizes=new[]{new Vector3(3.25f,.78f,1.9f),new Vector3(4.4f,.70f,2.35f),new Vector3(3.65f,.86f,2.05f),new Vector3(3.25f,.65f,1.85f)};
            var positions=new[]{new Vector3(-3.55f,1.31f,-.55f),new Vector3(-1.10f,1.75f,.25f),new Vector3(1.82f,1.53f,-.31f),new Vector3(4.13f,1.35f,.53f)};
            var angles=new[]{new Vector3(-24,-30,-14),new Vector3(38,16,40),new Vector3(22,-42,-42),new Vector3(49,21,28)};
            for(int i=0;i<sizes.Length;i++)
            {
                var facet=Look5Fit(slab,pile,"Settled broken ceiling facet "+(i+1),sizes[i]);
                if(!facet)continue;
                facet.localPosition=positions[i];
                facet.localRotation=Quaternion.Euler(angles[i]);
                foreach(var r in facet.GetComponentsInChildren<MeshRenderer>(true))SetFinish(r,positions[i].z<0f?front:accent);
            }
        }
        return true;
    }

    const float TunnelAsphaltHeight=.143f;
    // End before the two authored reward pads at d145 (including their visible bases).
    public const float PortalPitFrom=TunnelVisualFrom-8f, PortalPitTo=TunnelVisualFrom+6f;
    public const float TunnelPitDepth=3.4f;
    public static float PavementHeight(float d,float x,bool bypass)
    {
        if(bypass)return 0;
        if(x>=3*LeftClosureEdge && x<LeftClosureEdge &&
            (In(d,PortalPitFrom,PortalPitTo) || In(d,TunnelFrom,TunnelCollapse)))return -TunnelPitDepth;
        return d>=TunnelVisualFrom && d<=TunnelTo && Mathf.Abs(x)<=HighwayChapter2Data.Value("laneWidth")*1.5f ? TunnelAsphaltHeight : 0f;
    }
    void BuildLook5Road()
    {
        var tex=Resources.Load<Texture2D>(Look5Assets+"TunnelAsphalt");
        float half=HighwayChapter2Data.Value("laneWidth")*1.5f;
        var asphalt=Look5Lit(tex,Color.white);
        void Pave(float from,float to,float left,float right) =>
            BuildRoadStrip("Tunnel running surface",from,to,left,right,TunnelAsphaltHeight,asphalt);
        Pave(TunnelVisualFrom,TunnelTo,LeftClosureEdge,half);
        Pave(PortalPitTo,TunnelFrom,-half,LeftClosureEdge);
        Pave(TunnelCollapse,TunnelTo,-half,LeftClosureEdge);
        var finish=Resources.Load<Material>("HighwayRevision/TunnelWorks/Excavation");
        var amber=Look5Lit(null,new Color(1f,.26f,.018f),1.15f);
        void InstallPit(string name,float from)
        {
            var mesh=Resources.Load<Mesh>("HighwayRevision/TunnelWorks/"+name);
            var pit=MeshPart(tunnel,name,mesh,finish);
            Pose(pit,from,LeftClosureEdge,0,false);
            pit.GetComponent<MeshRenderer>().sharedMaterials=new[]{finish,amber};
            pit.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        InstallPit("Portal excavation",PortalPitFrom);
        InstallPit("Bore excavation",TunnelFrom);
    }

    void BuildRoadStrip(string title,float start,float end,float left,float right,float height,Material finish,
        Transform parent=null,bool bypass=false,float? rightHeight=null,float skew=0f)
    {
        if (!parent) parent=tunnel;
        int steps=Mathf.Max(1, Mathf.CeilToInt((end-start)*2f));
        var pts=new Vector3[(steps+1)*2];var uv=new Vector2[pts.Length];var ids=new int[steps*6];
        float half=HighwayChapter2Data.Value("laneWidth")*1.5f;
        for(int i=0;i<=steps;i++)
        {
            float d=Mathf.Lerp(start,end,i/(float)steps);
            for(int j=0;j<2;j++)
            {
                int k=i*2+j;
                float across=j==0?left:right;
                owner.Route.Sample(d+j*skew,bypass,out var center,out var axis);
                var side=Vector3.Cross(Vector3.up,axis);
                pts[k]=parent.InverseTransformPoint(center+side*across+Vector3.up*(j==0?height:rightHeight??height));
                uv[k]=new Vector2(Mathf.InverseLerp(-half,half,across),(d-TunnelVisualFrom)/10.8f);
            }
            if(i<steps){int k=i*6,j=i*2;ids[k]=j;ids[k+1]=j+2;ids[k+2]=j+1;ids[k+3]=j+1;ids[k+4]=j+2;ids[k+5]=j+3;}
        }
        var mesh=new Mesh{name=title,vertices=pts,uv=uv,triangles=ids};
        mesh.RecalculateNormals();mesh.RecalculateBounds();tunnelMeshes.Add(mesh);
        var go=new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(parent,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=finish;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void BuildLook5Worksite()
    {
        look5Damage=new GameObject("Look 5 ceiling fractures").transform;
        look5Damage.SetParent(tunnel,false);
        fallingDebris=new GameObject("Falling slabs and dust").transform;
        fallingDebris.SetParent(look5Damage,false);
        const float mid=TunnelCollapse-TunnelFrom-1f;
        var slabPrefab=Resources.Load<GameObject>(Look5Assets+"slab");
        var slabTex=Resources.Load<Texture2D>(Look5Assets+"slab-tex");
        var finish=Look5Lit(slabTex,new Color(.87f,.91f,.95f),.23f);
        look5Falls=new Transform[3];
        for(int i=0;i<look5Falls.Length;i++)
        {
            var shape=slabPrefab?Look5Fit(slabPrefab,fallingDebris,"Live Meshy falling slab "+(i+1),new Vector3(2.76f-i*.25f,.64f+i*.1f,1.6f+i*.19f)):null;
            if(!shape)shape=Surface(fallingDebris,"Fallback falling concrete slab",Vector3.zero,new Vector3(2.65f,.62f,1.75f),concrete);
            else foreach(var r in shape.GetComponentsInChildren<MeshRenderer>(true))SetFinish(r,finish);
            look5Falls[i]=shape;
        }
        var dust=Effect(assets?assets.smoke:null,fallingDebris,"Localized collapse dust",new Vector3(0,1.25f,mid-.7f),1);
        look5Dust=dust?dust.GetComponentsInChildren<ParticleSystem>(true):System.Array.Empty<ParticleSystem>();
        foreach(var ps in look5Dust)
        {
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=false;main.playOnAwake=false;main.maxParticles=18;
            main.startSpeed=.8f;main.startLifetime=.78f;main.startSize=1.15f;main.startColor=new Color(.53f,.43f,.34f,.38f);
            var e=ps.emission;e.rateOverTime=0;e.SetBursts(new[]{new ParticleSystem.Burst(.04f,(short)14)});
            var sh=ps.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new Vector3(8f,1.5f,1.8f);
        }
        BuildGuryongLining();
        look5Damage.gameObject.SetActive(false);
    }

    Mesh trafficConeMesh;
    void FitWorkCone(Transform cone)
    {
        for(int i=0;i<5;i++)
        {
            var tier=cone.Find("Taper "+i);
            if(tier)tier.gameObject.SetActive(false);
        }
        AddConeBody(cone,Vector3.up*.14f,new Vector3(1.39f,1.69f,1.39f),warning,bodyWhite);
    }

    void AddConeBody(Transform parent,Vector3 position,Vector3 scale,Material orange,Material white)
    {
        if(!trafficConeMesh)
        {
            const int sides=12;
            var vertices=new List<Vector3>();
            var shell=new List<int>();
            var band=new List<int>();
            void Ring(float low,float high,float r0,float r1,List<int> triangles)
            {
                Vector3 Point(float angle,float y,float radius)=>new(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius);
                for(int j=0;j<sides;j++)
                {
                    float a=j*Mathf.PI*2/sides,b=(j+1)*Mathf.PI*2/sides;
                    int k=vertices.Count;
                    vertices.Add(Point(a,low,r0));vertices.Add(Point(b,low,r0));
                    vertices.Add(Point(b,high,r1));vertices.Add(Point(a,high,r1));
                    triangles.AddRange(new[]{k,k+2,k+1,k,k+3,k+2});
                }
            }
            Ring(0,.205f,.174f,.113f,shell);Ring(.205f,.30f,.113f,.085f,band);
            Ring(.30f,.505f,.085f,.024f,shell);Ring(.505f,.505f,.024f,0,shell);
            trafficConeMesh=new Mesh{name="Reflective traffic cone"};
            trafficConeMesh.SetVertices(vertices);trafficConeMesh.subMeshCount=2;
            trafficConeMesh.SetTriangles(shell,0);trafficConeMesh.SetTriangles(band,1);
            trafficConeMesh.RecalculateNormals();trafficConeMesh.RecalculateBounds();tunnelMeshes.Add(trafficConeMesh);
        }
        var body=parent.Find("Grounded orange traffic cone");
        // Always create a separate cone when the parent is the entire tunnel.
        if(!body || parent==tunnel)
        {
            body=new GameObject("Grounded orange traffic cone",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            body.SetParent(parent,false);
        }
        body.localPosition=position;body.localScale=scale;
        body.GetComponent<MeshFilter>().sharedMesh=trafficConeMesh;
        body.GetComponent<MeshRenderer>().sharedMaterials=new[]{orange,white};
    }


    void TickLook5Collapse(float d)
    {
        if(!look5Damage||d<Look5FallAt||d>=TunnelTo+2)return;
        if(collapseStarted&&!rubble.Alive){if(fallingDebris.gameObject.activeSelf)fallingDebris.gameObject.SetActive(false);return;}
        if(!look5Damage.gameObject.activeSelf)
        {
            look5Damage.gameObject.SetActive(true);
            foreach(var ps in look5Dust)if(ps)ps.Play(true);
        }
        const float mid=TunnelCollapse-TunnelFrom;
        for(int i=0;i<look5Falls.Length;i++)
        {
            var t=look5Falls[i];if(!t)continue;
            float u=Mathf.Clamp01((d-Look5FallAt-i*.50f)/(Look5LandAt-Look5FallAt-i*.5f));
            bool airborne=d<Look5LandAt&&!collapseStarted&&u<.998f;
            if(t.gameObject.activeSelf!=airborne)t.gameObject.SetActive(airborne);
            if(!airborne)continue;
            float s=u*u;
            t.localPosition=new Vector3((i-1)*3.55f+Mathf.Lerp(-.38f,.35f,u),Mathf.Lerp(6.55f+i*.44f,.75f+i*.62f,s),mid-1.55f+u*.8f+i*.22f);
            t.localRotation=Quaternion.Euler(Mathf.Lerp(12+i*15f,90-i*10f,u),i*64f+u*25f,(i-1)*38f+u*39f);
        }
    }
}




