using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using IndianOceanAssets.ShooterSurvival;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class HighwayWarningEncounterTests
{
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static T Read<T>(object o,string field)=>(T)o.GetType().GetField(field,Fields).GetValue(o);
    static void Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Fields).Invoke(o,args);

    static void VerifyHarleyGeometry(Transform model)
    {
        var visual = model.parent;
        var filter = model.GetComponentInChildren<MeshFilter>();
        using var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
        using var vertices = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
        data[0].GetVertices(vertices);
        var toVisual = visual.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var points = vertices.ToArray().Distinct().Select(toVisual.MultiplyPoint3x4).ToArray();
        var bounds = new Bounds(points[0], Vector3.zero);
        foreach (var point in points) bounds.Encapsulate(point);
        Assert.That(bounds.size.y, Is.InRange(2.2f, 2.6f), model.name);
        Assert.That(bounds.size.z, Is.LessThanOrEqualTo(3.6701f), model.name);
        var low = points.Where(p => p.y < bounds.min.y + .08f * bounds.size.y).ToArray();
        var front = low.Where(p => p.z > 0).ToArray();
        var rear = low.Where(p => p.z < 0).ToArray();
        Assert.That(Mathf.Abs(front.Min(p => p.y)), Is.LessThan(.005f), model.name);
        Assert.That(Mathf.Abs(rear.Min(p => p.y)), Is.LessThan(.005f), model.name);
        Vector3 Mean(Vector3[] tire) => tire.Aggregate(Vector3.zero, (a,b) => a+b) / tire.Length;
        var axis = Mean(front) - Mean(rear);
        Assert.That(Mathf.Abs(Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg), Is.LessThan(1f), model.name);
    }

    [UnitySetUp] public IEnumerator EnterIsolatedPlayer()
    {
        SessionState.SetBool("ContinuationValidation",true);
        SessionState.SetString("ContinuationValidationPath",Path.GetFullPath("Temp/highway-warning-test-checkpoint.json"));
        yield return new EnterPlayMode();
    }
    [UnityTearDown] public IEnumerator RestoreEditor()
    {
        if(Application.isPlaying)yield return new ExitPlayMode();
        SessionState.EraseBool("ContinuationValidation");
        SessionState.EraseString("ContinuationValidationPath");
        CampaignRunContinuation.ValidationIsolation=false;
    }

    [UnityTest] public IEnumerator RealEncountersUseFittedBoundariesAndRetireTheirGroundWarnings()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(HighwaySceneBuilder.ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
        for(int frame=0;frame<10;frame++)yield return null;
        OpeningStoryUI.Instance?.Skip();
        var canvas=Object.FindFirstObjectByType<CanvasScript>();
        Assert.That(canvas,Is.Not.Null);
        canvas.PlayerPressedStartButton();
        var c=HighwayChapter2Controller.Active;
        var rev=c.Revision;var route=c.Route;
        var root=Read<Transform>(rev,"root");
        void At(float d,float x=0)
        {
            typeof(HighwayRoute).GetProperty("Distance").SetValue(route,d);
            route.Sample(d,route.OnBypass,out var center,out var forward);
            c.Player.transform.position=center+Vector3.Cross(Vector3.up,forward)*x;
        }
        var movers=root.GetComponentsInChildren<HighwayRevisionMover>(true);
        void VerifyTraffic(HighwayRevisionMover.Motion kind,int count)
        {
            var active=movers.Where(m=>m.Kind==kind && m.gameObject.activeSelf).ToArray();
            Assert.That(active.Length,Is.EqualTo(count),kind.ToString());
            foreach(var m in active)
            {
                var mark=Read<Transform>(m,"laneMarker");
                Assert.That(mark.gameObject.activeInHierarchy,Is.True,kind.ToString());
                float station=Read<float>(m,"station"),v=c.Player.ForwardMoveSpeed,speed=Read<float>(m,"speed");
                float meeting=(station-route.Distance+speed*Read<float>(m,"delay"))/(v+speed);
                route.Sample(route.Distance+v*meeting,route.OnBypass,out var center,out var f);
                float x=Vector3.Dot(mark.position-center,Vector3.Cross(Vector3.up,f));
                float lane=Read<float>(m,"lane");
                if(kind==HighwayRevisionMover.Motion.TunnelTraffic)
                {
                    int slot=Mathf.RoundToInt(Read<float>(m,"patternSeed"));
                    if(slot%4<=1)lane=lane>1?0:HighwayChapter2Data.Value("laneWidth");
                }
                if(kind==HighwayRevisionMover.Motion.Zigzag)
                {
                    float moving=Mathf.Max(0,meeting-Read<float>(m,"delay"));
                    float centerX=Read<float>(m,"avoidanceCenter"),sign=Mathf.Sign(lane);
                    lane=moving<.7f?Mathf.Lerp(lane,centerX+sign*.9f,moving/.7f):
                        Mathf.Clamp(centerX+sign*(.9f+2f*Mathf.Abs(Mathf.Sin((moving-.7f)*1.75f))),-4.5f,4.5f);
                }
                Assert.That(x,Is.EqualTo(lane).Within(.015f));
                float hull=m.GetComponent<BoxCollider>().size.z*.5f+1f;
                Assert.That((meeting-hull/(speed+v))/GameSpeed.Effective,Is.GreaterThanOrEqualTo(1f));
                float start=route.Distance,scale=GameSpeed.Effective;
                var savedPosition=c.Player.transform.position;
                At(start,x);
                for(int frame=1;frame<60;frame++)
                {
                    var previous=c.Player.transform.position;
                    At(start+v*scale*frame/60f,x);
                    m.Step(scale/60f,previous);
                    Assert.That(Read<bool>(m,"hit"),Is.False,$"{kind} contacted before one real second");
                }
                At(start);c.Player.transform.position=savedPosition;
                m.enabled=false;
                m.Step(scale/60f,savedPosition);
                Assert.That(mark.gameObject.activeSelf,Is.False);
                m.enabled=true;Call(m,"Retire");Assert.That(mark.gameObject.activeSelf,Is.False);
            }
        }
        GameSpeed.SetRunning(true);
        foreach(float scale in new[]{1f,2f})
        {
            GameSpeed.SetUserScale(scale);
            Read<System.Collections.Generic.HashSet<int>>(rev,"played").Clear();
            route.SelectFork(0,scale==2f);
            typeof(HighwayChapter2Controller).GetProperty("RoadChoice").SetValue(c,1);
            int[] bikes={210,560,760,1592,900};
            c.ui.ResetForRun();
            for(int i=0;i<bikes.Length;i++)
            {
                At(bikes[i]-54);Call(rev,"Motorcycle",i,(float)bikes[i],false);
                var riders = movers.Where(m => m.Kind == HighwayRevisionMover.Motion.Motorcycle && m.gameObject.activeSelf)
                    .OrderBy(m => Read<float>(m, "station")).ToArray();
                Assert.That(riders.Length, Is.EqualTo(12));
                var news = Read<Chapter45NoticeQueue>(c.ui, "newsQueue");
                Assert.That(news.TryRead(Read<float>(c.ui, "newsClock"), out var notice) &&
                    notice.Type == Chapter45NoticeQueue.Kind.Warning, Is.False);
                for (int slot = 0; slot < riders.Length; slot++)
                {
                    Assert.That(Read<Transform>(riders[slot], "laneMarker"), Is.Null);
                    float lane = Read<float>(riders[slot], "lane");
                    Assert.That(lane, Is.Not.EqualTo(HighwayChapter2Data.Lane(i % 3)));
                    if (slot % 2 == 1) Assert.That(lane, Is.Not.EqualTo(Read<float>(riders[slot-1], "lane")));
                    var model = riders[slot].transform.Find("Meshy cruiser rider").GetChild(0);
                    Assert.That(model.name, Is.EqualTo("HarleyAjusshi" + "ABC"[(i + slot) % 3] + "(Clone)"));
                    var box = riders[slot].GetComponent<BoxCollider>();
                    Assert.That(box.isTrigger, Is.True);
                    Assert.That(box.size.Equals(new Vector3(1.21074748f, 2.45f, 3.132664f)), Is.True);
                    Assert.That(box.center.Equals(new Vector3(0f, 1.225f, 0f)), Is.True);
                    if (i == 0 && scale == 1f && slot < 3)
                    {
                        VerifyHarleyGeometry(model);
                        float deck = HighwayChapter2Revision.PavementHeight(Read<float>(riders[slot], "station"), Read<float>(riders[slot], "lane"), false);
                        Assert.That(model.parent.localPosition.y, Is.EqualTo(deck).Within(.005f), model.name);
                    }
                }
                foreach (var rider in riders)
                {
                    rider.Step(.05f, c.Player.transform.position);
                    Call(rider,"Retire");
                }
            }
            foreach(float d in new[]{474f,618f,925f,993f})
            {
                At(d);Call(rev,"SpawnRoadsters",d);VerifyTraffic(HighwayRevisionMover.Motion.Roadster,2);
            }
            for(int row=0;row<5;row++)
            {
                float d=235+row*8.8f;At(d);Call(rev,"SpawnTunnelTraffic",d);
                VerifyTraffic(HighwayRevisionMover.Motion.TunnelTraffic,2);
            }
            At(1060);Call(rev,"SpawnZigzag");VerifyTraffic(HighwayRevisionMover.Motion.Zigzag,3);

        }

        var deer=c.deer;
        float station=Read<float>(deer,"routeD");
        var originalRandom=Random.state;
        float originalHealth=c.Player.currentHealth;
        try
        {
            foreach(float scale in new[]{1f,2f})
            foreach(int side in new[]{-1,1})
            {
                GameSpeed.SetUserScale(scale);
                deer.ResetForRun();
                for(int seed=0;seed<100;seed++)
                {
                    Random.InitState(seed);
                    if((Random.value<.5f?-1:1)==side){Random.InitState(seed);break;}
                }
                c.Player.currentHealth=c.Player.MaxHealth;
                float first=-1,hit=-1;
                const float realDt=1f/60f;
                for(int frame=0;frame<420;frame++)
                {
                    float distance=station-32+frame*realDt*scale*c.Player.ForwardMoveSpeed;
                    At(distance,side*HighwayChapter2Data.Value("laneWidth"));
                    Call(deer,"TickHighway",realDt*scale,distance);
                    if(Read<bool>(deer,"shoulderWarned"))
                    {
                        Assert.That(Read<float>(deer,"jumpSide"),Is.EqualTo(side));
                        if(first<0){first=frame*realDt;Assert.That(deer.deer.gameObject.activeSelf,Is.True);}
                    }
                    if(Read<bool>(deer,"hit")){hit=frame*realDt;break;}
                }
                Assert.That(first,Is.GreaterThanOrEqualTo(0));
                Assert.That(hit-first,Is.GreaterThanOrEqualTo(1.2f),$"deer side {side}, X{scale}, first {first}, hit {hit}");
            }
        }
        finally {Random.state=originalRandom;c.Player.currentHealth=originalHealth;deer.ResetForRun();}

        At(0);
        Call(rev,"TickFire",HighwayChapter2Revision.FirePreviewStation(c.Player.ForwardMoveSpeed,GameSpeed.Effective)+.02f);
        var fire=Read<Transform>(rev,"fireInnerMark");
        Assert.That(fire.gameObject.activeSelf && Read<Transform>(rev,"fireSafe").gameObject.activeSelf,Is.True);
        Assert.That(fire.Find("Active stripes").gameObject.activeSelf,Is.False);
        Call(rev,"TickFire",34f);
        Assert.That(fire.Find("Active stripes").gameObject.activeSelf,Is.True);

        var portal = root.Find("Guryong tunnel - common route/Portal excavation");
        Assert.That(portal.gameObject.activeInHierarchy, Is.True);
        Assert.That(portal.GetComponent<MeshFilter>().sharedMesh.bounds.min.y, Is.LessThanOrEqualTo(-3.4f));
        var leftReward=c.transform.Find("Bonuses/HWY_B02/BonusPad/NormalBase");
        var padFront=leftReward.GetComponentsInChildren<MeshRenderer>(true).Min(r=>r.bounds.min.z);
        Assert.That(portal.GetComponent<MeshRenderer>().bounds.max.z, Is.LessThan(padFront));
        var closed=root.Find("Continuous left lane closure").GetComponent<MeshFilter>();
        var edge=closed.sharedMesh.vertices;
        for(int i=1;i<edge.Length;i+=2)
        {
            float d=Mathf.Lerp(1251f,1270f,(i/2)/(float)(edge.Length/2-1));
            route.Sample(d,false,out var center,out var f);
            Assert.That(Vector3.Dot(closed.transform.TransformPoint(edge[i])-center,Vector3.Cross(Vector3.up,f)),
                Is.EqualTo(-2.2f).Within(.005f));
        }
        var cargo=Read<HighwayVehicleEnemy>(rev,"cargo");
        foreach(Transform deck in Read<Transform>(rev,"cargoLaneCue"))
        {
            var line=deck.Find("Front stop line").GetComponent<MeshFilter>();
            float front=HighwayChapter2Revision.CargoAt-cargo.HalfLength-.6f;
            route.Sample(front-.09f,deck.name.StartsWith("Bypass"),out var center,out var f);
            var corner=line.transform.TransformPoint(line.sharedMesh.vertices[1])-center;
            Assert.That(Vector3.Dot(corner,Vector3.Cross(Vector3.up,f)),Is.EqualTo(cargo.HalfWidth+.15f).Within(.005f));
            Assert.That(Mathf.Abs(Vector3.Dot(corner,f)),Is.LessThan(.005f));
        }

        At(1870);Call(rev,"SpawnFlyingCar");
        var car=movers.Single(m=>m.Kind==HighwayRevisionMover.Motion.FlyingCar);
        for(int i=0;i<24;i++){At(1870+i*.05f*c.Player.ForwardMoveSpeed);car.Step(.05f,c.Player.transform.position);}
        var strip=Read<Transform>(car,"flightMarker");
        Assert.That(strip.gameObject.activeSelf && !car.Launched,Is.True);
        Vector3 locked=car.LockedLaunchVelocity;
        for(int i=24;i<58;i++){At(1870+i*.05f*c.Player.ForwardMoveSpeed,4.4f);car.Step(.05f,c.Player.transform.position);}
        Assert.That(car.Launched,Is.True);Assert.That(car.LockedLaunchVelocity,Is.EqualTo(locked));
        car.gameObject.SetActive(false);Assert.That(strip.gameObject.activeSelf,Is.False);

        At(HighwayChapter2Data.Value("workAt")-8);
        Call(c,"TickWorkers",.016f);
        var coneMark=root.Cast<Transform>().Single(t=>t.name=="Thrown cone landing"&&t.gameObject.activeSelf);
        var flight=Read<IList>(c,"cones")[0];
        Assert.That(Vector3.Distance(coneMark.position,Read<Vector3>(flight,"to")),Is.LessThan(.035f));
        Assert.That(Read<Transform>(flight,"hand").name,Is.EqualTo("RightHand"));
        Call(c,"TickWorkers",.01f);
        At(HighwayChapter2Revision.BottleFrom);
        Call(rev,"SpawnBottles",0);
        var bottle=movers.First(m=>m.Kind==HighwayRevisionMover.Motion.Bottle&&m.gameObject.activeSelf);
        var shadow=Read<Transform>(bottle,"shadow");
        Assert.That(shadow.gameObject.activeInHierarchy,Is.True);
        var hole=c.hole;
        c.Player.transform.position=hole.transform.TransformPoint(new Vector3(1.30f,0,1.50f));
        Assert.That(hole.TryHitPlayer(c.Player),Is.False);
        c.Player.transform.position=hole.transform.position;
        var aux=new GameObject("Auxiliary hitbox");
        aux.transform.SetParent(c.Player.transform,false);
        Call(hole,"OnTriggerStay",aux.AddComponent<BoxCollider>());
        Assert.That(c.Player.currentHealth,Is.GreaterThan(0f));

        c.ui.HoldHazard("log");c.ui.PublishReward("reward");
        float time=Read<float>(c.ui,"newsClock");
        GameSpeed.AcquireModalPause(c.ui);
        try {Call(c.ui,"Update");Assert.That(Read<float>(c.ui,"newsClock"),Is.EqualTo(time));}
        finally {GameSpeed.ReleaseModalPause(c.ui);}
        Assert.That(hole.TryHitPlayer(c.Player),Is.True);
        Assert.That(shadow.gameObject.activeSelf || coneMark.gameObject.activeSelf,Is.False);
        rev.HideTelegraphs();rev.HideTelegraphs();
        Assert.That(root.GetComponentsInChildren<Transform>().Any(t=>t.name=="Bottle edge cue" || t.name.StartsWith("Incoming ")),Is.False);
    }
}
