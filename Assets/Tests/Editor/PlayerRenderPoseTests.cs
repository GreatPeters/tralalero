using System;
using System.Reflection;
using IndianOceanAssets.ShooterSurvival;
using NUnit.Framework;
using UnityEngine;

public sealed class PlayerRenderPoseTests
{
    private static int ExecutionOrderOf(Type type)
    {
        var attr = (DefaultExecutionOrder)Attribute.GetCustomAttribute(type, typeof(DefaultExecutionOrder));
        return attr != null ? attr.order : 0;
    }

    [Test]
    public void CameraAndWorldHealthBarExecutionOrderPreventsOneFrameLag()
    {
        int district = ExecutionOrderOf(typeof(Chapter4DistrictCamera));
        int stableCam = ExecutionOrderOf(typeof(StableGameplayCamera));
        int holdout = ExecutionOrderOf(typeof(RestStopHoldout));
        int waveEvent = ExecutionOrderOf(typeof(NoryangjinWaveEvent));
        int worldHealth = ExecutionOrderOf(typeof(PlayerWorldHealthBar));
        int damagePopup = ExecutionOrderOf(typeof(DamagePopupPool));
        int hintAvoidance = ExecutionOrderOf(typeof(HudReferenceHintAvoidance));

        Assert.Less(district, stableCam, "District camera framing must run before StableGameplayCamera.");
        Assert.Less(stableCam, worldHealth, "StableGameplayCamera must finalize camera pose before PlayerWorldHealthBar projects.");
        Assert.Less(holdout, worldHealth, "RestStopHoldout camera override must run before PlayerWorldHealthBar.");
        Assert.Less(waveEvent, worldHealth, "NoryangjinWaveEvent camera shake must run before PlayerWorldHealthBar.");
        Assert.Less(worldHealth, damagePopup, "PlayerWorldHealthBar must run before DamagePopupPool.");
        Assert.Less(worldHealth, hintAvoidance, "PlayerWorldHealthBar must run before HudReferenceHintAvoidance.");
    }

    [Test]
    public void SubFrameInterpolationEliminates50HzVs120HzSawtoothJitter()
    {
        Type poseType = typeof(PlayerScript).Assembly.GetType("IndianOceanAssets.ShooterSurvival.PlayerRenderPose", throwOnError: true);
        object motion = Activator.CreateInstance(poseType, nonPublic: true);
        MethodInfo record = poseType.GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo sample = poseType.GetMethod("Sample", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo station = poseType.GetMethod("Station", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(record);
        Assert.NotNull(sample);
        Assert.NotNull(station);

        const float speed = 10f;
        const float fixedDt = 0.02f; // 50 Hz physics
        const double frameDt = 1.0 / 120.0; // 120 Hz Galaxy S22 display

        double fixedTime = 0.0;
        float simZ = 0f;
        float prevRenderZ = 0f;
        float maxVelocityError = 0f;

        for (int frame = 1; frame <= 120; frame++)
        {
            double now = frame * frameDt;
            while (fixedTime + fixedDt <= now + 1e-9)
            {
                var start = new Pose(new Vector3(0f, 0.12f, simZ), Quaternion.identity);
                simZ += speed * fixedDt;
                var end = new Pose(new Vector3(0f, 0.12f, simZ), Quaternion.identity);
                fixedTime += fixedDt;
                record.Invoke(motion, new object[] { start, end, Vector3.zero, speed * fixedDt, fixedTime, fixedDt });
            }

            var live = new Pose(new Vector3(0f, 0.12f, simZ), Quaternion.identity);
            var rendered = (Pose)sample.Invoke(motion, new object[] { live, Vector3.zero, now });
            float renderedStation = (float)station.Invoke(motion, new object[] { simZ, now });

            if (frame > 3) // after first fixed step primes interpolation window
            {
                float stepZ = rendered.position.z - prevRenderZ;
                float expectedStep = (float)(speed * frameDt);
                maxVelocityError = Mathf.Max(maxVelocityError, Mathf.Abs(stepZ - expectedStep));
                Assert.That(renderedStation, Is.EqualTo(rendered.position.z).Within(1e-4f));
            }
            prevRenderZ = rendered.position.z;
        }

        Assert.Less(maxVelocityError, 0.0005f, "120 Hz render steps must be uniform without 50 Hz sawtooth jitter.");
    }

    [Test]
    public void PreviewDragToCommittedDragHandoffIsContinuous()
    {
        Type poseType = typeof(PlayerScript).Assembly.GetType("IndianOceanAssets.ShooterSurvival.PlayerRenderPose", throwOnError: true);
        object motion = Activator.CreateInstance(poseType, nonPublic: true);
        MethodInfo record = poseType.GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo sample = poseType.GetMethod("Sample", BindingFlags.Instance | BindingFlags.NonPublic);

        const float fixedDt = 0.02f;
        // Tick 1: forward from z=0 to z=0.20 with no drag
        var p0 = new Pose(new Vector3(0f, 0f, 0f), Quaternion.identity);
        var p1 = new Pose(new Vector3(0f, 0f, 0.20f), Quaternion.identity);
        record.Invoke(motion, new object[] { p0, p1, Vector3.zero, 0.20f, 1.00, fixedDt });

        // Just before Tick 2 (t = 1.0199), user dragged +0.45m right as previewDrag
        Vector3 drag = new Vector3(0.45f, 0f, 0f);
        var beforeTick = (Pose)sample.Invoke(motion, new object[] { p1, drag, 1.019999 });

        // Tick 2 at 1.02: consumes drag (+0.45m) and advances forward (+0.20m)
        var p2 = new Pose(new Vector3(0.45f, 0f, 0.40f), Quaternion.identity);
        record.Invoke(motion, new object[] { p1, p2, drag, 0.20f, 1.02, fixedDt });

        // Right at Tick 2 (t = 1.0200) with pending previewDrag cleared
        var afterTick = (Pose)sample.Invoke(motion, new object[] { p2, Vector3.zero, 1.02 });

        Assert.That(afterTick.position.x, Is.EqualTo(beforeTick.position.x).Within(1e-4f),
            "Lateral drag handoff across fixed tick boundary must not jump or double-apply.");
        Assert.That(afterTick.position.z, Is.EqualTo(beforeTick.position.z).Within(1e-3f),
            "Forward position across fixed tick boundary must remain continuous.");
    }

    [Test]
    public void LargeTeleportSnapsWithoutTrailing()
    {
        Type poseType = typeof(PlayerScript).Assembly.GetType("IndianOceanAssets.ShooterSurvival.PlayerRenderPose", throwOnError: true);
        object motion = Activator.CreateInstance(poseType, nonPublic: true);
        MethodInfo record = poseType.GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo sample = poseType.GetMethod("Sample", BindingFlags.Instance | BindingFlags.NonPublic);

        var start = new Pose(Vector3.zero, Quaternion.identity);
        var teleported = new Pose(new Vector3(0f, 0f, 50f), Quaternion.identity);
        record.Invoke(motion, new object[] { start, teleported, Vector3.zero, 50f, 2.00, 0.02f });

        var rendered = (Pose)sample.Invoke(motion, new object[] { teleported, Vector3.zero, 2.005 });
        Assert.That(Vector3.Distance(rendered.position, teleported.position), Is.LessThan(1e-4f));
    }
}
