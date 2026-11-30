using System.Collections.Generic;
using UnityEngine;

public sealed partial class HighwayChapter2Revision
{
    const string Look5Assets="Highway/Look5/";
    const float Look5FallAt=286.8f, Look5LandAt=294f;
    Transform look5Damage;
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
        var finish=Look5Lit(tex,new Color(.88f,.91f,.96f),.24f);
        foreach(var r in b.GetComponentsInChildren<MeshRenderer>(true))SetFinish(r,finish);
        var slab=Resources.Load<GameObject>(Look5Assets+"slab");
        if(slab)
        {
            var accent=Look5Lit(Resources.Load<Texture2D>(Look5Assets+"slab-tex"),new Color(.90f,.91f,.94f),.26f);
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
                foreach(var r in facet.GetComponentsInChildren<MeshRenderer>(true))SetFinish(r,accent);
            }
        }
        return true;
    }

    void BuildLook5Road()
    {
        var tex=Resources.Load<Texture2D>(Look5Assets+"TunnelAsphalt");
        float half=HighwayChapter2Data.Value("laneWidth")*1.5f;
        if(tex)BuildRoadStrip("Look 5 asphalt, worn lane paint, baked light",TunnelVisualFrom,TunnelTo,-half,half,.143f,Look5Lit(tex,Color.white));
        var paving=Look5Lit(tex,tex?new Color(.68f,.69f,.67f):new Color(.23f,.24f,.235f));
        BuildRoadStrip("Left fresh cement",TunnelFrom,TunnelCollapse,-5.60f,-1.70f,.151f,paving);
    }

    void BuildRoadStrip(string title,float start,float end,float left,float right,float height,Material finish)
    {
        int steps=Mathf.CeilToInt((end-start)*2f);
        var pts=new Vector3[(steps+1)*2];var uv=new Vector2[pts.Length];var ids=new int[steps*6];
        float half=HighwayChapter2Data.Value("laneWidth")*1.5f;
        for(int i=0;i<=steps;i++)
        {
            float d=Mathf.Lerp(start,end,i/(float)steps);
            owner.Route.Sample(d,false,out var center,out var axis);
            var side=Vector3.Cross(Vector3.up,axis).normalized;
            for(int j=0;j<2;j++)
            {
                int k=i*2+j;
                float across=j==0?left:right;
                pts[k]=tunnel.InverseTransformPoint(center+side*across+Vector3.up*height);
                uv[k]=new Vector2(Mathf.InverseLerp(-half,half,across),(d-TunnelVisualFrom)/10.8f);
            }
            if(i<steps){int k=i*6,j=i*2;ids[k]=j;ids[k+1]=j+2;ids[k+2]=j+1;ids[k+3]=j+1;ids[k+4]=j+2;ids[k+5]=j+3;}
        }
        var mesh=new Mesh{name=title,vertices=pts,uv=uv,triangles=ids};
        mesh.RecalculateNormals();mesh.RecalculateBounds();tunnelMeshes.Add(mesh);
        var go=new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(tunnel,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=finish;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void BuildLook5Worksite()
    {
        look5Damage=new GameObject("Look 5 ceiling fractures and debris").transform;
        look5Damage.SetParent(tunnel,false);
        var darkEdge=NovemberMaterial(new Color(.09f,.065f,.045f));
        var brokenEdge=Look5Lit(null,new Color(.40f,.35f,.29f),.15f);
        var steel=Look5Lit(null,new Color(.22f,.14f,.09f),.16f);
        const float mid=TunnelCollapse-TunnelFrom-1f;
        for(int i=0;i<13;i++)
        {
            float ang=Mathf.Lerp(.46f,2.67f,i/12f);
            float x=6.06f*Mathf.Cos(ang), y=2.34f+7.94f*Mathf.Sin(ang);
            float z=mid+Mathf.Sin(i*2.13f)*.58f;
            var black=Surface(look5Damage,"Jagged fracture shadow",new Vector3(x,y,z),new Vector3(1.42f,.16f,1.02f),darkEdge);
            black.localRotation=Quaternion.Euler(0,i%3*13-15,ang*Mathf.Rad2Deg-90f);
            var lip=Surface(look5Damage,"Exposed concrete edge",new Vector3(x*.975f,y-.24f,z+.45f),new Vector3(1.17f,.22f,.28f),brokenEdge);
            lip.localRotation=Quaternion.Euler(6f,6-i%4*8,ang*Mathf.Rad2Deg-90f);
            if(i%2==0)
            {
                var rod=Surface(look5Damage,"Exposed angled rebar",new Vector3(x*.95f,y-.74f,z-.18f),new Vector3(.045f,.94f,.05f),steel);
                rod.localRotation=Quaternion.Euler(22f,0,i%4==0?17f:-23f);
            }
        }
        var slabPrefab=Resources.Load<GameObject>(Look5Assets+"slab");
        var slabTex=Resources.Load<Texture2D>(Look5Assets+"slab-tex");
        var finish=Look5Lit(slabTex,new Color(.87f,.91f,.95f),.23f);
        look5Falls=new Transform[3];
        for(int i=0;i<look5Falls.Length;i++)
        {
            var shape=slabPrefab?Look5Fit(slabPrefab,look5Damage,"Live Meshy falling slab "+(i+1),new Vector3(2.76f-i*.25f,.64f+i*.1f,1.6f+i*.19f)):null;
            if(!shape)shape=Surface(look5Damage,"Fallback falling concrete slab",Vector3.zero,new Vector3(2.65f,.62f,1.75f),brokenEdge);
            else foreach(var r in shape.GetComponentsInChildren<MeshRenderer>(true))SetFinish(r,finish);
            look5Falls[i]=shape;
        }
        var dust=Effect(assets?assets.smoke:null,look5Damage,"Localized collapse dust",new Vector3(0,1.25f,mid-.7f),1);
        look5Dust=dust?dust.GetComponentsInChildren<ParticleSystem>(true):System.Array.Empty<ParticleSystem>();
        foreach(var ps in look5Dust)
        {
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=false;main.playOnAwake=false;main.maxParticles=18;
            main.startSpeed=.8f;main.startLifetime=.78f;main.startSize=1.15f;main.startColor=new Color(.53f,.43f,.34f,.38f);
            var e=ps.emission;e.rateOverTime=0;e.SetBursts(new[]{new ParticleSystem.Burst(.04f,(short)14)});
            var sh=ps.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new Vector3(8f,1.5f,1.8f);
        }
        BuildLook5DamagedBore(look5Damage);
        look5Damage.gameObject.SetActive(false);
        var frame=NovemberMaterial(new Color(.19f,.17f,.13f));
        var bulb=Look5Lit(null,new Color(1f,.66f,.21f),1.30f);
        var cone=Look5Lit(null,new Color(.92f,.32f,.10f));
        var ivory=Look5Lit(null,new Color(.91f,.81f,.65f));
        for(int i=0;i<2;i++)
        {
            float z=i==0?22f:57f;
            Surface(tunnel,"Worklight foot",new Vector3(-5.47f,.19f,z),new Vector3(.66f,.14f,.5f),frame);
            Surface(tunnel,"Worklight stem",new Vector3(-5.47f,.93f,z),new Vector3(.075f,1.45f,.075f),frame);
            Surface(tunnel,"Worklight housing",new Vector3(-5.47f,1.77f,z),new Vector3(.30f,.32f,.59f),frame);
            Surface(tunnel,"Warm worklight panel",new Vector3(-5.29f,1.77f,z),new Vector3(.068f,.225f,.49f),bulb);
        }
        // Reflective cones sit on the running-side asphalt at the foot of the divider.
        for(int i=0;i<8;i++)
        {
            float z=3f+8.2f*i;
            const float x=-1.36f; // Divider right face is x=-1.66m. Cone base half-width is .20m.
            Surface(tunnel,"Closed-lane barrel base",new Vector3(x,.163f,z),new Vector3(.40f,.034f,.40f),frame);
            const int sides=12;
            var vs=new List<Vector3>();var orange=new List<int>();var white=new List<int>();
            void Band(float low,float high,float r0,float r1,List<int> tris)
            {
                for(int j=0;j<sides;j++)
                {
                    float a=j*Mathf.PI*2/sides,b=(j+1)*Mathf.PI*2/sides;
                    int k=vs.Count;
                    Vector3 Point(float angle,float y,float r)=>new(Mathf.Cos(angle)*r,y,Mathf.Sin(angle)*r);
                    vs.Add(Point(a,low,r0));vs.Add(Point(b,low,r0));vs.Add(Point(b,high,r1));vs.Add(Point(a,high,r1));
                    tris.AddRange(new[]{k,k+2,k+1,k,k+3,k+2});
                }
            }
            Band(0,.205f,.174f,.113f,orange);Band(.205f,.30f,.113f,.085f,white);
            Band(.30f,.505f,.085f,.024f,orange);Band(.505f,.505f,.024f,0,orange);
            var mesh=new Mesh{name="Reflective traffic cone"};mesh.SetVertices(vs);mesh.subMeshCount=2;
            mesh.SetTriangles(orange,0);mesh.SetTriangles(white,1);mesh.RecalculateNormals();mesh.RecalculateBounds();tunnelMeshes.Add(mesh);
            var node=new GameObject("Grounded orange traffic cone",typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(tunnel,false);node.transform.localPosition=new Vector3(x,.18f,z);
            node.GetComponent<MeshFilter>().sharedMesh=mesh;node.GetComponent<MeshRenderer>().sharedMaterials=new[]{cone,ivory};
        }
    }

    void BuildLook5DamagedBore(Transform parent)
    {
        // A continuous, open-ended liner with a sagged ceiling, not a plane facing the camera.
        // Keep it behind the impact line and remove it when the boss clears.
        const int facets=28;
        const float start=318.8f, step=3.10f;
        var points=new List<Vector3>();
        var triangles=new List<int>();
        void Face(Vector2 a,Vector2 b,Vector2 c,Vector2 e,float d0,float d1)
        {
            Vector3 pt(Vector2 xy,float d)
            {
                owner.Route.Sample(d,false,out var pos,out var dir);
                return parent.InverseTransformPoint(pos+Vector3.Cross(Vector3.up,dir)*xy.x+Vector3.up*xy.y);
            }
            int n=points.Count;
            points.Add(pt(a,d0));points.Add(pt(b,d0));points.Add(pt(c,d1));points.Add(pt(e,d1));
            triangles.Add(n);triangles.Add(n+2);triangles.Add(n+1);
            triangles.Add(n);triangles.Add(n+3);triangles.Add(n+2);
        }
        void Bake(string title,Material mat)
        {
            var m=new Mesh{name=title};m.SetVertices(points);m.SetTriangles(triangles,0);
            m.RecalculateNormals();m.RecalculateBounds();tunnelMeshes.Add(m);
            var node=new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(parent,false);node.GetComponent<MeshFilter>().sharedMesh=m;
            var r=node.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            points.Clear();triangles.Clear();
        }
        var shell=new Color(.335f,.286f,.235f);
        var tile=new Color(.445f,.391f,.326f);
        var dark=new Color(.145f,.115f,.091f);
        Vector2 Arc(float a,float t,float offset=0)
        {
            float x=(Mathf.Lerp(6.12f,5.85f,t)+offset)*Mathf.Cos(a);
            float y=1.75f+(Mathf.Lerp(5.18f,4.24f,t)+offset)*Mathf.Sin(a);
            return new Vector2(x,y);
        }
        for(int j=0;j<4;j++)
        {
            float a=j/4f,b=(j+1)/4f,z0=start+step*j,z1=z0+step;
            for(int i=0;i<facets;i++)
            {
                float p=Mathf.PI*i/facets,q=Mathf.PI*(i+1)/facets;
                Face(Arc(p,a),Arc(q,a),Arc(q,b),Arc(p,b),z0,z1);
            }
            Bake("Open sagged vault arc "+j,NovemberMaterial(Color.Lerp(shell,dark,j*.21f)));
            float x0=Arc(0,a).x,x1=Arc(0,b).x;
            Face(new(x0,.16f),new(x0,1.75f),new(x1,1.75f),new(x1,.16f),z0,z1);
            Face(new(-x0,1.75f),new(-x0,.16f),new(-x1,.16f),new(-x1,1.75f),z0,z1);
            Bake("Receding tiled sidewalls "+j,NovemberMaterial(Color.Lerp(tile,dark,j*.22f)));
        }
        var rib=NovemberMaterial(new Color(.425f,.348f,.257f));
        for(int i=0;i<facets;i++)
        {
            float p=Mathf.PI*i/facets,q=Mathf.PI*(i+1)/facets;
            Face(Arc(p,0,-.06f),Arc(q,0,-.06f),Arc(q,.015f,-.06f),Arc(p,.015f,-.06f),start,start+.19f);
        }
        Bake("Exposed broken vault edge",rib);
    }

    void TickLook5Collapse(float d)
    {
        if(!look5Damage||d<Look5FallAt||d>=TunnelTo+2)return;
        if(collapseStarted&&!rubble.Alive){if(look5Damage.gameObject.activeSelf)look5Damage.gameObject.SetActive(false);return;}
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




