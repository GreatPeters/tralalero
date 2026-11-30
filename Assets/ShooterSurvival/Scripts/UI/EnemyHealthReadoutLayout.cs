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
            public Transform Actor => owner ? owner.transform : mover ? mover.transform : null;
            public bool Alive => owner ? !owner.IsDead : mover && mover.Health > 0;
            public float Health => owner ? owner.CurrentHealth : mover ? mover.Health : 0f;
            public TextMeshProUGUI text;
            public Image trafficBacking;
            public Vector3 position, scale;
            public Rect screen;
            public bool adjust, edgeMarked;
        }

        static readonly List<Entry> entries = new();
        static readonly List<Entry> visible = new();
        static readonly List<Entry> crowded = new();
        static readonly List<Rect> occupied = new();
        static int laidOutFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { entries.Clear(); visible.Clear(); crowded.Clear(); occupied.Clear(); laidOutFrame = -1; }

        public static void Register(EnemyScript_space owner, TextMeshProUGUI text)
        {
            if (text == null) return;
            // Numeric-only readouts bypass MaterText glyph preparation. Clamp mesh
            // padding to this atlas gutter once, without changing its material.
            MaterTextFontSupport.EnsureCharacters(text, "0");
            entries.Add(new Entry { owner = owner, text = text,
                trafficBacking = owner.GetComponent<HighwayVehicleEnemy>() ? TrafficBacking(text, "Health contrast") : null,
                position = text.transform.localPosition, scale = text.transform.localScale });
        }

        public static void Register(HighwayRevisionMover mover, TextMeshProUGUI text)
        {
            if (!mover || !text) return;
            MaterTextFontSupport.EnsureCharacters(text, "0");
            entries.Add(new Entry { mover = mover, text = text, trafficBacking = TrafficBacking(text, "HP backing"),
                position = text.transform.localPosition, scale = text.transform.localScale });
        }

        public static void Update(PlayerScript player)
        {
            if (laidOutFrame == Time.frameCount) return;
            laidOutFrame = Time.frameCount;
            var camera = Camera.main;
            if (camera == null || player == null) return;
            visible.Clear();
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                if (entry.Actor == null || entry.text == null) { entries.RemoveAt(i); continue; }
                var text = entry.text;
                if (entry.edgeMarked)
                {
                    MaterText.Set(text, entry.Health.ToString("F0"));
                    entry.edgeMarked = false;
                }
                text.transform.localPosition = entry.position;
                text.transform.localScale = entry.scale;
                // World health and its native backing face the actual gameplay camera.
                // Keep left/right text arrows horizontal without moving the actor or camera.
                text.transform.rotation = camera.transform.rotation;
                entry.adjust = false;
                if (!entry.Alive || !entry.Actor.gameObject.activeInHierarchy ||
                    !text.enabled || !text.gameObject.activeInHierarchy) continue;
                Vector3 delta = entry.Actor.position - player.transform.position;
                if (delta.sqrMagnitude > 65 * 65 || Mathf.Abs(delta.y) > 4 ||
                    Vector3.Dot(delta, player.transform.forward) < -3) continue;
                if (text.havePropertiesChanged || text.textInfo.characterCount == 0) text.ForceMeshUpdate();
                if (!Project(camera, text, out entry.screen) || entry.screen.height < 8) continue;
                var viewport = camera.pixelRect;
                // Keep a directional number for a nearby actor crossing the side edge.
                if (entry.screen.xMax < viewport.xMin - viewport.width * .5f ||
                    entry.screen.xMin > viewport.xMax + viewport.width * .5f ||
                    entry.screen.yMax < viewport.yMin || entry.screen.yMin > viewport.yMax) continue;
                visible.Add(entry);
            }

            Rect screen = camera.pixelRect;
            // The narrow left progress rail must not run through a clamped health number.
            Rect safe = Rect.MinMaxRect(screen.xMin + screen.width * .08f, screen.yMin + 16,
                screen.xMax - 16, screen.yMax - 16);
            for (int i = 0; i < visible.Count; i++)
            {
                var a = visible[i];
                a.adjust |= a.screen.xMin < safe.xMin || a.screen.xMax > safe.xMax;
                for (int j = i + 1; j < visible.Count; j++)
                    if (WithGap(a.screen, 8).Overlaps(visible[j].screen))
                        a.adjust = visible[j].adjust = true;
            }
            crowded.Clear();
            foreach (var entry in visible) if (entry.adjust) crowded.Add(entry);
            crowded.Sort((a, b) => a.screen.center.x.CompareTo(b.screen.center.x));
            occupied.Clear();
            foreach (var entry in visible) if (!entry.adjust) occupied.Add(entry.screen);
            foreach (var entry in crowded)
            {
                string prefix = entry.trafficBacking ? "" : EdgePrefix(camera.WorldToScreenPoint(entry.Actor.position).x, safe);
                if (prefix.Length > 0)
                {
                    MaterText.Set(entry.text, prefix + entry.Health.ToString("F0"));
                    entry.edgeMarked = true;
                    entry.text.ForceMeshUpdate();
                    if (!Project(camera, entry.text, out entry.screen)) continue;
                }
                // Only crowded labels are reduced; distant labels are never enlarged.
                float maximumWidth = Mathf.Min(screen.width * .14f, 140)
                    + (prefix.Length > 0 ? screen.width * .04f : 0);
                float factor = Mathf.Min(1, maximumWidth / entry.screen.width);
                entry.text.transform.localScale = entry.scale * factor;
                if (!Project(camera, entry.text, out var authored)) continue;
                Rect placed = Place(authored, safe, occupied, 16);
                Vector3 pivot = camera.WorldToScreenPoint(entry.text.transform.position);
                Vector2 offset = placed.center - authored.center;
                entry.text.transform.position += camera.ScreenToWorldPoint(pivot + new Vector3(offset.x, offset.y, 0))
                    - camera.ScreenToWorldPoint(pivot);
                if (Project(camera, entry.text, out var actual)) occupied.Add(actual);
            }
        }

        static Image TrafficBacking(TMP_Text text, string name)
        {
            var plate = text.transform.parent.Find(name)?.GetComponent<Image>();
            if (plate) plate.color = new Color32(8, 14, 22, 235);
            return plate;
        }

        // After the chase camera, vehicle billboards and crowd layout have all moved for this frame.
        public static void FinishTrafficLabels(PlayerScript player)
        {
            var camera = Camera.main;
            if (!camera || !player) return;
            var screen = camera.pixelRect;
            var safe = Screen.safeArea;
            var interior = Rect.MinMaxRect(Mathf.Max(screen.xMin, safe.xMin) + 2f, Mathf.Max(screen.yMin, safe.yMin) + 2f,
                Mathf.Min(screen.xMax, safe.xMax) - 2f, Mathf.Min(screen.yMax, safe.yMax) - 2f);
            foreach (var entry in entries)
            {
                var plate = entry.trafficBacking;
                var text = entry.text;
                if (!plate || !text || !text.isActiveAndEnabled || !entry.Alive) continue;
                var actor = entry.Actor.position;
                var point = camera.WorldToScreenPoint(actor);
                if (text.havePropertiesChanged) text.ForceMeshUpdate();
                bool show = Vector3.Dot(actor - player.transform.position, player.transform.forward) > 1f
                    && point.z > camera.nearClipPlane && interior.Contains(point)
                    && Project(camera, text, out var rect) && interior.Contains(rect.min) && interior.Contains(rect.max);
                text.canvasRenderer.SetAlpha(show ? 1f : 0f);
                plate.canvasRenderer.SetAlpha(show ? 1f : 0f);
                if (!show) continue;
                plate.enabled = true;
                var bounds = BackingBounds(text);
                plate.rectTransform.SetPositionAndRotation(text.transform.TransformPoint(bounds.center), text.transform.rotation);
                plate.rectTransform.localScale = text.transform.localScale;
                plate.rectTransform.sizeDelta = new Vector2(bounds.size.x, bounds.size.y);
            }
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
                foreach (var other in occupied)
                {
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

        static bool Project(Camera camera, TMP_Text text, out Rect result)
        {
            Bounds bounds = BackingBounds(text);
            Vector3 a = camera.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(bounds.min.x, bounds.min.y, 0)));
            Vector3 b = camera.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(bounds.min.x, bounds.max.y, 0)));
            Vector3 c = camera.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(bounds.max.x, bounds.min.y, 0)));
            Vector3 d = camera.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(bounds.max.x, bounds.max.y, 0)));
            result = Rect.MinMaxRect(Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x)),
                Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y)),
                Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x)),
                Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y)));
            return a.z > 0 && b.z > 0 && c.z > 0 && d.z > 0 && result.width > .01f && result.height > .01f;
        }
    }
}
