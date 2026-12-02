using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IndianOceanAssets.ShooterSurvival
{
    // Gameplay reads the authored hierarchy (including weapon sockets) even on frames
    // with multiple physics ticks. Only drawing sees the fractional fixed-step pose.
    internal sealed class PlayerRenderPose
    {
        private readonly List<Transform> branches = new();
        private Pose[] localPoses;
        private PlayerScript player;
        private int lastChildCount = -1;
        private int renderDepth;
        private bool applied;
        private Pose from, to;
        private float stationDelta;
        private double tick;
        private float duration;

        internal void Record(Pose start, Pose end, Vector3 committedDrag, float distance,
            double fixedTime, float fixedDelta)
        {
            from = start;
            // Pointer displacement is already shown during the frame in which it arrives.
            // Carry it into both ends when physics consumes it, so the handoff is continuous.
            from.position += committedDrag;
            to = end;
            stationDelta = distance;
            tick = fixedTime;
            duration = (end.position - start.position).sqrMagnitude > 225f ? 0f : fixedDelta;
        }

        internal void Snap() => duration = 0f;

        internal float Fraction(double now) => duration > 0f
            ? Mathf.Clamp01((float)((now - tick) / duration)) : 1f;

        internal float Station(float current, double now) => current - stationDelta * (1f - Fraction(now));

        internal Pose Sample(Pose live, Vector3 pendingDrag, double now)
        {
            float t = Fraction(now);
            if (t < 1f && (live.position - to.position).sqrMagnitude <= 225f)
            {
                // Preserve out-of-tick motion, e.g. a wet-floor slide, on both endpoints.
                live.position += (from.position - to.position) * (1f - t);
                live.rotation = Quaternion.Slerp(from.rotation, to.rotation, t)
                    * Quaternion.Inverse(to.rotation) * live.rotation;
            }
            live.position += pendingDrag;
            return live;
        }

        internal void Bind(PlayerScript owner)
        {
            player = owner;
            RefreshBranches();
            RenderPipelineManager.beginContextRendering += BeginContext;
            RenderPipelineManager.endContextRendering += EndContext;
            Camera.onPreCull += BeginCamera;
            Camera.onPostRender += EndCamera;
        }

        private void RefreshBranches()
        {
            branches.Clear();
            if (player == null)
            {
                lastChildCount = -1;
                localPoses = System.Array.Empty<Pose>();
                return;
            }
            Transform root = player.transform;
            lastChildCount = root.childCount;
            foreach (Transform child in root)
            {
                var canvas = child.GetComponentInChildren<Canvas>(true);
                if (child.GetComponentInChildren<Renderer>(true) != null ||
                    (canvas != null && canvas.renderMode == RenderMode.WorldSpace))
                    CollectGraphics(child);
            }
            localPoses = new Pose[branches.Count];
        }

        // A prefab can also have separate physics children (e.g. the Space destroyer).
        // Never move a collider, a body, or an ancestor of one for presentation.
        private void CollectGraphics(Transform branch)
        {
            if (branch.GetComponentInChildren<Collider>(true) == null &&
                branch.GetComponentInChildren<Rigidbody>(true) == null)
            {
                branches.Add(branch);
                return;
            }
            foreach (Transform child in branch) CollectGraphics(child);
        }

        internal void Unbind()
        {
            RenderPipelineManager.beginContextRendering -= BeginContext;
            RenderPipelineManager.endContextRendering -= EndContext;
            Camera.onPreCull -= BeginCamera;
            Camera.onPostRender -= EndCamera;
            Restore();
            renderDepth = 0;
            lastChildCount = -1;
            Snap();
        }

        private void BeginContext(ScriptableRenderContext context, List<Camera> cameras) => BeginDraw();
        private void EndContext(ScriptableRenderContext context, List<Camera> cameras) => EndDraw();
        private void BeginCamera(Camera camera) { if (GraphicsSettings.currentRenderPipeline == null) BeginDraw(); }
        private void EndCamera(Camera camera) { if (GraphicsSettings.currentRenderPipeline == null) EndDraw(); }

        private void BeginDraw()
        {
            if (renderDepth++ != 0 || player == null) return;
            var root = player.transform;
            if (root.childCount != lastChildCount) RefreshBranches();
            Pose pose = player.RenderPose;
            root.GetPositionAndRotation(out var position, out var rotation);
            if (pose.position.Equals(position) && pose.rotation.Equals(rotation)) return;
            Quaternion turn = pose.rotation * Quaternion.Inverse(rotation);
            for (int i = 0; i < branches.Count; i++)
            {
                Transform child = branches[i];
                if (child == null) continue;
                child.GetLocalPositionAndRotation(out localPoses[i].position, out localPoses[i].rotation);
                child.SetPositionAndRotation(pose.position + turn * (child.position - position), turn * child.rotation);
            }
            applied = true;
        }

        private void EndDraw()
        {
            if (renderDepth > 0 && --renderDepth == 0) Restore();
        }

        private void Restore()
        {
            if (!applied) return;
            for (int i = 0; i < branches.Count; i++)
                if (branches[i] != null)
                    branches[i].SetLocalPositionAndRotation(localPoses[i].position, localPoses[i].rotation);
            applied = false;
        }
    }
}
