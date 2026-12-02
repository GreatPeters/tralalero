using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Both worksites sit on the straight common carriageway. Cut through the saved road,
// its paint and the landscape underneath offline. The player loads the finished meshes.
public static class HighwayTunnelWorks
{
    const string Folder="Assets/ShooterSurvival/Resources/HighwayRevision/TunnelWorks";
    [MenuItem("Tools/Highway/Rebuild tunnel excavations")]
    public static void Rebuild()
    {
        var scene=EditorSceneManager.OpenPreviewScene(HighwaySceneBuilder.ScenePath);
        try
        {
            var route=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<HighwayRoute>(true)).Single();
            var asset=Resources.Load<HighwayRevisionAssets>("HighwayChapter2RevisionAssets");
            var names=new List<string>();var cuts=new List<Mesh>();
            for(int i=0;i<asset.cutPaths.Length;i++)
                if(!AssetDatabase.GetAssetPath(asset.cutMeshes[i]).StartsWith(Folder+"/",StringComparison.Ordinal))
                {names.Add(asset.cutPaths[i]);cuts.Add(asset.cutMeshes[i]);}
            Bake(route,names,cuts);
            asset.cutPaths=names.ToArray();asset.cutMeshes=cuts.ToArray();
            EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();
        }
        finally{EditorSceneManager.ClosePreviewScene(scene);}
    }

    internal static void Bake(HighwayRoute route,List<string> paths,List<Mesh> cuts)
    {
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/ShooterSurvival/Resources/HighwayRevision","TunnelWorks");
        var openings=new[]{
            ("Portal excavation",HighwayChapter2Revision.PortalPitFrom,HighwayChapter2Revision.PortalPitTo),
            ("Bore excavation",HighwayChapter2Revision.TunnelFrom,HighwayChapter2Revision.TunnelCollapse)};
        float width=HighwayChapter2Data.Value("laneWidth");
        foreach(var (title,from,to) in openings)
            SaveMesh(new PitBuilder().Build(title,width,to-from),title);
        if(!AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Excavation.mat"))
            AssetDatabase.CreateAsset(new Material(Shader.Find("ShooterSurvival/Mobile Prop Vertex")),Folder+"/Excavation.mat");
        var road=route.transform.Find("Roads");
        var ground=route.transform.Find("HighwayChapter2_20260927/Korean city scenery/Landscape base");
        foreach(var filter in road.GetComponentsInChildren<MeshFilter>(true).Concat(new[]{ground.GetComponent<MeshFilter>()}))
        {
            var source=filter.sharedMesh;
            var clipped=source;
            foreach(var (_,from,to) in openings)
            {
                route.Sample((from+to)*.5f,false,out var center,out var forward);
                var right=Vector3.Cross(Vector3.up,forward);
                center-=right*width;
                var bounds=new Bounds(center,new Vector3(width+.04f,2f,to-from+.04f));
                if(!filter.GetComponent<Renderer>().bounds.Intersects(bounds))continue;
                var next=HighwayRevisionInstaller.Cut(filter,clipped,center,right,forward,width*.5f,(to-from)*.5f);
                if(!next)continue;
                if(clipped!=source)UnityEngine.Object.DestroyImmediate(clipped);
                clipped=next;
            }
            if(clipped==source)continue;
            string path=AnimationUtility.CalculateTransformPath(filter.transform,route.transform);
            paths.Add(path);cuts.Add(SaveMesh(clipped,path.Replace('/','_')));
        }
    }

    static Mesh SaveMesh(Mesh mesh,string name)
    {
        mesh.name=name;
        string path=Folder+"/"+name+".asset";
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!existing){AssetDatabase.CreateAsset(mesh,path);return mesh;}
        // Rebuild the resident GPU buffers too. CopySerialized alone can leave the
        // previous index buffer bound after an in-editor bake with different topology.
        existing.Clear(false);existing.indexFormat=mesh.indexFormat;
        existing.vertices=mesh.vertices;existing.normals=mesh.normals;
        if(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color))existing.colors32=mesh.colors32;
        if(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))existing.uv=mesh.uv;
        existing.subMeshCount=mesh.subMeshCount;
        for(int i=0;i<mesh.subMeshCount;i++)existing.SetTriangles(mesh.GetTriangles(i),i,false);
        existing.bounds=mesh.bounds;existing.UploadMeshData(false);
        UnityEngine.Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);return existing;
    }

    sealed class PitBuilder
    {
        readonly List<Vector3> points=new();
        readonly List<Color32> colors=new();
        readonly List<int> solid=new(), lamps=new();
        readonly System.Random random=new(1931);
        static Color32 Rgb(uint rgb)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        float Noise(float range)=>(float)(random.NextDouble()*2-1)*range;
        static readonly Color32 Asphalt=Rgb(0x42444A), Black=Rgb(0x211F21), Yellow=Rgb(0xFFCB22),
            Concrete=Rgb(0xADA397), White=Rgb(0xFFF0D9), Red=Rgb(0xCB3326), Orange=Rgb(0xFF5C13),
            Steel=Rgb(0x835641), Iron=Rgb(0x535D63);
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 tint,bool light=false)
        {
            int i=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            for(int j=0;j<4;j++)colors.Add(tint);
            var faces=light?lamps:solid;
            faces.Add(i);faces.Add(i+1);faces.Add(i+2);faces.Add(i);faces.Add(i+2);faces.Add(i+3);
        }
        // Clockwise looking down, starting at the near-left corner.
        static Vector3[] Ring(float x,float y,float z,float w,float length)=>new Vector3[]{
            new(x-w/2,y,z-length/2),new(x-w/2,y,z+length/2),new(x+w/2,y,z+length/2),new(x+w/2,y,z-length/2)};
        void Block(Vector3 center,Vector3 size,Color32 color,float topWidth=1)
        {
            var low=Ring(center.x,center.y-size.y/2,center.z,size.x,size.z);
            var high=Ring(center.x,center.y+size.y/2,center.z,size.x*topWidth,size.z);
            for(int i=0;i<4;i++){int j=(i+1)%4;Quad(low[i],low[j],high[j],high[i],color);}
            Quad(high[0],high[1],high[2],high[3],color);
        }
        void Tube(Vector3 from,Vector3 to,float a,float b,Color32 color,int sides,bool light=false)
        {
            var axis=(to-from).normalized;
            var side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
            var across=Vector3.Cross(axis,side);
            Vector3 Arm(int i)=>side*Mathf.Cos(i*2*Mathf.PI/sides)+across*Mathf.Sin(i*2*Mathf.PI/sides);
            for(int i=0;i<sides;i++)
            {
                var r=Arm(i);var s=Arm(i+1);
                Quad(from+r*a,from+s*a,to+s*b,to+r*b,color,light);
                if(b>0)
                {
                    int k=points.Count;points.Add(to);points.Add(to+r*b);points.Add(to+s*b);
                    colors.Add(color);colors.Add(color);colors.Add(color);
                    var cap=light?lamps:solid;cap.Add(k);cap.Add(k+1);cap.Add(k+2);
                }
            }
        }
        void Cone(float x,float z)
        {
            const float y=.17f;
            Block(new(x,y+.035f,z),new(.52f,.07f,.52f),Black);
            Vector3 At(float h)=>new(x,y+.07f+h,z);
            Tube(At(0),At(.28f),.22f,.145f,Orange,12);
            Tube(At(.28f),At(.42f),.145f,.104f,White,12);
            Tube(At(.42f),At(.66f),.104f,.035f,Orange,12);
        }
        void Barrier(float z)
        {
            const float x=-.36f, y=.17f, l=2.2f;
            Block(new(x,y+.10f,z),new(.62f,.2f,l),Concrete);
            Block(new(x,y+.34f,z),new(.62f,.28f,l),Concrete,.50f);
            Block(new(x,y+.67f,z),new(.31f,.38f,l),Concrete);
            // Two mirrored diagonals form each right-pointing red chevron on the approach face.
            float face=x+.16f;
            for(int i=0;i<8;i++)
            {
                float p=z-.99f+i*.235f;
                Quad(new(face,.68f,p),new(face,.99f,p+.13f),new(face,.99f,p+.365f),new(face,.68f,p+.235f),i%2==0?Red:White);
            }
            float front=z-l/2-.005f;
            Quad(new(x-.14f,.66f,front),new(x-.14f,.99f,front),new(x+.14f,.99f,front),new(x+.14f,.66f,front),White);
            float ink=front-.003f;
            Quad(new(x-.12f,.99f,ink),new(x+.015f,.99f,ink),new(x+.14f,.825f,ink),new(x,.825f,ink),Red);
            Quad(new(x,.825f,ink),new(x+.14f,.825f,ink),new(x+.015f,.66f,ink),new(x-.12f,.66f,ink),Red);
            Block(new(x,1.11f,z),new(.22f,.17f,.22f),Black);
            Tube(new(x,1.19f,z),new(x,1.39f,z),.12f,.095f,Yellow,12,true);
            Tube(new(x,1.365f,z),new(x,1.39f,z),.105f,.095f,Orange,12);
        }
        internal Mesh Build(string title,float w,float length)
        {
            float depth=HighwayChapter2Revision.TunnelPitDepth;
            int steps=Mathf.CeilToInt(length/.85f);
            var strata=new[]{Rgb(0x535359),Rgb(0x79634F),Rgb(0x9D7855),Rgb(0x514338),Rgb(0x705746),Rgb(0x3C3535)};
            // A shared, irregular cross-section at each station keeps every layer watertight.
            Vector3[,] Section(float z)
            {
                var p=new Vector3[2,7];
                for(int side=0;side<2;side++)
                for(int j=0;j<7;j++)
                {
                    float lip=side==0?.35f:.70f;
                    float inset=j==0?lip+Noise(.12f):lip+j*.062f+Noise(.12f);
                    float y=j==0?.145f:j==6?-depth:-depth*(j-.5f)/5.5f+Noise(.11f);
                    p[side,j]=new(side==0?-w+inset:-inset,y,z);
                }
                return p;
            }
            var prev=Section(0);
            void Cap(Vector3[,] p,bool front)
            {
                float z=p[0,0].z;
                // Seal even the corners underneath the fractured longitudinal lips.
                float dir=front?1f:-1f;
                float back=z-dir*.01f;
                if(front)Quad(new(-w,.15f,back),new(-w,-depth,back),new(0,-depth,back),new(0,.15f,back),Asphalt);
                else Quad(new(0,.15f,back),new(0,-depth,back),new(-w,-depth,back),new(-w,.15f,back),Asphalt);
                // The portal shoulder starts on bare road, 15 cm below the interior overlay.
                if(front)Quad(new(-w,-.12f,z),new(-w,.15f,z),new(0,.15f,z),new(0,-.12f,z),Asphalt);
                else Quad(new(0,-.12f,z),new(0,.15f,z),new(-w,.15f,z),new(-w,-.12f,z),Asphalt);
                for(int i=0;i<10;i++)
                {
                    float left=-w+w*i/10,right=-w+w*(i+1)/10;
                    var a=new Vector3(left,.158f,z);var b=new Vector3(right,.158f,z);
                    var c=new Vector3(right-.03f,.125f,z+dir*(.18f+Noise(.12f)));
                    var d=new Vector3(left+.02f,.13f,z+dir*(.20f+Noise(.14f)));
                    if(front)Quad(a,d,c,b,Asphalt);else Quad(a,b,c,d,Asphalt);
                    if(front)Quad(d,d-Vector3.up*.19f,c-Vector3.up*.19f,c,Black);
                    else Quad(c,c-Vector3.up*.19f,d-Vector3.up*.19f,d,Black);
                }
                for(int j=0;j<6;j++)
                {
                    if(front)Quad(p[0,j],p[0,j+1],p[1,j+1],p[1,j],strata[j]);
                    else Quad(p[1,j],p[1,j+1],p[0,j+1],p[0,j],strata[j]);
                }
            }
            Cap(prev,true);
            for(int k=1;k<=steps;k++)
            {
                var next=Section(length*k/steps);
                for(int side=0;side<2;side++)
                {
                    var a=side==0?prev:next;var b=side==0?next:prev;
                    float outer=side==0?-w:0;
                    Quad(new(outer,.15f,a[side,0].z),new(outer,.15f,b[side,0].z),b[side,0],a[side,0],Asphalt);
                    Quad(new(outer,-.12f,a[side,0].z),new(outer,-.12f,b[side,0].z),
                        new(outer,.15f,b[side,0].z),new(outer,.15f,a[side,0].z),Asphalt);
                    for(int j=0;j<6;j++)Quad(a[side,j],b[side,j],b[side,j+1],a[side,j+1],
                        Color.Lerp(strata[j],Black,.09f+Noise(.07f)));
                    // Broken aggregate protrudes through the strata. Model shallow angular
                    // facets so the walls retain coarse texture even in the tunnel shadow.
                    for(int chip=0;chip<10;chip++)
                    {
                        int layer=1+chip%5;
                        float along=.5f+Noise(.43f), down=.5f+Noise(.38f);
                        var top=Vector3.Lerp(a[side,layer],b[side,layer],along);
                        var low=Vector3.Lerp(a[side,layer+1],b[side,layer+1],along);
                        var point=Vector3.Lerp(top,low,down)+Vector3.right*(side==0?.055f:-.055f);
                        float size=.035f+Mathf.Abs(Noise(.09f));
                        var u=point-Vector3.forward*size;var v=point+Vector3.forward*size;
                        var ridge=point+Vector3.right*(side==0?.035f:-.035f);
                        var tint=Color.Lerp(strata[layer],Concrete,.12f+Mathf.Abs(Noise(.26f)));
                        Quad(side==0?u:v,ridge+Vector3.up*.045f,side==0?v:u,point-Vector3.up*.03f,tint);
                    }
                }
                Quad(prev[0,6],next[0,6],next[1,6],prev[1,6],Rgb(0x413B3B));
                float z=(prev[0,0].z+next[0,0].z)/2;
                for(int j=0;j<4;j++)
                {
                    float x=-w/2+Noise(w*.28f), h=.09f+Mathf.Abs(Noise(.20f));
                    Tube(new(x,-depth-.02f,z+Noise(.26f)),new(x+Noise(.13f),-depth+h,z),h*1.4f,h*.48f,
                        Color.Lerp(Rgb(0x504B4D),Concrete,.18f+Noise(.15f)),5);
                }
                prev=next;
            }
            Cap(prev,false);
            for(float z=1.2f;z<length-1.7f;z+=4.4f)
            {
                Barrier(z);Cone(-.30f,z+1.65f);
                float end=Mathf.Min(z+4.25f,length-.25f);
                Tube(new(-w*.60f,-depth+.28f,z),new(-w*.60f,-depth+.31f,end),.20f,.20f,Iron,12);
                for(int i=0;i<3;i++)
                    Tube(new(-w+.85f,-depth+.30f,z+i*.45f),new(-w*.38f,-depth+.43f,z+.62f+i*.45f),.043f,.043f,Steel,6);
            }
            // Continuous black/yellow lip ends exactly on the fatal divider, with no overhang into the running lane.
            for(float z=0;z<length;z+=.66f)
            {
                float end=Mathf.Min(z+.66f,length);
                Quad(new(-.30f,.157f,z),new(-.30f,.157f,end),new(0,.157f,end),new(0,.157f,z),Black);
                if(z+.63f<=length)Quad(new(-.30f,.16f,z),new(-.30f,.16f,z+.33f),new(0,.16f,z+.63f),new(0,.16f,z+.30f),Yellow);
            }
            var mesh=new Mesh{name=title};
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.subMeshCount=2;
            mesh.SetTriangles(solid,0);mesh.SetTriangles(lamps,1);mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }
    }
}
