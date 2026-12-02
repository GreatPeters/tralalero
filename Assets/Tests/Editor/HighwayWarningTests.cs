using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class HighwayWarningTests
{
    [TestCase(1f)] [TestCase(2f)]
    public void EarliestDeerContactAndFireContactLeaveRealReactionTime(float scale)
    {
        const float speed=7.8f, frame=.05f;
        float warning=WaterDeerCrossing.WarningDistance(speed,scale,frame);
        float lead=warning/(speed*scale)-frame;
        Assert.That(lead,Is.EqualTo(1.2f).Within(.0001f));
        float preview=HighwayChapter2Revision.FirePreviewStation(speed,scale);
        Assert.That((40.4f-preview)/(speed*scale),Is.EqualTo(1f).Within(.0001f));
        Assert.That(preview,Is.LessThan(34f));
        Assert.That(HighwayChapter2Revision.FireHitsFlame(-4.4f),Is.False);
    }

    [TestCase(1f)] [TestCase(2f)]
    public void FlightIsCommittedBeforeRelease(float scale)
    {
        float at=HighwayRevisionMover.FlightLockAge(HighwayChapter2Revision.FlyingCarWindup,scale);
        Assert.That((HighwayChapter2Revision.FlyingCarWindup-at)/scale,Is.EqualTo(.9f).Within(.0001f));
        Assert.That(2f*HighwayRevisionMover.FlightRadius,Is.EqualTo(2.9f));
    }

    [TestCase(1.30f,1.50f,false)] [TestCase(-1.30f,-1.50f,false)]
    [TestCase(.96f,.96f,true)] [TestCase(1.379f,0f,true)] [TestCase(0f,1.381f,false)]
    public void PotholeUsesFootPositionInsideTheBrokenRim(float x,float z,bool fatal)
    {
        Assert.That(RoadPotholeHazard.InsideRim(new Vector3(x,8,z)),Is.EqualTo(fatal));
    }

    [Test] public void TunnelWarningsUseTopPavementAndSelectedDeck()
    {
        Assert.That(HighwayChapter2Revision.PavementHeight(280,-4.4f,false),Is.EqualTo(-3.4f));
        Assert.That(HighwayChapter2Revision.PavementHeight(132,-4.4f,false),Is.EqualTo(-3.4f));
        Assert.That(HighwayChapter2Revision.PavementHeight(280,0,false),Is.EqualTo(.143f));
        Assert.That(HighwayChapter2Revision.PavementHeight(280,0,true),Is.Zero);
        Assert.That(HighwayChapter2Revision.PavementHeight(1924,0,false),Is.Zero);
        Assert.That(HighwayChapter2Revision.LeftClosureEdge,Is.EqualTo(-2.20f).Within(.0001f));
    }

    [Test] public void HeldRainWarningOutlastsRewardsAndTheirOrdinaryExpiry()
    {
        var q=new Chapter45NoticeQueue();
        q.Reward("","first",3,0);
        q.HoldHazard("falling log",.1f);
        q.Reward("","second",3,2);
        q.Information("","incidental",2,5);
        foreach(float now in new[]{5,5,20})
        {
            Assert.That(q.TryRead(now,out var notice),Is.True);
            Assert.That(notice.Detail,Is.EqualTo("falling log"));
        }
        q.ReleaseHazard();
        Assert.That(q.TryRead(21,out var first)&&first.Detail=="first",Is.True);
        Assert.That(q.TryRead(24.1f,out var second)&&second.Detail=="second",Is.True);
        q.Clear();
        Assert.That(q.TryRead(25,out _),Is.False);
    }

    [Test] public void OnlyTheStationaryChapterTwoCargoSkipsAdvanceCycles()
    {
        var go=new GameObject("Cargo");
        try
        {
            var car=go.AddComponent<HighwayVehicleEnemy>();
            var boss=go.AddComponent<BossCombatant>();
            typeof(BossCombatant).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(boss,null);
            boss.encounterId="ch2-heavy-cargo";boss.attackPattern=BossAttackPattern.HeavyCargo;
            car.speed=0;car.FormationApproachSpeed=0;
            for(int i=0;i<240;i++)Assert.That(boss.TrafficSpeedFactor(.1f,true),Is.Zero);
            Assert.That(boss.PatternCycle,Is.Zero);
            Assert.That(boss.PatternHint,Is.EqualTo("boss.hint.stationaryCargo"));
            car.FormationApproachSpeed=1;
            Assert.That(boss.StationaryHighwayCargo,Is.False);
            for(int i=0;i<240;i++)boss.TrafficSpeedFactor(.1f,true);
            Assert.That(boss.PatternCycle,Is.GreaterThan(1));
        }
        finally {Object.DestroyImmediate(go);}
    }

    [Test] public void ChapterSpecificAdviceShipsInAllFourLanguages()
    {
        var doc=JsonUtility.FromJson<MaterTextDocument>(Resources.Load<TextAsset>("GameData/MaterText").text);
        var deer=doc.entries.Single(e=>e.id=="ui2.defeat.advice.HighwayWildlife");
        var cargo=doc.entries.Single(e=>e.id=="boss.hint.stationaryCargo");
        Assert.That(deer.texts[0],Is.EqualTo("고라니가 뛰어든 쪽 바깥 차로를 피하세요"));
        Assert.That(deer.texts[1],Is.EqualTo("Avoid the outer lane where the deer leaps in."));
        Assert.That(cargo.texts[0],Is.EqualTo("중앙에서 화물차를 파괴하세요"));
        foreach(var e in new[]{deer,cargo})
            Assert.That(e.texts.Length==4 && e.texts.All(t=>!string.IsNullOrWhiteSpace(t)),Is.True);
    }
}
