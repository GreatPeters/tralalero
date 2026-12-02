#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HighwayRevisionInstaller
{
    const string Folder="Assets/ShooterSurvival/Resources/HighwayRevision";
    const string Resource="Assets/ShooterSurvival/Resources/HighwayChapter2RevisionAssets.asset";
    [MenuItem("Tools/Highway/Install November feedback assets")]
    public static void Install()
    {
        System.IO.Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
        var a=AssetDatabase.LoadAssetAtPath<HighwayRevisionAssets>(Resource);
        if(!a){a=ScriptableObject.CreateInstance<HighwayRevisionAssets>();AssetDatabase.CreateAsset(a,Resource);}
        a.motorcycle=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShooterSurvival/Models/Chapters/Chapters45/DetailedVehicles20261003/DetailedDeliveryBike.prefab");
        a.bottle=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/polyperfect/Poly Universal Pack/Meshes/City/Props City/Garbage Props/SM_Bottle_City.fbx");
        a.balconyResident=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShooterSurvival/Prefabs/MeshyRestStop20260925/A01_dad.prefab");
        a.smoke=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath("e509867be4f82f246a95eca1ee5a2d61"));
        a.fire=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath("043176b6a68be2b43b073aaaa4782c7d"));
        if(!a.motorcycle||!a.bottle||!a.smoke||!a.fire)throw new InvalidOperationException("Missing explicit highway art source");
        a.outline=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/DangerOutline.mat");
        if(!a.outline){a.outline=new Material(Shader.Find("ShooterSurvival/HighwayDangerOutline"));AssetDatabase.CreateAsset(a.outline,Folder+"/DangerOutline.mat");}
        var scene=SceneManager.GetSceneByName("HighWay");bool opened=!scene.isLoaded;
        var active=SceneManager.GetActiveScene();
        if(opened)scene=EditorSceneManager.OpenScene("Assets/ShooterSurvival/Scenes/Tools/HighWay.unity",OpenSceneMode.Additive);
        try
        {
            var route=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<HighwayRoute>(true)).Single();
            route.Sample(1790,false,out var p,out var f);var r=Vector3.Cross(Vector3.up,f);
            float lane=HighwayChapter2Data.Lane(HighwayChapter2Data.Value("workLane"));p+=r*lane;
            var names=new List<string>();var cuts=new List<Mesh>();
            foreach(var filter in route.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh||!filter.GetComponent<Renderer>()||!filter.GetComponent<Renderer>().bounds.Intersects(new Bounds(p,new Vector3(35,2,35))))continue;
                string path=AnimationUtility.CalculateTransformPath(filter.transform,route.transform);
                if(!path.Contains("Road"))continue;
                var mesh=Cut(filter,filter.sharedMesh,p,r,f,HighwayChapter2Revision.WorkHalfWidth,HighwayChapter2Revision.WorkHalfLength);if(!mesh)continue;
                string assetPath=Folder+"/ExcavationCut"+cuts.Count+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if(existing){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;}
                else AssetDatabase.CreateAsset(mesh,assetPath);
                names.Add(path);cuts.Add(mesh);
            }
            if(cuts.Count==0)throw new InvalidOperationException("No road surface was cut for the cone excavation");
            HighwayTunnelWorks.Bake(route,names,cuts);
            a.cutPaths=names.ToArray();a.cutMeshes=cuts.ToArray();EditorUtility.SetDirty(a);AssetDatabase.SaveAssets();
            Debug.Log("Highway feedback asset install: "+cuts.Count+" cut road meshes; explicit bike, bottle, smoke, fire and outline references ready.");
        }
        finally{if(opened)EditorSceneManager.CloseScene(scene,true);if(active.IsValid())SceneManager.SetActiveScene(active);}
    }
    struct V{public Vector3 p,n;public Vector2 uv;public V Mix(V b,float t)=>new V{p=Vector3.Lerp(p,b.p,t),n=Vector3.Lerp(n,b.n,t).normalized,uv=Vector2.Lerp(uv,b.uv,t)};}
    internal static Mesh Cut(MeshFilter filter,Mesh source,Vector3 origin,Vector3 right,Vector3 forward,float halfWidth,float halfLength)
    {
        var positions=source.vertices;var normals=source.normals;var uv=source.uv;
        var verts=new List<Vector3>();var ns=new List<Vector3>();var tex=new List<Vector2>();var sub=new List<int[]>();bool changed=false;
        Func<V,float>[] edges={v=>Vector3.Dot(filter.transform.TransformPoint(v.p)-origin,right)+halfWidth,v=>halfWidth-Vector3.Dot(filter.transform.TransformPoint(v.p)-origin,right),v=>Vector3.Dot(filter.transform.TransformPoint(v.p)-origin,forward)+halfLength,v=>halfLength-Vector3.Dot(filter.transform.TransformPoint(v.p)-origin,forward)};
        V Vertex(int i)=>new V{p=positions[i],n=normals.Length==positions.Length?normals[i]:Vector3.up,uv=uv.Length==positions.Length?uv[i]:Vector2.zero};
        void Emit(List<V> poly,List<int> indices){for(int i=1;i+1<poly.Count;i++)foreach(var v in new[]{poly[0],poly[i],poly[i+1]}){indices.Add(verts.Count);verts.Add(v.p);ns.Add(v.n);tex.Add(v.uv);}}
        for(int s=0;s<source.subMeshCount;s++)
        {
            var triangles=source.GetTriangles(s);var indices=new List<int>();
            for(int t=0;t<triangles.Length;t+=3)
            {
                var poly=new List<V>{Vertex(triangles[t]),Vertex(triangles[t+1]),Vertex(triangles[t+2])};
                if(poly.Any(v=>Mathf.Abs(filter.transform.TransformPoint(v.p).y-origin.y)>1f)){Emit(poly,indices);continue;}
                // If the polygon does not intersect the rectangle, preserve it verbatim.
                var inside=poly;foreach(var e in edges)inside=Clip(inside,e,true);
                if(inside.Count<3){Emit(poly,indices);continue;}
                changed=true;var remainder=poly;
                foreach(var e in edges){Emit(Clip(remainder,e,false),indices);remainder=Clip(remainder,e,true);}
            }
            sub.Add(indices.ToArray());
        }
        if(!changed)return null;
        var result=new Mesh{name=source.name+" cone excavation",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        result.SetVertices(verts);result.SetNormals(ns);result.SetUVs(0,tex);result.subMeshCount=sub.Count;
        for(int s=0;s<sub.Count;s++)result.SetTriangles(sub[s],s);result.RecalculateBounds();return result;
    }
    static List<V> Clip(List<V> input,Func<V,float> edge,bool inside)
    {
        var output=new List<V>();if(input.Count==0)return output;
        V previous=input[input.Count-1];float last=edge(previous);bool was=inside?last>=0:last<=0;
        foreach(var current in input){float value=edge(current);bool now=inside?value>=0:value<=0;if(now!=was)output.Add(previous.Mix(current,last/(last-value)));if(now)output.Add(current);previous=current;last=value;was=now;}return output;
    }
}
#endif
