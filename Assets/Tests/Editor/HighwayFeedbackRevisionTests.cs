using NUnit.Framework;
using UnityEngine;

public sealed class HighwayFeedbackRevisionTests
{
    [TestCase("Highway/FireCar/DamagedCompact")]
    [TestCase("Highway/MeshyBalcony/balcony_facade")]
    public void HighwayPropShipsWithItsRemappedStaticMesh(string path)
        => VerifyMeshyVehicle(path, path+"_Body", path.EndsWith("balcony_facade") ? 1024 : 512);

    [TestCase("Highway/MeshyCruiser/CruiserRider")]
    [TestCase("Highway/Nov28/cruiser")]
    public void SupersededMotorcycleIsOutsideResources(string path)
    {
        Assert.That(Resources.Load<GameObject>(path), Is.Null);
        var archive = "Assets/ShooterSurvival/UnusedResourcesArchive/" + path + ".fbx";
        Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(archive), Is.Not.Null);
    }

    [TestCase("HarleyAjusshiA")]
    [TestCase("HarleyAjusshiB")]
    [TestCase("HarleyAjusshiC")]
    public void HarleyShipsWithItsRemappedStaticMesh(string asset)
    {
        string path = "Highway/MeshyCruiser/" + asset;
        VerifyMeshyVehicle(path, path);
        var model = Resources.Load<GameObject>(path);
        var importer = (UnityEditor.ModelImporter)UnityEditor.AssetImporter.GetAtPath(UnityEditor.AssetDatabase.GetAssetPath(model));
        Assert.That(importer.animationType, Is.EqualTo(UnityEditor.ModelImporterAnimationType.None));
        Assert.That(model.GetComponentsInChildren<Collider>(true), Is.Empty);
    }

    static void VerifyMeshyVehicle(string path, string materialPath, int atlasSize = 512)
    {
        var model=Resources.Load<GameObject>(path);
        var atlas=Resources.Load<Texture2D>(path+"_albedo");
        var finish=Resources.Load<Material>(materialPath);
        Assert.That(model && finish && atlas,Is.True);
        Assert.That(finish.shader.name,Is.EqualTo("Universal Render Pipeline/Lit"));
        Assert.That(model.GetComponentsInChildren<MeshRenderer>(true),Is.Not.Empty);
        Assert.That(finish.mainTexture,Is.EqualTo(atlas));
        foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            foreach(var slot in renderer.sharedMaterials)Assert.That(slot,Is.EqualTo(finish));
        var fbxPath=UnityEditor.AssetDatabase.GetAssetPath(model);
        var meshImporter=(UnityEditor.ModelImporter)UnityEditor.AssetImporter.GetAtPath(fbxPath);
        Assert.That(meshImporter.meshCompression, Is.EqualTo(UnityEditor.ModelImporterMeshCompression.Medium));
        Assert.That(meshImporter.importTangents, Is.EqualTo(UnityEditor.ModelImporterTangents.None));
        Assert.That(meshImporter.importAnimation || meshImporter.importLights || meshImporter.importCameras ||
            meshImporter.importBlendShapes || meshImporter.importVisibility || meshImporter.isReadable, Is.False);
        Assert.That(UnityEditor.AssetDatabase.GetDependencies(fbxPath), Does.Contain(UnityEditor.AssetDatabase.GetAssetPath(atlas)));
        var importer=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(UnityEditor.AssetDatabase.GetAssetPath(atlas));
        var android=importer.GetPlatformTextureSettings("Android");
        Assert.That(importer.sRGBTexture && importer.mipmapEnabled,Is.True);
        Assert.That(android.overridden,Is.True);
        Assert.That(android.maxTextureSize,Is.EqualTo(atlasSize));
        Assert.That(android.format,Is.EqualTo(UnityEditor.TextureImporterFormat.ASTC_6x6));
        Assert.That(android.compressionQuality,Is.EqualTo(50));
    }

    [Test] public void HingeMeshesPartitionTheOriginalCompactExterior()
    {
        const string path="Highway/FireCar/DamagedCompact";
        double ExteriorArea(Mesh mesh)
        {
            var vertices=mesh.vertices;var faces=mesh.GetTriangles(0);double area=0;
            for(int i=0;i<faces.Length;i+=3)
                area+=Vector3.Cross(vertices[faces[i+1]]-vertices[faces[i]],vertices[faces[i+2]]-vertices[faces[i]]).magnitude*.5;
            return area;
        }
        var original=Resources.Load<GameObject>(path).GetComponentInChildren<MeshFilter>().sharedMesh;
        double total=ExteriorArea(original),partition=ExteriorArea(Resources.Load<Mesh>(path+"_Shell"));
        foreach(string suffix in new[]{"_LeftDoor","_RightDoor"})
        {
            var door=Resources.Load<Mesh>(path+suffix);
            Assert.That(door.subMeshCount,Is.EqualTo(2));
            double area=ExteriorArea(door);
            Assert.That(area,Is.GreaterThan(total*.01));
            partition+=area;
        }
        Assert.That(partition,Is.EqualTo(total).Within(total*.0001));
    }

    [Test] public void HighwayTrafficLanesUseOneTwoAndFiveTimesAuthoredHealth()
    {
        for(int row=0;row<30;row++)
        {
            Assert.That(HighwayChapter2Revision.HealthVariation(row,0),Is.EqualTo(1f));
            Assert.That(HighwayChapter2Revision.HealthVariation(row,1),Is.EqualTo(2f));
            Assert.That(HighwayChapter2Revision.HealthVariation(row,2),Is.EqualTo(5f));
        }
    }
    [Test] public void TunnelAndRainHaveDistinctFixedChallengeSettings()
    {
        Assert.That(HighwayChapter2Revision.TunnelCollapse,Is.LessThan(HighwayChapter2Revision.ChoiceAt));
        Assert.That(HighwayChapter2Revision.RubbleSeconds,Is.EqualTo(15));
        Assert.That(HighwayChapter2Revision.RubbleHealth,Is.EqualTo(15000));
        Assert.That(HighwayChapter2Revision.RainSeconds,Is.EqualTo(15));
        Assert.That(ChapterUpgradeService.HighwayBossPercentPerLevel,Is.EqualTo(25));
        Assert.That(WaterDeerCrossing.HighwayJumpLane(-1,1,4.3f),Is.EqualTo(-4.3f));
        Assert.That(WaterDeerCrossing.HighwayJumpLane(1,1,4.3f),Is.EqualTo(4.3f));
    }
    [Test] public void FirstLogClearsBeforeThePortalExcavation()
    {
        float reveal=HighwayChapter2Data.Value("logStart");
        Assert.That(reveal,Is.EqualTo(58f));
        Assert.That(reveal,Is.GreaterThan(HighwayChapter2Revision.FireAt+2.6f));
        float end=reveal+HighwayChapter2Data.Value("runSpeed")*
            (HighwayChapter2Data.Value("logReleaseSeconds")+HighwayChapter2Data.Value("logSeconds"));
        Assert.That(end,Is.LessThan(HighwayChapter2Revision.PortalPitFrom));
    }
    [Test] public void JamChoicePrecedesSecondLogAndKeepsPhysicalFork()
    {
        Assert.That(HighwayChapter2Revision.ChoiceAt,Is.LessThan(HighwayChapter2Revision.SecondLogAt));
        Assert.That(HighwayChapter2Data.Value("forkAt"),Is.EqualTo(468));
        float release=HighwayChapter2Revision.SecondLogAt+HighwayChapter2Data.Value("runSpeed")*HighwayChapter2Data.Value("logReleaseSeconds");
        Assert.That(release/2340f,Is.InRange(.15f,.17f));
    }
    [Test] public void BranchOnlyHazardsReserveOnlyTheSelectedRoad()
    {
        Assert.That(HighwayChapter2Revision.Reserved(390,0),Is.True);
        Assert.That(HighwayChapter2Revision.Reserved(390,1),Is.False);
        foreach(float d in new[]{570f,770f,910f})
        {
            Assert.That(HighwayChapter2Revision.Reserved(d,1),Is.True);
            Assert.That(HighwayChapter2Revision.Reserved(d,0),Is.False);
        }
        Assert.That(HighwayChapter2Revision.Reserved(1325,0),Is.True);
        Assert.That(HighwayChapter2Revision.Reserved(1325,1),Is.True);
    }
    [Test] public void BottleSafeLaneNeverRequiresTwoLaneSwitchAndFinalImpactStaysInWindow()
    {
        Assert.That(HighwayChapter2Revision.BottleSafeLane(0),Is.EqualTo(1));
        for(int wave=1;wave<4;wave++)
            Assert.That(Mathf.Abs(HighwayChapter2Revision.BottleSafeLane(wave)-HighwayChapter2Revision.BottleSafeLane(wave-1)),Is.EqualTo(1));
        float impact=HighwayChapter2Revision.BottleFrom+60+HighwayChapter2Data.Value("runSpeed")*HighwayChapter2Revision.BottleFlightSeconds;
        Assert.That(impact/2340f,Is.InRange(.55f,.60f));
        Assert.That(HighwayChapter2Revision.BottleFlightSeconds/2f,Is.GreaterThan(1f));
    }
    [Test] public void FireBodyAndFlameAreReachableInDistinctRealLanes()
    {
        float right=HighwayChapter2Data.Value("laneWidth");
        float body=HighwayChapter2Revision.FireBodyLane;
        Assert.That(HighwayChapter2Revision.FireHitsBody(body),Is.True);
        Assert.That(HighwayChapter2Revision.FireHitsFlame(body),Is.False);
        Assert.That(HighwayChapter2Revision.FireHitsBody(0),Is.False);
        Assert.That(HighwayChapter2Revision.FireHitsFlame(0),Is.True);
        Assert.That(HighwayChapter2Revision.FireHitsFlame(right),Is.True);
        Assert.That(HighwayChapter2Revision.FireHitsBody(right),Is.False);
        Assert.That(HighwayChapter2Revision.FireHitsFlame(-2.2f),Is.False);
        Assert.That(HighwayChapter2Revision.FireHitsBody(-2.2f),Is.False);
        Assert.That(HighwayChapter2Revision.FireHitsFlame(-right),Is.False);
        Assert.That(HighwayChapter2Revision.FireHitsBody(-right),Is.False);
    }
    [Test] public void ExplicitBuildAssetsAndTwoRoadCutsArePresent()
    {
        var a=Resources.Load<HighwayRevisionAssets>("HighwayChapter2RevisionAssets");Assert.That(a,Is.Not.Null);
        Assert.That(a.motorcycle&&a.bottle&&a.smoke&&a.fire&&a.outline,Is.True);
        Assert.That(a.cutMeshes.Length,Is.EqualTo(a.cutPaths.Length));Assert.That(a.cutMeshes.Length,Is.GreaterThan(0));
        foreach(var m in a.cutMeshes)Assert.That(m.vertexCount,Is.GreaterThan(3));
        Assert.That(a.outline.shader.name,Is.EqualTo("ShooterSurvival/HighwayDangerOutline"));
    }
    [TestCase(1f)] [TestCase(2f)] public void FixedFlightHitsUnchangedLaneButAllowsLateralDodge(float clockScale)
    {
        Vector3 from=new Vector3(-12,.25f,40),player=Vector3.zero,velocity=Vector3.forward*7.8f;
        Vector3 flight=HighwayRevisionMover.InterceptVelocity(from,player,velocity,34);
        bool contact=false;Vector3 prior=from;
        for(float time=.01f*clockScale;time<3;time+=.01f*clockScale)
        {var delta=from+flight*time-velocity*time;contact|=HighwayOncomingTraffic.SweptContactSameDeck(prior,delta,1.45f);prior=delta;}
        Assert.That(contact,Is.True);
        // After release, running to the right lane never changes the flight vector.
        prior=from;bool dodgedContact=false;
        for(float time=.01f*clockScale;time<3;time+=.01f*clockScale)
        {var delta=from+flight*time-velocity*time-Vector3.right*Mathf.Min(4.4f,time*6);dodgedContact|=HighwayOncomingTraffic.SweptContactSameDeck(prior,delta,1.45f);prior=delta;}
        Assert.That(dodgedContact,Is.False);
    }
    [Test] public void ColliderFitUsesCargoLocalAxesNotWorldAabb()
    {
        var root=new GameObject("rotated cargo");var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.transform.SetParent(root.transform,false);
        cube.transform.localScale=new Vector3(4,2,18);root.transform.rotation=Quaternion.Euler(0,65,0);
        try{var b=HighwayChapter2Revision.LocalVisualBounds(cube.transform,root.transform);Assert.That(b.size.x,Is.EqualTo(4).Within(.001));Assert.That(b.size.z,Is.EqualTo(18).Within(.001));}
        finally{Object.DestroyImmediate(root);}
    }
    [Test] public void StraightShotIntersectsThePredictedLaneOnABend()
    {
        var go=new GameObject("curved runway");
        try
        {
            var route=go.AddComponent<HighwayRoute>();route.length=126;
            route.centers=new[]{new Vector3(0,0,0),new Vector3(0,0,25),new Vector3(4,0,47),new Vector3(24,0,55),new Vector3(45,0,60),new Vector3(65,0,60)};
            var from=new Vector3(57,1,59);const float lateral=2.2f, start=38, forwardSpeed=7.8f, carSpeed=34f;
            var vector=HighwayRevisionMover.RouteInterceptVelocity(route,from,start,false,lateral,forwardSpeed,carSpeed,out float t,out var impact,out _);
            route.Sample(start+forwardSpeed*t,false,out var floor,out var tangent);
            var inLane=floor+Vector3.Cross(Vector3.up,tangent)*lateral+Vector3.up*.37f;
            Assert.That(vector.magnitude,Is.EqualTo(carSpeed).Within(.001f));
            Assert.That(Vector3.Distance(impact,inLane),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(from+vector*t,inLane),Is.LessThan(.04f));
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void MiddleBottleWavesStaggerOppositeSidesWithoutChangingSafeLane()
    {
        Assert.That(HighwayChapter2Revision.BottleOffset(1,1),Is.Zero);
        Assert.That(HighwayChapter2Revision.BottleOffset(1,2),Is.EqualTo(.32f));
        Assert.That(HighwayChapter2Revision.BottleSafeLane(1),Is.Zero);
        Assert.That(HighwayChapter2Revision.BottleOffset(2,0),Is.EqualTo(.32f));
        Assert.That(HighwayChapter2Revision.BottleOffset(2,2),Is.Zero);
        Assert.That(HighwayChapter2Revision.BottleSafeLane(2),Is.EqualTo(1));
        Assert.That(HighwayChapter2Revision.BottleOffset(0,2),Is.Zero);
        Assert.That(HighwayChapter2Revision.BottleOffset(3,0),Is.Zero);
    }
}
