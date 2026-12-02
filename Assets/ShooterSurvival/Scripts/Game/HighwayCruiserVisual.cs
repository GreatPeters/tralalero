using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One shared, logo-free cruiser/rider mesh for the five pooled Chapter 2 bikes.
// Local +Z is oncoming (the headlamp faces the player); the tires sit at y=0.
internal sealed class HighwayCruiserVisual
{
    enum Ink { Tire, Tread, Chrome, Steel, Teal, Edge, Glass, Jacket, Denim, Boot, Helmet, Visor, Lamp, Amber, Red, Glove }
    readonly Mesh mesh;
    readonly Texture2D palette;
    readonly Material material;

    public float Height => mesh.bounds.max.y;

    public HighwayCruiserVisual()
    {
        var colors = new Color32[] {
            new(28,32,39,255),new(53,60,68,255),new(198,216,224,255),new(85,108,121,255),
            new(18,95,108,255),new(43,155,155,255),new(71,130,151,255),new(62,38,44,255),
            new(53,62,86,255),new(30,27,32,255),new(52,55,69,255),new(28,40,52,255),
            new(255,243,189,255),new(255,172,62,255),new(199,54,55,255),new(39,32,37,255)
        };
        palette = new Texture2D(colors.Length,1,TextureFormat.RGBA32,false) { name="Cruiser palette",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
        palette.SetPixels32(colors);
        palette.Apply(false,true);
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name="Highway cruiser finish" };
        material.SetTexture("_BaseMap",palette);
        material.SetFloat("_Smoothness",.28f);
        var b = new Builder(colors.Length);
        b.Wheel(-.91f,.37f,.37f,.36f);
        b.Wheel(1.00f,.40f,.40f,.32f);
        b.Egg(Ink.Boot,new(0,.58f,-.31f),new(.52f,.22f,1.60f));
        b.Egg(Ink.Teal,new(0,.79f,-.88f),new(.56f,.23f,.66f),-12);
        b.Egg(Ink.Teal,new(0,.81f,1.02f),new(.36f,.15f,.66f),11);
        b.Egg(Ink.Teal,new(0,.96f,.18f),new(.71f,.48f,1.0f),-10);
        b.Egg(Ink.Edge,new(0,1.18f,.34f),new(.35f,.035f,.52f),-9);
        b.Egg(Ink.Chrome,new(0,1.20f,.39f),new(.12f,.045f,.13f));
        b.Egg(Ink.Boot,new(0,.96f,-.42f),new(.59f,.22f,.80f),-5);
        b.Egg(Ink.Steel,new(0,.63f,.08f),new(.58f,.49f,.63f));
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*.27f;
            b.Rod(Ink.Chrome,new(x,.42f,1.0f),new(x*.85f,1.19f,.61f),.048f);
            b.Rod(Ink.Steel,new(x,.43f,1.00f),new(x,.72f,.84f),.067f);
            b.Rod(Ink.Chrome,new(x,.59f,.05f),new(x,.89f,.28f),.115f);
            b.Rod(Ink.Chrome,new(x,.59f,.04f),new(x,.87f,-.20f),.11f);
            for(int i=0;i<3;i++)
                b.Egg(Ink.Steel,new(s*.36f,.65f+i*.067f,.075f),new(.04f,.027f,.37f));
            b.Rod(Ink.Chrome,new(s*.35f,.42f,.31f),new(s*.35f,.42f,-1.16f),.056f);
            b.Rod(Ink.Chrome,new(s*.38f,.33f,-.03f),new(s*.38f,.33f,-1.26f),.066f);
            b.Egg(Ink.Teal,new(s*.36f,.70f,-.82f),new(.29f,.37f,.76f));
            b.Egg(Ink.Edge,new(s*.405f,.83f,-.82f),new(.21f,.065f,.66f));
            b.Egg(Ink.Teal,new(s*.34f,1.26f,.67f),new(.49f,.34f,.42f),-10);
            b.Egg(Ink.Amber,new(s*.39f,1.11f,.88f),new(.13f,.11f,.1f));
            var grip=new Vector3(s*.48f,1.30f,.31f);
            b.Rod(Ink.Chrome,new(0,1.20f,.66f),new(s*.27f,1.29f,.52f),.031f);
            b.Rod(Ink.Steel,new(s*.27f,1.29f,.52f),grip,.036f);
            b.Rod(Ink.Chrome,grip,new(s*.53f,1.45f,.42f),.021f);
            b.Egg(Ink.Chrome,new(s*.54f,1.47f,.43f),new(.17f,.09f,.065f));
            // Bent legs and outstretched arms keep hands on grips and boots on forward pegs.
            var hip=new Vector3(s*.18f,1.04f,-.45f);
            var knee=new Vector3(s*.38f,.84f,-.03f);
            var ankle=new Vector3(s*.41f,.47f,.22f);
            b.Limb(Ink.Denim,hip,knee,.125f,.111f);
            b.Limb(Ink.Denim,knee,ankle,.107f,.072f);
            b.Egg(Ink.Boot,ankle+new Vector3(0,-.035f,.075f),new(.17f,.16f,.33f));
            b.Rod(Ink.Chrome,new(s*.25f,.42f,.27f),new(s*.49f,.42f,.27f),.027f);
            var shoulder=new Vector3(s*.23f,1.52f,-.27f);
            var elbow=new Vector3(s*.39f,1.365f,-.04f);
            b.Limb(Ink.Jacket,shoulder,elbow,.104f,.085f);
            b.Limb(Ink.Jacket,elbow,grip,.082f,.065f);
            b.Egg(Ink.Glove,grip,new(.13f,.11f,.145f));
        }
        b.Egg(Ink.Teal,new(0,1.28f,.77f),new(.83f,.43f,.46f),-10);
        b.Egg(Ink.Edge,new(0,1.47f,.79f),new(.69f,.073f,.145f));
        b.Egg(Ink.Glass,new(0,1.55f,.63f),new(.63f,.27f,.087f),-25);
        b.Egg(Ink.Chrome,new(0,1.245f,1.00f),new(.325f,.325f,.145f));
        b.Egg(Ink.Lamp,new(0,1.245f,1.07f),new(.253f,.253f,.062f));
        b.Egg(Ink.Red,new(0,.80f,-1.22f),new(.245f,.12f,.085f));
        b.Egg(Ink.Denim,new(0,1.07f,-.43f),new(.46f,.24f,.39f));
        b.Egg(Ink.Jacket,new(0,1.32f,-.37f),new(.54f,.64f,.37f),14);
        b.Egg(Ink.Steel,new(0,1.48f,-.173f),new(.31f,.09f,.04f));
        b.Egg(Ink.Helmet,new(0,1.79f,-.27f),new(.37f,.40f,.40f),-5);
        b.Egg(Ink.Visor,new(0,1.80f,-.091f),new(.335f,.136f,.083f),-5);
        b.Egg(Ink.Steel,new(0,1.84f,-.060f),new(.23f,.035f,.035f));
        mesh=b.Finish();
    }
    public void AddTo(Transform parent)
    {
        if(parent.Find("Cruiser and seated rider"))return;
        var go=new GameObject("Cruiser and seated rider",typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(parent,false);
        go.GetComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;
    }
    public void Dispose()
    {
        Object.Destroy(mesh);
        Object.Destroy(material);
        Object.Destroy(palette);
    }
    sealed class Builder
    {
        readonly int colorCount;
        readonly List<Vector3> points=new();
        readonly List<Vector2> uv=new();
        readonly List<int> triangles=new();
        public Builder(int count) => colorCount=count;
        void RingShape(Ink ink,Vector3 center,Quaternion rotation,float rx,float rz,(float y,float r)[] rings,int n)
        {
            int start=points.Count;
            var texel=new Vector2(((int)ink+.5f)/colorCount,.5f);
            foreach(var ring in rings)
                for(int j=0;j<n;j++)
                {
                    float a=j*Mathf.PI*2f/n;
                    points.Add(center+rotation*new Vector3(Mathf.Cos(a)*rx*ring.r,ring.y,Mathf.Sin(a)*rz*ring.r));uv.Add(texel);
                }
            for(int i=0;i<rings.Length-1;i++)
                for(int j=0;j<n;j++)
                {
                    int a=start+i*n+j,d=start+i*n+(j+1)%n;
                    triangles.Add(a);triangles.Add(a+n);triangles.Add(d+n);
                    triangles.Add(a);triangles.Add(d+n);triangles.Add(d);
                }
        }
        public void Egg(Ink ink,Vector3 c,Vector3 size,float tilt=0)
        {
            var rings=new (float,float)[7];
            for(int i=0;i<rings.Length;i++)
            {
                float a=Mathf.PI*(i/6f-.5f);
                rings[i]=(Mathf.Sin(a)*size.y*.5f,Mathf.Max(.002f,Mathf.Cos(a)));
            }
            RingShape(ink,c,Quaternion.Euler(tilt,0,0),size.x*.5f,size.z*.5f,rings,10);
        }
        public void Rod(Ink ink,Vector3 a,Vector3 b,float radius) => Limb(ink,a,b,radius,radius);
        public void Limb(Ink ink,Vector3 a,Vector3 b,float ra,float rb)
        {
            Vector3 dir=b-a;
            float h=dir.magnitude*.5f;
            RingShape(ink,(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,dir),1,1,
                new[]{(-h-.003f,.001f),(-h,ra*.79f),(-h*.75f,ra),(h*.75f,rb),(h,rb*.79f),(h+.003f,.001f)},8);
        }
        public void Wheel(float z,float y,float r,float width)
        {
            var c=new Vector3(0,y,z);
            float w=width*.5f;
            var rotation=Quaternion.Euler(0,0,-90);
            RingShape(Ink.Tire,c,rotation,r,r,new[]{(-w,.001f),(-w,.75f),(-w*.84f,.92f),(-w*.52f,1f),(w*.52f,1f),(w*.84f,.92f),(w,.75f),(w,.001f)},16);
            RingShape(Ink.Tread,c,rotation,r*1.004f,r*1.004f,new[]{(-w*.36f,1f),(w*.36f,1f)},16);
            for(int s=-1;s<=1;s+=2)
            {
                var middle=c+Vector3.right*(s*(w+.009f));
                Rod(Ink.Chrome,middle-Vector3.right*.008f,middle+Vector3.right*.008f,r*.66f);
                Rod(Ink.Steel,middle+Vector3.right*s*.01f,middle+Vector3.right*s*.018f,r*.51f);
                Rod(Ink.Chrome,middle+Vector3.right*s*.016f,middle+Vector3.right*s*.045f,r*.21f);
            }
        }
        public Mesh Finish()
        {
            var m=new Mesh { name="Chapter 2 heavy cruiser, rider and panniers" };
            m.SetVertices(points);m.SetUVs(0,uv);m.SetTriangles(triangles,0);
            m.RecalculateNormals();m.RecalculateBounds();
            return m;
        }
    }
}
