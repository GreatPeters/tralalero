using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class HighwayChapter2Revision
{
    const string BoreResources = "HighwayRevision/Guryong/";
    static readonly int OpenStation = Shader.PropertyToID("_OpenStation");
    readonly List<Material> tunnelCutawayFinishes = new();
    float previousOpenStation;

    void BuildGuryongLining()
    {
        var architecture = new GameObject("Guryong tunnel architecture").transform;
        architecture.SetParent(tunnel, false);
        new TunnelBuilder(this, architecture).Build();
        previousOpenStation = float.NaN;
        UpdateTunnelCutaway(0);
    }

    void UpdateTunnelCutaway(float station)
    {
        // Keep the entire outer shell on approach. Open space for the high chase
        // camera as it climbs over the lip, independently of the inward-facing bore.
        float enter = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(TunnelVisualFrom-7, TunnelVisualFrom+8, station));
        float cut = Mathf.Lerp(TunnelVisualFrom-32, Mathf.Min(station, TunnelTo+30)+28, enter);
        if (cut == previousOpenStation) return;
        previousOpenStation = cut;
        foreach (var m in tunnelCutawayFinishes) m.SetFloat(OpenStation, cut);
    }

    // Vertices are authored as (road-right, height, absolute route station).
    // Bake directly into one mesh per finish. No temporary primitive renderers.
    sealed class TunnelBuilder
    {
        const float First = TunnelVisualFrom, Last = TunnelTo;
        const float Half = 7.08f, Spring = 3.2f, Rise = 7.55f, Permanent = 4000;
        const int Facets = 24;
        readonly HighwayChapter2Revision revision;
        readonly Transform parent;
        readonly Dictionary<float, (Vector3 center, Vector3 right)> frames = new();
        readonly List<Batch> batches = new();
        readonly Batch concrete, vault, tiles, detail, lamps, signs, terrain;
        static readonly Color White = Color.white;
        static readonly Color Steel = new Color32(74,88,91,255);
        static readonly Color Graphite = new Color32(42,53,55,255);
        static readonly Color Silver = new Color32(176,184,178,255);
        static readonly Rect Unit = new(0,0,1,1);

        public TunnelBuilder(HighwayChapter2Revision revision, Transform parent)
        {
            this.revision=revision;
            this.parent=parent;
            var shader=Resources.Load<Shader>(BoreResources+"BoreFinish");
            Batch Finish(string name, string texture, float relief, bool cut)
            {
                var m=new Material(shader){name=name};
                if(texture!=null)m.mainTexture=Resources.Load<Texture2D>(BoreResources+texture);
                m.SetFloat("_Relief",relief);
                revision.novemberMaterials.Add(m);
                if(cut)revision.tunnelCutawayFinishes.Add(m);
                var batch=new Batch(this,m);
                batches.Add(batch);
                return batch;
            }
            concrete=Finish("Portal concrete and maintenance curbs","ShutteredConcrete",.74f,true);
            vault=Finish("Segmental lining and exterior crown","Segments",.48f,true);
            tiles=Finish("Glazed ceramic sidewalls","GlazedTile",.18f,false);
            detail=Finish("Hillside, metalwork and fittings",null,.88f,true);
            lamps=Finish("Arch lights, luminaires and reflectors",null,0,true);
            signs=Finish("Guryong signs and signal faces","TrafficSigns",0,true);
            terrain=Finish("Wooded cut slopes and exposed granite","CutSlope",.55f,true);
            revision.tunnelRoofFinish=vault.material;
            revision.tunnelPanels=tiles.material;
            revision.tunnelLight=lamps.material;
        }

        Vector3 Local(Vector3 p)
        {
            if(!frames.TryGetValue(p.z,out var frame))
            {
                revision.owner.Route.Sample(p.z,false,out var center,out var forward);
                frame=(center,Vector3.Cross(Vector3.up,forward));
                frames.Add(p.z,frame);
            }
            return parent.InverseTransformPoint(frame.center+frame.right*p.x+Vector3.up*p.y);
        }

        sealed class Batch
        {
            readonly TunnelBuilder builder;
            public readonly Material material;
            readonly List<Vector3> points=new();
            readonly List<Vector2> uv=new(), reveal=new();
            readonly List<Color32> colors=new();
            readonly List<int> triangles=new();
            public Batch(TunnelBuilder builder,Material material){this.builder=builder;this.material=material;}

            void Vertex(Vector3 p,Color tint,Vector2 tex,float bias)
            {
                points.Add(builder.Local(p)); colors.Add(tint); uv.Add(tex);
                reveal.Add(new Vector2(p.z+bias,0));
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint,
                Rect tex,float bias=Permanent,bool flip=false)
            {
                int n=points.Count;
                Vertex(a,tint,new(tex.xMin,tex.yMin),bias);Vertex(b,tint,new(tex.xMax,tex.yMin),bias);
                Vertex(c,tint,new(tex.xMax,tex.yMax),bias);Vertex(d,tint,new(tex.xMin,tex.yMax),bias);
                Index(n,n+1,n+2,flip);Index(n,n+2,n+3,flip);
            }
            void Index(int a,int b,int c,bool flip)
            {triangles.Add(a);triangles.Add(flip?c:b);triangles.Add(flip?b:c);}
            public void FaceXY(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool flip,float bias)
            {
                int n=points.Count;
                void Corner(Vector3 p)=>Vertex(p,White,new Vector2(p.x,p.y)*.25f,bias);
                Corner(a);Corner(b);Corner(c);Corner(d);
                Index(n,n+1,n+2,flip);Index(n,n+2,n+3,flip);
            }
            public void Ground(Vector3 a,Vector3 b,Vector3 c,Color color,bool flip=false)
            {
                int n=points.Count;
                void Corner(Vector3 p)=>Vertex(p,color,new Vector2(p.x+.33f*p.y,p.z+.62f*p.y)/5f,0);
                Corner(a);Corner(b);Corner(c);Index(n,n+1,n+2,flip);
            }
            public void Tri(Vector3 a,Vector3 b,Vector3 c,Color color,float bias)
            {
                int n=points.Count;
                Vertex(a,color,Vector2.zero,bias);Vertex(b,color,Vector2.right,bias);Vertex(c,color,Vector2.up,bias);
                Index(n,n+1,n+2,false);
            }
            public void Bake(Transform target=null,string name=null)
            {
                var mesh=new Mesh{name=name??material.name};
                mesh.SetVertices(points);mesh.SetTriangles(triangles,0);
                mesh.SetUVs(0,uv);mesh.SetUVs(1,reveal);mesh.SetColors(colors);
                mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
                builder.revision.tunnelMeshes.Add(mesh);
                var node=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(target?target:builder.parent,false);
                node.GetComponent<MeshFilter>().sharedMesh=mesh;
                var r=node.GetComponent<MeshRenderer>();r.sharedMaterial=material;
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
        }

        public void Build()
        {
            Bore();
            Portal(First,1);Portal(Last,-1);
            Hillside();
            for(float z=First+1;z<Last-2;z+=z<First+40?3.35f:6.2f)
                for(int side=-1;side<=1;side+=2) Fixture(side,z);
            foreach(float z in new[]{155f,188f,241f,295f})
                for(int side=-1;side<=1;side+=2) Fan(side*1.18f,z);
            for(int i=0;i<7;i++)
                for(int side=-1;side<=1;side+=2) Facilities(side,First+8+30*i,(i+(side>0?1:0))%2==0);
            foreach(var batch in batches)batch.Bake();
            CollapseLining();
        }
        static Vector3 Arch(float a,float z,float inset=0) =>
            new((Half+inset)*Mathf.Cos(a),Spring+(Rise+inset)*Mathf.Sin(a),z);
        static Color Gray(float value)=>new(value,value,value);

        void Bore()
        {
            for(float z=First;z<Last;z+=4)
            {
                float end=Mathf.Min(z+4,Last);
                for(int i=0;i<Facets;i++)
                {
                    float a=Mathf.PI*i/Facets,b=Mathf.PI*(i+1)/Facets;
                    var uv=new Rect((z-First)/4,5f*i/Facets,(end-z)/4,5f/Facets);
                    var tone=Gray(Mathf.Lerp(.98f,.76f,Mathf.Sin((a+b)*.5f)));
                    vault.Quad(Arch(a,z),Arch(a,end),Arch(b,end),Arch(b,z),tone,uv);
                    float outerBias=i<4||i>=Facets-4?Permanent:0;
                    vault.Quad(Arch(a,z,.18f),Arch(a,end,.18f),Arch(b,end,.18f),Arch(b,z,.18f),White,uv,outerBias,true);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side*Half, edge=side*(Half-.32f);
                    tiles.Quad(new(x,.19f,z),new(x,.19f,end),new(x,Spring,end),new(x,Spring,z),White,
                        new Rect((z-First)/3.2f,0,(end-z)/3.2f,1),Permanent,side<0);
                    concrete.Quad(new(edge,-.14f,z),new(edge,-.14f,end),new(edge,.36f,end),new(edge,.36f,z),Gray(.79f),Unit,Permanent,side<0);
                    concrete.Quad(new(edge,.36f,z),new(edge,.36f,end),new(x,.36f,end),new(x,.36f,z),White,Unit,Permanent,side<0);
                    Box(detail,new(x-.04f*side,Spring+.16f,(z+end)*.5f),new(.12f,.14f,end-z),Steel);
                }
            }
            for(float z=First+10;z<Last;z+=18)
                for(int i=0;i<Facets;i++)
                {
                    float a=Mathf.PI*i/Facets,b=Mathf.PI*(i+1)/Facets;
                    // Shallow bevels on both edges of each precast ring.
                    vault.Quad(Arch(a,z),Arch(a,z+.1f,-.12f),Arch(b,z+.1f,-.12f),Arch(b,z),Gray(.73f),Unit,22);
                    vault.Quad(Arch(a,z+.1f,-.12f),Arch(a,z+.28f,-.12f),Arch(b,z+.28f,-.12f),Arch(b,z+.1f,-.12f),Gray(1.1f),Unit,22);
                    vault.Quad(Arch(a,z+.28f,-.12f),Arch(a,z+.39f),Arch(b,z+.39f),Arch(b,z+.28f,-.12f),White,Unit,22);
                }
        }

        static void Box(Batch batch,Vector3 p,Vector3 size,Color color,float bias=Permanent,Quaternion? rotation=null)
        {
            var rot=rotation??Quaternion.identity;
            Vector3 a=p-rot*(size*.5f),b=a+rot*(Vector3.right*size.x);
            Vector3 up=rot*(Vector3.up*size.y),d=a+up,c=b+up;
            var dz=rot*(Vector3.forward*size.z);
            batch.Quad(a,d,c,b,color,Unit,bias);
            batch.Quad(a+dz,b+dz,c+dz,d+dz,color,Unit,bias);
            batch.Quad(a,a+dz,d+dz,d,color,Unit,bias);
            batch.Quad(b,c,c+dz,b+dz,color,Unit,bias);
            batch.Quad(d,d+dz,c+dz,c,color,Unit,bias);
            batch.Quad(a,b,b+dz,a+dz,color,Unit,bias);
        }

        void CollapseLining()
        {
            // Same impact line, fracture poses and four sagged bays as the Look 5
            // collapse. Only the static lining joins this batch; live slabs retain their pivots.
            var batch=new Batch(this,detail.material);
            for(int i=0;i<13;i++)
            {
                float a=Mathf.Lerp(.46f,2.67f,i/12f), x=6.06f*Mathf.Cos(a), y=2.34f+7.94f*Mathf.Sin(a);
                float z=TunnelCollapse-1+Mathf.Sin(i*2.13f)*.58f;
                Box(batch,new(x,y,z),new(1.42f,.16f,1.02f),Gray(.10f),Permanent,Quaternion.Euler(0,i%3*13-15,a*Mathf.Rad2Deg-90));
                Box(batch,new(x*.975f,y-.24f,z+.45f),new(1.17f,.22f,.28f),new(.43f,.39f,.32f),Permanent,Quaternion.Euler(6,6-i%4*8,a*Mathf.Rad2Deg-90));
                if(i%2==0)Box(batch,new(x*.95f,y-.74f,z-.18f),new(.045f,.94f,.05f),Steel,Permanent,Quaternion.Euler(22,0,i%4==0?17:-23));
            }
            Vector3 Sag(float a,float t,float z,float inset=0) => new((Mathf.Lerp(6.12f,5.85f,t)+inset)*Mathf.Cos(a),
                1.75f+(Mathf.Lerp(5.18f,4.24f,t)+inset)*Mathf.Sin(a),z);
            for(int j=0;j<4;j++)
            {
                float t=j*.25f,u=t+.25f,z=318.8f+3.1f*j,end=z+3.1f;
                Color soot=new(.145f,.115f,.091f),shell=Color.Lerp(new(.335f,.286f,.235f),soot,j*.21f);
                for(int i=0;i<28;i++)
                {
                    float a=Mathf.PI*i/28,b=Mathf.PI*(i+1)/28;
                    batch.Quad(Sag(a,t,z),Sag(a,u,end),Sag(b,u,end),Sag(b,t,z),shell,Unit);
                    if(j==0)batch.Quad(Sag(a,0,z,-.06f),Sag(a,.015f,z+.19f,-.06f),
                        Sag(b,.015f,z+.19f,-.06f),Sag(b,0,z,-.06f),new(.425f,.348f,.257f),Unit);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    float x0=side*Mathf.Lerp(6.12f,5.85f,t),x1=side*Mathf.Lerp(6.12f,5.85f,u);
                    batch.Quad(new(x0,.16f,z),new(x1,.16f,end),new(x1,1.75f,end),new(x0,1.75f,z),
                        Color.Lerp(new(.445f,.391f,.326f),soot,j*.22f),Unit,Permanent,side<0);
                }
            }
            batch.Bake(revision.look5Damage,"Fractured lining behind the rubble boss");
        }

        // The graphic's horizontal axis follows the reader, including at the far mouth.
        void Sign(Vector3 center,Vector3 right,float w,float h,Rect pixels,float bias)
        {
            var u=right*w*.5f;var v=Vector3.up*h*.5f;
            var uv=new Rect((pixels.x+1)/1024,(512-pixels.yMax+1)/512,(pixels.width-2)/1024,(pixels.height-2)/512);
            signs.Quad(center-u-v,center+u-v,center+u+v,center-u+v,White,uv,bias,true);
        }
        void Portal(float z,int inward)
        {
            const float halfWidth=8.15f, top=13.65f, thickness=1.44f, bias=23;
            float rear=z+inward*thickness;
            Color warm=White;
            void Front(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                // Planar shutter joints stay level across curved spandrels.
                concrete.FaceXY(a,b,c,d,inward>0,bias);
            }
            for(int i=0;i<Facets;i++)
            {
                float a=Mathf.PI*i/Facets,b=Mathf.PI*(i+1)/Facets;
                var p=Arch(a,z);var q=Arch(b,z);
                Front(q,p,new(p.x,top,z),new(q.x,top,z));
                concrete.Quad(p,Arch(a,rear),Arch(b,rear),q,warm,Unit,bias,inward<0);
                var outerP=Arch(a,z-.065f*inward,.28f);
                var outerQ=Arch(b,z-.065f*inward,.28f);
                concrete.Quad(q,p,outerP,outerQ,Gray(.88f),Unit,bias,inward>0);
                lamps.Quad(Arch(b,z-.084f*inward,.038f),Arch(a,z-.084f*inward,.038f),
                    Arch(a,z-.084f*inward,.12f),Arch(b,z-.084f*inward,.12f),new Color32(255,243,209,255),Unit,bias,inward>0);
            }
            // Span both corners down to the retaining footings.
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*Half, outside=side*halfWidth;
                float left=Mathf.Min(x,outside),right=Mathf.Max(x,outside);
                Front(new(left,-.24f,z),new(right,-.24f,z),new(right,top,z),new(left,top,z));
                concrete.Quad(new(x,-.24f,z),new(x,-.24f,rear),new(x,Spring,rear),new(x,Spring,z),warm,Unit,bias,side*inward<0);
                concrete.Quad(new(outside,-.28f,z),new(outside,top,z),new(outside,top+.32f,rear),new(outside,-.28f,rear),
                    warm,new Rect(0,0,.4f,3.5f),bias,side*inward<0);
                float end=z-5.4f*inward, tip=side*(halfWidth+.3f);
                var foot=new Vector3(x+.10f*side,-.32f,z);
                var toe=new Vector3(tip,-.32f,end);
                var tipTop=new Vector3(tip,.86f,end);
                var high=new Vector3(foot.x,4.65f,z);
                var width=new Vector3(.50f*side,0,0);
                concrete.Quad(foot,toe,tipTop,high,warm,new Rect(0,0,1.3f,1),Permanent,side*inward>0);
                concrete.Quad(foot+width,toe+width,tipTop+width,high+width,warm,Unit,Permanent,side*inward<0);
                concrete.Quad(high,tipTop,tipTop+width,high+width,Gray(1),Unit,Permanent,side*inward>0);
                // The warning face is on the leading end of the wing. At road height
                // the wing itself conceals a board mounted flush against the spandrel.
                float marker=tip+.23f*side;
                Box(detail,new(marker,1.17f,end),new(.76f,2.34f,.38f),Graphite);
                Sign(new(marker,1.17f,end-inward*.205f),Vector3.right*inward,.69f,2.20f,new(0,352,256,160),Permanent);
            }
            // Sloped cap between the projecting drip edge and the back of the wall.
            float lip=z-.19f*inward;
            Box(concrete,new(0,top-.04f,lip),new(halfWidth*2+.38f,.22f,.30f),Gray(.91f),bias);
            concrete.Quad(new(-halfWidth,top+.07f,lip),new(-halfWidth,top+.32f,rear),new(halfWidth,top+.32f,rear),new(halfWidth,top+.07f,lip),warm,Unit,bias,inward<0);
            Box(detail,new(0,12.32f,z-.19f*inward),new(6.18f,1.27f,.33f),Graphite,bias);
            Sign(new(0,12.32f,z-.37f*inward),Vector3.right*inward,6.02f,1.14f,new(0,0,1024,192),bias);
            Box(detail,new(0,10.82f,z-.32f*inward),new(10.85f,.19f,.23f),Steel,bias);
            for(int lane=0;lane<3;lane++)
            {
                float x=HighwayChapter2Data.Lane(lane)*inward;
                Box(detail,new(x,10.76f,z-.48f*inward),new(1.24f,1.18f,.34f),Graphite,bias);
                Box(detail,new(x,11.37f,z-.51f*inward),new(1.38f,.08f,.54f),Steel,bias);
                Sign(new(x,10.76f,z-.67f*inward),Vector3.right*inward,1.13f,1.07f,new(inward>0 && lane==0?0:160,192,160,160),bias);
            }
        }

        void Fixture(int side,float z)
        {
            float a=side>0?.51f:Mathf.PI-.51f;
            void Panel(Batch batch,float arc,float length,float depth,Color tone)
            {
                var p=Arch(a-arc,z,depth);var q=Arch(a+arc,z,depth);
                var dz=Vector3.forward*length;
                batch.Quad(p,p+dz,q+dz,q,tone,Unit);
            }
            Panel(detail,.052f,2.43f,-.10f,Graphite);
            Panel(lamps,.033f,2.22f,-.14f,new Color32(255,251,232,255));
        }
        void Fan(float x,float z)
        {
            const float y=9.46f,r=.53f,bias=24;
            Vector3 Ring(int i,float radius,float station)
            {
                float a=i*Mathf.PI/8;
                return new(x+radius*Mathf.Cos(a),y+radius*Mathf.Sin(a),station);
            }
            for(int i=0;i<16;i++)
            {
                void Band(float start,float end,float r0,float r1,Color color)
                    =>detail.Quad(Ring(i,r0,start),Ring(i+1,r0,start),Ring(i+1,r1,end),Ring(i,r1,end),color,Unit,bias);
                Band(z,z+.15f,r+.07f,r,Silver);Band(z+.15f,z+2.05f,r,r,Steel);
                Band(z+2.05f,z+2.2f,r,r+.07f,Silver);
                Band(z+.48f,z+.58f,r+.02f,r+.02f,Silver);Band(z+1.7f,z+1.8f,r+.02f,r+.02f,Silver);
                detail.Quad(Ring(i,r+.07f,z),Ring(i,r-.07f,z),Ring(i+1,r-.07f,z),Ring(i+1,r+.07f,z),Silver,Unit,bias);
                detail.Tri(new(x,y,z+.09f),Ring(i+1,r,z+.09f),Ring(i,r,z+.09f),Graphite,bias);
                if((i&1)==0)
                    detail.Tri(Ring(i,.10f,z+.03f),Ring(i+2,r-.09f,z+.03f),Ring(i+1,r-.08f,z+.03f),Silver,bias);
            }
            for(int j=0;j<2;j++)Box(detail,new(x,10.25f,z+.5f+j*1.17f),new(.15f,.85f,.12f),Steel,bias);
        }
        void Facilities(int side,float z,bool exit)
        {
            float x=(Half-.12f)*side;
            var along=Vector3.forward*side;
            Box(detail,new(x,1.6f,z),new(.22f,exit?.77f:1.53f,exit?2.25f:1.06f),exit?Graphite:new Color32(165,44,37,255));
            Sign(new(x-.12f*side,1.6f,z),-along,exit?2.16f:.98f,exit?.69f:1.44f,
                exit?new(320,192,448,160):new(768,192,256,320),Permanent);
            // Projecting repeaters can be read along the road as well as from the walkway.
            float bx=x-.43f*side;
            Box(detail,new(bx,2.8f,z),new(.91f,.59f,.14f),Steel);
            Sign(new(bx,2.8f,z-.083f),Vector3.right,.84f,.53f,
                exit?new(322,194,435,153):new(799,217,194,69),Permanent);
            for(int i=0;i<5&&z+i*6<Last;i++)
                Box(lamps,new((Half-.04f)*side,.88f,z+i*6),new(.09f,.115f,.33f),
                    side>0?new Color32(251,193,91,255):new Color32(124,217,158,255));
        }

        void Hillside()
        {
            // The steep left retaining cut stays inside the median; the broad wooded
            // shoulder descends to the right, away from the parallel opposing deck.
            float[] xs={-8.13f,-7.96f,-7.35f,-4.45f,.6f,5.8f,9.7f,15.5f,22.4f,29f};
            float[] heights={.02f,6.6f,11.3f,15.2f,17.1f,16.3f,13.2f,9.2f,4.6f,-.45f};
            Color[] stone={new Color32(118,125,106,255),new Color32(144,143,119,255),new Color32(106,117,104,255)};
            Color[] green={new Color32(106,137,85,255),new Color32(131,151,96,255),new Color32(89,120,79,255),new Color32(150,159,106,255)};
            var rng=new System.Random(2432);
            float[] stations={1.45f,4.2f,7,10,14,19,26,33,41,50,60,71,83,96,110,125,139,151,162,172,181,188,194,198.55f};
            var row=new Vector3[xs.Length];var last=new Vector3[xs.Length];
            for(int j=0;j<stations.Length;j++)
            {
                float dz=stations[j], blend=Mathf.SmoothStep(0,1,Mathf.Min(dz-1.45f,198.55f-dz)/12);
                for(int i=0;i<xs.Length;i++)
                {
                    float wave=(float)rng.NextDouble();
                    float x=xs[i]+(i<=2?0:1.8f)*(wave-.5f)*blend;
                    float front=i<2?heights[i]:i<6?13.94f:Mathf.Min(heights[i],13.7f);
                    float y=Mathf.Lerp(front,heights[i]+(i<=1?0:3.5f)*(wave-.23f),blend);
                    row[i]=new(x,y,First+dz);
                    if(j==0||i==0)continue;
                    var palette=(i<=3||i==7&&j%4==2)?stone:green;
                    terrain.Ground(last[i-1],row[i-1],row[i],palette[rng.Next(palette.Length)]);
                    terrain.Ground(last[i-1],row[i],last[i],palette[rng.Next(palette.Length)]);
                    if(i>=3&&i<=8&&j>0&&j<stations.Length-1&&(i+j)%3==0)
                        Tree(row[i],1.45f+wave*1.6f,rng.Next(3)!=0,green[rng.Next(green.Length)]);
                    if(i>=6&&i<9&&j%2!=0)
                        Boulder(Vector3.Lerp(row[i-1],row[i],.60f),1.35f+wave,stone[rng.Next(3)]);
                    if((j==2||j==stations.Length-3)&&i>=3&&i<=6)
                        Boulder(Vector3.Lerp(last[i],row[i],.74f),1.15f+.6f*wave,stone[(i+j)%3]);
                }
                (row,last)=(last,row);
            }
            // Close the exposed end slopes beside each headwall, down to natural grade.
            for(int mouth=0;mouth<2;mouth++)
            {
                int inward=mouth==0?1:-1;
                float lip=mouth==0?First:Last;
                var foot=new Vector3(8.15f,-.28f,lip-inward*5.4f);
                var ridge=new Vector3(8.15f,13.85f,lip+inward*1.45f);
                for(int i=6;i<xs.Length;i++)
                {
                    var nextFoot=new Vector3(xs[i]+1.1f,-.28f,lip-inward*(i==7?8.1f:5.3f));
                    var nextRidge=new Vector3(xs[i],Mathf.Min(heights[i],13.7f),lip+inward*1.45f);
                    var knee=Vector3.Lerp(foot,ridge,.42f)+new Vector3(.2f,0,-.8f*inward);
                    var nextKnee=Vector3.Lerp(nextFoot,nextRidge,.42f)+new Vector3(.2f,0,-.8f*inward);
                    var grass=green[(i+mouth)%4];var granite=stone[(i+mouth)%3];
                    terrain.Ground(foot,nextFoot,nextKnee,grass,inward>0);
                    terrain.Ground(foot,nextKnee,knee,grass,inward>0);
                    terrain.Ground(knee,nextKnee,nextRidge,granite,inward>0);
                    terrain.Ground(knee,nextRidge,ridge,granite,inward>0);
                    if(i==6)
                    {
                        var baseAtLip=new Vector3(8.15f,-.28f,ridge.z);
                        terrain.Ground(foot,knee,baseAtLip,granite,inward<0);
                        terrain.Ground(knee,ridge,baseAtLip,granite,inward<0);
                    }
                    var ledge=Vector3.Lerp(knee,nextKnee,.47f);
                    Boulder(ledge,1.1f,stone[i%3]);
                    Tree(Vector3.Lerp(foot,knee,.59f),1.6f+i*.13f,i%2==0,green[i%4]);
                    foot=nextFoot;ridge=nextRidge;
                }
            }
        }
        void Boulder(Vector3 foot,float size,Color color)
        {
            var top=foot+new Vector3(-.22f,.43f,.17f)*size;
            for(int i=0;i<6;i++)
            {
                Vector3 Ring(int n,float height,float r)
                {
                    float a=n*Mathf.PI/3+.4f;
                    return foot+new Vector3(1.14f*Mathf.Cos(a)*r,height,.72f*Mathf.Sin(a)*r)*size;
                }
                var a=Ring(i,.18f,.88f);var b=Ring(i+1,.18f,.88f);
                terrain.Ground(Ring(i,-.65f,1.22f),a,b,color);
                terrain.Ground(Ring(i,-.65f,1.22f),b,Ring(i+1,-.65f,1.22f),color);
                terrain.Ground(a,top,b,Color.Lerp(color,Silver,.20f));
            }
        }
        void Tree(Vector3 foot,float size,bool pine,Color foliage)
        {
            var bark=new Color32(95,86,66,255);
            Color needles=pine?Color.Lerp(foliage,new Color32(35,84,64,255),.66f):foliage;
            Box(detail,foot+new Vector3(.035f,.32f,0)*size,new(size*.10f,size*.70f,size*.10f),bark,0,Quaternion.Euler(0,0,-8));
            int crowns=pine?4:2;
            for(int tier=0;tier<crowns;tier++)
            {
                float angle=tier*2.38f+foot.x;
                var branch=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*size*(tier==crowns-1?.08f:.25f);
                var center=foot+branch+Vector3.up*size*(.40f+tier*(pine?.115f:.19f));
                float radius=size*(pine?.37f:.47f);
                if(tier<3&&pine)Box(detail,center-branch*.46f,new(size*.09f,size*.095f,branch.magnitude*1.22f),bark,0,Quaternion.LookRotation(branch.normalized));
                for(int i=0;i<7;i++)
                {
                    Vector3 Rim(int n,float r,float h)
                    {
                        float a=n*2*Mathf.PI/7+tier*.24f;
                        return center+new Vector3(r*Mathf.Cos(a),h,r*Mathf.Sin(a));
                    }
                    float waist=size*(pine?.075f:.18f);
                    detail.Quad(Rim(i,radius*.66f,0),Rim(i,radius,waist),Rim(i+1,radius,waist),Rim(i+1,radius*.66f,0),needles,Unit,0);
                    detail.Tri(Rim(i,radius,waist),center+Vector3.up*(size*(pine?.24f:.42f)),Rim(i+1,radius,waist),needles,0);
                }
            }
        }
    }
}
