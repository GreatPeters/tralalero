using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IndianOceanAssets.ShooterSurvival
{
    /// <summary>Keep nearby world health numbers separable when perspective crowds a narrow viewport.</summary>
    public static class EnemyHealthReadoutLayout
    {
        sealed class Entry
        {
            public EnemyScript_space owner;
            public HighwayRevisionMover mover;
            public Transform actor, parent;
            public TextMeshProUGUI text;
            public Image plate;
            public Canvas canvas;
            public bool traffic, active, adjust, wasCrowded, dirty = true;
            public Vector3 position, scale, lastSelfPos, desiredPosition, desiredScale;
            public Quaternion lastSelfRot;
            public Matrix4x4 lastParent, baseMatrix;
            public Rect screen, lastRect;
            public string lastText, arrowPrefix;
            public Bounds numberBounds;
        }

        static readonly List<Entry> entries = new();
        static readonly List<Entry> visible = new();
        static readonly List<Entry> crowded = new();
        static readonly List<Rect> occupied = new();
        static PlayerScript player;
        static Camera lastCamera;
        static Vector3 lastCamPos, lastPlayerPos;
        static Quaternion lastCamRot, lastPlayerRot;
        static Rect lastScreen, lastSafe;
        static Matrix4x4 lastProjection;
        static bool invalid, applying, lastRunning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Canvas.preWillRenderCanvases -= BeforeRender;
            entries.Clear(); visible.Clear(); crowded.Clear(); occupied.Clear();
            player = null; lastCamera = null; applying = false; invalid = true;
        }

        public static void Invalidate() => invalid = true;

        // Component distance avoids acos/dot rounding away small first-frame turns.
        internal static bool RotationChanged(Quaternion a, Quaternion b)
        {
            float sign = Quaternion.Dot(a,b) < 0 ? -1f : 1f;
            var delta = new Vector4(a.x-b.x*sign, a.y-b.y*sign, a.z-b.z*sign, a.w-b.w*sign);
            return delta.sqrMagnitude > 1e-10f;
        }

        public static void Register(EnemyScript_space owner, TextMeshProUGUI text, Image plate, PlayerScript target)
        {
            if (target) player = target;
            Register(new Entry { owner = owner, actor = owner.transform, text = text, plate = plate,
                traffic = owner.TryGetComponent<HighwayVehicleEnemy>(out _) });
        }

        public static void Register(HighwayRevisionMover mover, TextMeshProUGUI text, Image plate)
        {
            Register(new Entry { mover = mover, actor = mover.transform, text = text, plate = plate, traffic = true });
        }

        static void Register(Entry e)
        {
            MaterTextFontSupport.EnsureCharacters(e.text, "0");
            e.canvas = e.text.GetComponentInParent<Canvas>(true);
            e.parent = e.text.transform.parent;
            e.position = e.text.transform.localPosition;
            e.scale = e.text.transform.localScale;
            if (e.traffic) e.plate.color = new Color32(8, 14, 22, 235);
            var rect = e.plate.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
            if (entries.Count == 0) Canvas.preWillRenderCanvases += BeforeRender;
            entries.Add(e);
            invalid = true;
        }

        // This runs after gameplay/camera LateUpdate, before uGUI builds the render batches.
        // ForceUpdateCanvases can also run earlier in the same frame, so never skip by frame ID.
        static void BeforeRender()
        {
            if (applying) return;
            var camera = Camera.main;
            if (!camera) return;
            applying = true;
            try { Layout(camera); }
            finally { applying = false; }
        }

        static void Layout(Camera camera)
        {
            var chapter = HighwayChapter2Controller.Active;
            if (!player && chapter) player = chapter.Player;
            var eye = camera.transform;
            var camPos = eye.position;
            var camRot = eye.rotation;
            var playerPos = player ? player.transform.position : camPos;
            var playerRot = player ? player.transform.rotation : camRot;
            var screen = camera.pixelRect;
            var safeArea = Screen.safeArea;
            var projection = camera.projectionMatrix;
            bool running = chapter && chapter.Running;
            if (running)
            {
                var vehicles = chapter.ActiveVehicles;
                for (int i = 0; i < vehicles.Count; i++) vehicles[i].PrepareHealthLabel(camera, player);
            }
            bool viewChanged = invalid || camera != lastCamera || camPos != lastCamPos || RotationChanged(camRot,lastCamRot)
                || playerPos != lastPlayerPos || RotationChanged(playerRot,lastPlayerRot) || screen != lastScreen
                || safeArea != lastSafe || projection != lastProjection || running != lastRunning;
            bool changed = viewChanged;
            invalid = false;
            if (viewChanged)
            {
                lastCamera = camera; lastCamPos = camPos; lastCamRot = camRot;
                lastPlayerPos = playerPos; lastPlayerRot = playerRot; lastScreen = screen;
                lastSafe = safeArea; lastProjection = projection; lastRunning = running;
            }
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (!e.actor || !e.text || !e.plate || (!e.owner && !e.mover)) { entries.RemoveAt(i); changed = true; continue; }
                bool active = e.canvas && e.canvas.isActiveAndEnabled && e.text.isActiveAndEnabled &&
                    (e.owner ? e.owner.isActiveAndEnabled && !e.owner.IsDead : e.mover.isActiveAndEnabled && e.mover.Health > 0);
                if (e.active != active) { changed = e.dirty = true; e.active = active; }
                if (!active)
                {
                    // Disabling only the behaviour freezes the existing readout. Its
                    // visible number and backing must keep the same presentation.
                    if (e.canvas && e.canvas.isActiveAndEnabled && e.plate.enabled &&
                        (!e.text.isActiveAndEnabled || (e.owner ? e.owner.IsDead : e.mover.Health <= 0)))
                        e.plate.enabled = false;
                    continue;
                }
                if (e.mover && RotationChanged(e.parent.rotation,camRot)) e.parent.rotation = camRot;
                if (e.owner) e.owner.ApplyPendingHealthText();
                else e.mover.RefreshHealthNumber();
                var parentMatrix = e.parent.localToWorldMatrix;
                var selfPos = e.actor.position;
                var selfRot = e.actor.rotation;
                var rect = e.text.rectTransform.rect;
                if (e.dirty || e.lastParent != parentMatrix || e.lastSelfPos != selfPos || RotationChanged(e.lastSelfRot,selfRot)
                    || e.lastRect != rect || e.lastText != e.text.text || e.text.havePropertiesChanged)
                {
                    e.dirty = changed = true;
                    e.lastParent = parentMatrix; e.lastSelfPos = selfPos; e.lastSelfRot = selfRot; e.lastRect = rect;
                }
            }
            if (entries.Count == 0) Canvas.preWillRenderCanvases -= BeforeRender;
            if (!changed) return;

            visible.Clear();
            Vector3 forward = playerRot * Vector3.forward;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (!e.active) continue;
                // Project the authored pose in memory, even when the last rendered pose was clamped.
                e.desiredPosition = e.position; e.desiredScale = e.scale; e.adjust = false;
                e.baseMatrix = e.lastParent * Matrix4x4.TRS(e.position, Quaternion.Inverse(e.parent.rotation) * camRot, e.scale);
                if (e.text.havePropertiesChanged || e.text.textInfo.characterCount == 0) e.text.ForceMeshUpdate();
                if (e.arrowPrefix == null || e.text.text != e.lastText) { e.arrowPrefix = null; e.numberBounds = BackingBounds(e.text); }
                var delta = e.lastSelfPos - playerPos;
                if (!player || delta.sqrMagnitude > 65 * 65 || Mathf.Abs(delta.y) > 4 || Vector3.Dot(delta, forward) < -3) continue;
                if (!Project(camera,e.baseMatrix,e.numberBounds,out e.screen) || e.screen.height < 8) continue;
                if (e.screen.xMax < screen.xMin - screen.width * .5f || e.screen.xMin > screen.xMax + screen.width * .5f ||
                    e.screen.yMax < screen.yMin || e.screen.yMin > screen.yMax) continue;
                visible.Add(e);
            }

            Rect safe = Rect.MinMaxRect(screen.xMin + screen.width * .08f, screen.yMin + 16, screen.xMax - 16, screen.yMax - 16);
            for (int i = 0; i < visible.Count; i++)
            {
                var a = visible[i];
                a.adjust |= a.screen.xMin < safe.xMin || a.screen.xMax > safe.xMax;
                for (int j = i + 1; j < visible.Count; j++)
                    if (WithGap(a.screen, 8).Overlaps(visible[j].screen)) a.adjust = visible[j].adjust = true;
            }
            crowded.Clear(); occupied.Clear();
            foreach (var e in visible) { if (e.adjust) crowded.Add(e); else occupied.Add(e.screen); }
            crowded.Sort((a,b) => a.screen.center.x.CompareTo(b.screen.center.x));
            foreach (var e in crowded)
            {
                string prefix = e.traffic ? "" : EdgePrefix(camera.WorldToScreenPoint(e.lastSelfPos).x, safe);
                SetPrefix(e, prefix);
                var bounds = BackingBounds(e.text);
                if (!Project(camera,e.baseMatrix,bounds,out var authored)) continue;
                float maxWidth = Mathf.Min(screen.width * .14f,140) + (prefix.Length > 0 ? screen.width * .04f : 0);
                float factor = Mathf.Min(1,maxWidth / authored.width);
                e.desiredScale *= factor;
                if (!Project(camera,e.baseMatrix * Matrix4x4.Scale(Vector3.one * factor),bounds,out authored)) continue;
                var placed = Place(authored,safe,occupied,16);
                var pivot = camera.WorldToScreenPoint(e.parent.TransformPoint(e.position));
                Vector2 offset = placed.center - authored.center;
                var shift = camera.ScreenToWorldPoint(pivot + new Vector3(offset.x,offset.y,0)) - camera.ScreenToWorldPoint(pivot);
                e.desiredPosition += e.parent.InverseTransformVector(shift);
                occupied.Add(placed);
            }

            var interior = Rect.MinMaxRect(Mathf.Max(screen.xMin,safeArea.xMin)+2,Mathf.Max(screen.yMin,safeArea.yMin)+2,
                Mathf.Min(screen.xMax,safeArea.xMax)-2,Mathf.Min(screen.yMax,safeArea.yMax)-2);
            foreach (var e in entries)
            {
                if (!e.active || !(viewChanged || e.dirty || e.adjust || e.wasCrowded)) continue;
                if (!e.adjust) SetPrefix(e, "");
                var t = e.text.rectTransform;
                if (t.localPosition != e.desiredPosition) t.localPosition = e.desiredPosition;
                if (t.localScale != e.desiredScale) t.localScale = e.desiredScale;
                if (RotationChanged(t.rotation,camRot)) t.rotation = camRot;
                var bounds = BackingBounds(e.text);
                var delta = e.lastSelfPos - playerPos;
                float alpha = e.traffic && e.owner && player ? Mathf.Lerp(1,.28f,Mathf.InverseLerp(24,60,delta.magnitude)) : 1;
                if (running && e.traffic)
                {
                    var point = camera.WorldToScreenPoint(e.lastSelfPos);
                    alpha = Vector3.Dot(delta,forward)>1 && point.z>camera.nearClipPlane && interior.Contains(point)
                        && Project(camera,t.localToWorldMatrix,bounds,out var r) && interior.Contains(r.min) && interior.Contains(r.max) ? 1 : 0;
                }
                if (e.text.canvasRenderer.GetAlpha() != alpha) e.text.canvasRenderer.SetAlpha(alpha);
                if (e.plate.canvasRenderer.GetAlpha() != alpha) e.plate.canvasRenderer.SetAlpha(alpha);
                if (!e.plate.enabled) e.plate.enabled = true;
                var plate = e.plate.rectTransform;
                var center = t.TransformPoint(bounds.center);
                if (plate.position != center) plate.position = center;
                if (RotationChanged(plate.rotation,t.rotation)) plate.rotation = t.rotation;
                if (plate.localScale != e.desiredScale) plate.localScale = e.desiredScale;
                if (plate.sizeDelta != (Vector2)bounds.size) plate.sizeDelta = bounds.size;
                e.wasCrowded = e.adjust; e.dirty = false; e.lastText = e.text.text;
            }
        }

        static void SetPrefix(Entry e,string prefix)
        {
            if ((e.arrowPrefix ?? "") == prefix) return;
            e.arrowPrefix = prefix.Length == 0 ? null : prefix;
            MaterText.Set(e.text, prefix + e.owner.CurrentHealth.ToString("F0"));
            e.text.ForceMeshUpdate();
        }

        static Rect WithGap(Rect rect, float gap)
            => Rect.MinMaxRect(rect.xMin - gap, rect.yMin - gap, rect.xMax + gap, rect.yMax + gap);

        public static string EdgePrefix(float actorScreenX, Rect safe)
            => actorScreenX < safe.xMin ? "← " : actorScreenX > safe.xMax ? "→ " : "";

        /// <summary>Deterministic placement in pixels; keeps the left-to-right order of a crowded row.</summary>
        public static Rect Place(Rect desired, Rect safe, IReadOnlyList<Rect> occupied, float gap)
        {
            var placed = desired;
            placed.x = Mathf.Clamp(placed.x, safe.xMin, Mathf.Max(safe.xMin, safe.xMax - placed.width));
            placed.y = Mathf.Clamp(placed.y, safe.yMin, Mathf.Max(safe.yMin, safe.yMax - placed.height));
            for (int pass = 0; pass <= occupied.Count; pass++)
            {
                bool moved = false;
                for (int i = 0; i < occupied.Count; i++)
                {
                    var other = occupied[i];
                    if (!WithGap(other, gap).Overlaps(placed)) continue;
                    float right = other.xMax + gap;
                    if (right + placed.width <= safe.xMax) placed.x = right;
                    else placed.y = other.yMax + gap + placed.height <= safe.yMax
                        ? other.yMax + gap : Mathf.Max(safe.yMin, other.yMin - gap - placed.height);
                    moved = true;
                }
                if (!moved) break;
            }
            return placed;
        }

        // Use the same measured glyph envelope for both placement and native backing.
        // Padding scales with the font rather than adding twelve world-space units.
        public static Bounds BackingBounds(TMP_Text text)
        {
            var bounds = text.textBounds;
            float padding = Mathf.Max(.1f, text.fontSize * .08f);
            bounds.Expand(new Vector3(padding * 2, padding * 2, 0));
            return bounds;
        }

        static bool Project(Camera camera,Matrix4x4 matrix,Bounds bounds,out Rect result)
        {
            Vector3 a = camera.WorldToScreenPoint(matrix.MultiplyPoint3x4(new Vector3(bounds.min.x,bounds.min.y,0)));
            Vector3 b = camera.WorldToScreenPoint(matrix.MultiplyPoint3x4(new Vector3(bounds.min.x,bounds.max.y,0)));
            Vector3 c = camera.WorldToScreenPoint(matrix.MultiplyPoint3x4(new Vector3(bounds.max.x,bounds.min.y,0)));
            Vector3 d = camera.WorldToScreenPoint(matrix.MultiplyPoint3x4(new Vector3(bounds.max.x,bounds.max.y,0)));
            result = Rect.MinMaxRect(Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x)),
                Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y)),
                Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x)),
                Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y)));
            return a.z > 0 && b.z > 0 && c.z > 0 && d.z > 0 && result.width > .01f && result.height > .01f;
        }
    }
}
