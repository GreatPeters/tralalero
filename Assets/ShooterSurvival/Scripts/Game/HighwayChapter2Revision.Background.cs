using System;
using System.Collections.Generic;
using IndianOceanAssets.ShooterSurvival;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class HighwayChapter2Revision
{
    readonly List<(MeshRenderer renderer, ShadowCastingMode mode)> backgroundCasters = new();
    readonly List<MeshRenderer> joinedWalls = new();
    readonly List<MeshFilter> wallChunks = new();
    readonly List<Material> instancingEnabledHere = new();

    // These shaders in this project compile instanced geometry passes. Only change the
    // shared flag on a material used more than once. Renderer tint blocks stay in place.
    void PrepareSharedInstancing(Transform city)
    {
        if (!SystemInfo.supportsInstancing) return;
        var seen = new HashSet<Material>();
        var renderers = new List<MeshRenderer>();
        var materials = new List<Material>();
        void Visit(Transform group)
        {
            if (!group) return;
            group.GetComponentsInChildren(true, renderers);
            foreach (var renderer in renderers)
            {
                renderer.GetSharedMaterials(materials);
                foreach (var material in materials)
                {
                    if (!material || material.enableInstancing || seen.Add(material)) continue;
                    var shader = material.shader;
                    if (!shader || !shader.isSupported) continue;
                    if (shader.name is "FlatKit/Stylized Surface" or "FlatKit/Stylized Surface With Outline"
                        or "Universal Render Pipeline/Lit" or "Tralalero/Highway/Look 5 Infrastructure")
                    {
                        material.enableInstancing = true;
                        instancingEnabledHere.Add(material);
                    }
                }
            }
        }
        foreach (var car in GetComponent<HighwayChapter2Controller>().Vehicles) if (car) Visit(car.transform);
        Visit(city); Visit(transform.Find("Roads")); Visit(root);
    }

    void RestoreSharedInstancing()
    {
        foreach (var material in instancingEnabledHere) if (material) material.enableInstancing = false;
        instancingEnabledHere.Clear();
    }

    internal void PrepareStaticBackground()
    {
        var city = transform.Find("HighwayChapter2_20260927/Korean city scenery");
        PrepareSharedInstancing(city);
        if (!city || wallChunks.Count != 0) return;
        var batches = new Dictionary<(int segment, Material material, int layer, uint mask, bool receive), List<MeshRenderer>>();
        foreach (Transform section in city)
        {
            bool wall = section.name.StartsWith("Sound wall ", StringComparison.Ordinal);
            // The scenery author numbers both shoulders at each successive 22 m station.
            int station=-1;
            if(wall && !int.TryParse(section.name.Substring(section.name.LastIndexOf('_')+1),out station))station=-1;
            if (!wall && !section.name.StartsWith("Apartment complex ", StringComparison.Ordinal)
                && !section.name.StartsWith("Roadside tree ", StringComparison.Ordinal)
                && !section.name.StartsWith("City skyline ", StringComparison.Ordinal)
                && section.name != "Toon apartment silhouettes 20" && section.name != "Landscape base") continue;
            foreach (var r in section.GetComponentsInChildren<MeshRenderer>(true))
            {
                DisableBackgroundCaster(r);
                if (!wall || station<0 || !r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff ||
                    r.isPartOfStaticBatch || r.HasPropertyBlock() || r.GetComponentInParent<LODGroup>() ||
                    r.lightmapIndex >= 0 && r.lightmapIndex < 65534 || r.sharedMaterials.Length != 1 ||
                    !r.sharedMaterial || r.sharedMaterial.shader.name != "Tralalero/Highway/Look 5 Infrastructure" ||
                    !r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                    !filter.sharedMesh.isReadable || filter.sharedMesh.subMeshCount != 1) continue;
                var key = (station / 9, r.sharedMaterial,
                    r.gameObject.layer, r.renderingLayerMask, r.receiveShadows);
                if (!batches.TryGetValue(key, out var batch)) batches.Add(key, batch = new List<MeshRenderer>());
                batch.Add(r);
            }
        }
        var originals = new Dictionary<Mesh, Mesh>();
        try
        {
            foreach (var batch in batches.Values)
                if (batch.Count > 1) BuildWallChunk(city, batch, originals);
        }
        finally { foreach (var copy in originals.Values) Destroy(copy); }
        var roads = transform.Find("Roads");
        if (roads) foreach (var r in roads.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.name;
            if (n.StartsWith("Main_",StringComparison.Ordinal) || n.StartsWith("Shoulder_",StringComparison.Ordinal) ||
                n.StartsWith("Opposing_Road_",StringComparison.Ordinal) || n.StartsWith("Opposite_",StringComparison.Ordinal) ||
                n.StartsWith("White_",StringComparison.Ordinal) || n.StartsWith("Yellow_",StringComparison.Ordinal) ||
                n.StartsWith("BranchPaint",StringComparison.Ordinal)) DisableBackgroundCaster(r);
        }
        var arrival = root ? root.Find("Rest area parking and wooded ridge") : null;
        if (arrival) foreach (Transform item in arrival)
            if ((item.name=="Wooded hill" || item.name=="Distant trunk" || item.name=="Tree crown" ||
                 item.name=="Parking apron" || item.name=="White parking divider" || item.name=="Bay end line")
                && item.TryGetComponent<MeshRenderer>(out var r)) DisableBackgroundCaster(r);
        var camera = Camera.main;
        if (camera && camera.gameObject.scene == gameObject.scene &&
            camera.TryGetComponent<NoryangjinCameraOcclusion>(out var occlusion)) occlusion.IndexHighwayRoads();
    }

    void BuildWallChunk(Transform city, List<MeshRenderer> sources, Dictionary<Mesh, Mesh> originals)
    {
        var first = sources[0];
        var chunk = new GameObject("Soundproof wall batch", typeof(MeshFilter), typeof(MeshRenderer));
        chunk.layer = first.gameObject.layer;
        chunk.transform.SetParent(city,false);
        chunk.transform.position = first.transform.position;
        var toChunk = chunk.transform.worldToLocalMatrix;
        var instances = new CombineInstance[sources.Count];
        int vertices=0;
        for (int i=0; i<sources.Count; i++)
        {
            var source = sources[i];
            var mesh = source.GetComponent<MeshFilter>().sharedMesh;
            if (!originals.TryGetValue(mesh, out var tagged))
            {
                tagged = Instantiate(mesh);
                var panel = new List<Vector3>(mesh.vertexCount);
                foreach (var v in mesh.vertices) panel.Add(new Vector3(v.y,v.z,1));
                tagged.SetUVs(3,panel);
                originals.Add(mesh,tagged);
            }
            instances[i] = new CombineInstance { mesh=tagged, transform=toChunk * source.localToWorldMatrix };
            vertices+=tagged.vertexCount;
        }
        var combined = new Mesh { name="Highway soundproof wall section" };
        if(vertices>65535)combined.indexFormat=IndexFormat.UInt32;
        combined.CombineMeshes(instances,true,true);
        if(combined.vertexCount==0 || combined.subMeshCount!=1 || combined.GetIndexCount(0)==0)
        {
            Destroy(combined); Destroy(chunk); return;
        }
        combined.UploadMeshData(true);
        var filter = chunk.GetComponent<MeshFilter>();
        filter.sharedMesh = combined;
        var renderer = chunk.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=first.sharedMaterial;
        renderer.renderingLayerMask=first.renderingLayerMask;
        renderer.receiveShadows=first.receiveShadows;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        wallChunks.Add(filter);
        foreach (var r in sources) { r.enabled=false; joinedWalls.Add(r); }
    }

    void DisableBackgroundCaster(MeshRenderer renderer)
    {
        if (renderer.shadowCastingMode==ShadowCastingMode.Off) return;
        backgroundCasters.Add((renderer,renderer.shadowCastingMode));
        renderer.shadowCastingMode=ShadowCastingMode.Off;
    }

    void RestoreStaticBackground()
    {
        foreach (var filter in wallChunks) if (filter)
        {
            filter.gameObject.SetActive(false);
            Destroy(filter.sharedMesh);
            Destroy(filter.gameObject);
        }
        wallChunks.Clear();
        foreach (var r in joinedWalls) if (r) r.enabled=true;
        joinedWalls.Clear();
        foreach (var entry in backgroundCasters) if (entry.renderer) entry.renderer.shadowCastingMode=entry.mode;
        backgroundCasters.Clear();
    }
}
