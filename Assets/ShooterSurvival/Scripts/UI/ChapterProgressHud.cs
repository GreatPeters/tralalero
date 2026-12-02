using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A quiet campaign route driven by real chapter progress. Exact records remain in Settings.
public sealed class ChapterProgressHud : MonoBehaviour
{
    public const string ObjectName = "ChapterProgressHud";
    private static readonly Color Done = new(.37f, .83f, .69f), Future = new(.78f, .84f, .84f),
        Ink = new(.04f, .10f, .15f, .70f);
    private readonly Image[] nodes = new Image[8];
    private Image fill;
    private RectTransform marker;
    private TextMeshProUGUI percentageLabel;
    private int lastPercentage = -1;
    private bool percentageVisible;
    private Vector2 percentageOffset = new(0f, -6f);
    private Vector2 percentageSize = new(92f, 36f);
    private CanvasScript canvas;
    private ChapterProgression progression;
    private PlayerScript player;
    private readonly ChapterRunProgress progress = new();
    private bool wasRunning;
    private (float progress,int chapter,int stage,int floor,bool completed,string locale,Rect safe,float scale, Rect parent) rendered;
    private bool renderValid;
    private Canvas layoutCanvas;

    public static ChapterProgressHud Create(CanvasScript canvas)
    {
        if (canvas == null) return null;
        var existing = canvas.transform.Find(ObjectName);
        if (existing != null) return existing.GetComponent<ChapterProgressHud>();
        var root = new GameObject(ObjectName, typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        var rect = (RectTransform)root.transform;
        // Left margin below health, clear of right-side chapter objectives and pause gear.
        rect.anchorMin = new Vector2(0, .37f); rect.anchorMax = new Vector2(0, .72f);
        rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(74, 0);
        rect.anchoredPosition = new Vector2(48, 0);
        var hud = root.AddComponent<ChapterProgressHud>();
        hud.canvas = canvas;
        hud.group = root.AddComponent<CanvasGroup>();
        hud.group.alpha = 0f; hud.group.blocksRaycasts = false; hud.group.interactable = false;
        hud.Build(rect);
        return hud;
    }

    private void Build(RectTransform root)
    {
        var line = Make<Image>(root, "RouteShadow", .43f, .07f, .57f, .93f);
        line.color = Ink; line.raycastTarget = false;
        var rail = Make<Image>(root, "Route", .475f, .07f, .525f, .93f);
        rail.color = Future; rail.raycastTarget = false;
        fill = Make<Image>(rail.rectTransform, "Travelled", 0, 0, 1, 0);
        fill.color = Done; fill.raycastTarget = false;
        for (int i = 0; i < nodes.Length; i++)
        {
            float y = .07f + .86f * (i + 1) / 5f;
            var node = Make<Image>(root, "Chapter" + (i + 1), .5f, y, .5f, y);
            node.rectTransform.sizeDelta = new Vector2(40, 40);
            node.sprite = Circle(); node.raycastTarget = false;
            var inner = Make<Image>(node.rectTransform, "Destination", .16f, .16f, .84f, .84f);
            inner.sprite = Circle(); inner.color = Ink; inner.raycastTarget = false;
            var number = Make<TextMeshProUGUI>(node.rectTransform, "Number", 0, 0, 1, 1);
            Style(number, (i + 1).ToString(), 24); number.color = Color.white;
            nodes[i] = node;
        }
        var ring = Make<Image>(root, "SharkMarker", .5f, .07f, .5f, .07f);
        marker = ring.rectTransform; marker.sizeDelta = new Vector2(68, 68);
        ring.sprite = Circle(); ring.color = new Color(1f, .88f, .49f); ring.raycastTarget = false;
        var inset = Make<Image>(marker, "Inset", .08f, .08f, .92f, .92f);
        inset.sprite = Circle(); inset.color = new Color(.08f, .21f, .28f); inset.raycastTarget = false;
        var portrait = Make<Image>(marker, "Shark", .13f, .13f, .87f, .87f);
        var catalog = Resources.Load<CosmeticVisualCatalog>("Cosmetics/Catalog");
        if (catalog != null)
            portrait.sprite = catalog.Find(CosmeticService.Current.Equipped(CosmeticSlot.Skin).visualKey)?.icon;
        portrait.preserveAspect = true; portrait.raycastTarget = false;
        if (portrait.sprite == null) { portrait.sprite = Circle(); portrait.color = Done; }

        percentageLabel = Make<TextMeshProUGUI>(marker, "ChapterPercent", .5f, 0f, .5f, 0f);
        Style(percentageLabel, "0%", 26f);
        percentageLabel.color = Color.white;
        percentageLabel.fontStyle = FontStyles.Bold;
        percentageLabel.enableAutoSizing = true;
        percentageLabel.fontSizeMin = 22f; percentageLabel.fontSizeMax = 26f;
        percentageLabel.textWrappingMode = TextWrappingModes.NoWrap;
        percentageLabel.overflowMode = TextOverflowModes.Truncate;
        var percentMaterial = Resources.Load<Material>("UI/ArtCraft20261015/TextWhite");
        if (percentMaterial != null) percentageLabel.fontSharedMaterial = percentMaterial;
        percentageLabel.enabled = false;
        ConfigurePercentagePlacement(marker, percentageOffset, percentageSize);
    }

    // The final HUD composition can bind the same label below an exact icon.
    // This only moves this owned text, never the icon or gameplay progress.
    public void ConfigurePercentagePlacement(RectTransform icon, Vector2 offset, Vector2 size)
    {
        if (percentageLabel == null || icon == null || icon.gameObject.scene != gameObject.scene) return;
        percentageOffset = offset;
        percentageSize = new Vector2(Mathf.Max(76f, size.x), Mathf.Max(32f, size.y));
        renderValid=false;
        var rect = percentageLabel.rectTransform;
        if (icon == rect || icon.IsChildOf(rect)) return;
        rect.SetParent(icon, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
        rect.pivot = new Vector2(.5f, 1f);
        rect.anchoredPosition = percentageOffset;
        rect.sizeDelta = percentageSize;
        rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
        percentageLabel.enabled = percentageVisible;
    }

    public static int ChapterPercent(float fraction, bool completed)
    {
        if (completed) return 100;
        if (float.IsNaN(fraction) || float.IsInfinity(fraction)) return 0;
        // Route proximity is not completion. Keep 100 exclusively for Completed.
        return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(fraction) * 100f), 0, 99);
    }

    private static T Make<T>(RectTransform parent, string name, float x0, float y0, float x1, float y1) where T : Component
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(x0, y0); rect.anchorMax = new Vector2(x1, y1); rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect.gameObject.AddComponent<T>();
    }

    private static void Style(TMP_Text text, string value, float size)
    {
        var font = Resources.Load<TMP_FontAsset>("UI/CoastalRoundedJua SDF");
        if (font != null) text.font = font;
        MaterText.Set(text, value); text.fontSize = size; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
    }

    private static Sprite circle;
    private static Sprite Circle()
    {
        if (circle != null) return circle;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Progress node", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size * .5f, size * .5f));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(size * .5f - d)));
            }
        tex.SetPixels32(px); tex.Apply(false, true);
        circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
        return circle;
    }

    private CanvasGroup group;
    private float nextMeasure;

    private void Update()
    {
        if (canvas == null) return;
        if (progression == null) progression = canvas.GetComponent<ChapterProgression>();
        if (progression == null) progression = FindFirstObjectByType<ChapterProgression>();
        if (player == null) player = FindFirstObjectByType<PlayerScript>();
        bool running = TimeManager.isGameRunning && !CanvasScript.isGameOver;
        if (running && !wasRunning && progression != null && progression.Elapsed < .5f) { progress.Reset(); nextMeasure = 0f;
            var catalog = Resources.Load<CosmeticVisualCatalog>("Cosmetics/Catalog");
            var portrait = marker.Find("Shark").GetComponent<Image>();
            var icon = catalog != null ? catalog.Find(CosmeticService.Current.Equipped(CosmeticSlot.Skin).visualKey)?.icon : null;
            if (icon != null) { portrait.sprite = icon; portrait.color = Color.white; } }
        if (!running && wasRunning) SaveCurrentBest();
        wasRunning = running;
        bool completed = progression != null && progression.Completed;
        percentageVisible = running || completed;
        if (group != null) group.alpha = percentageVisible ? 1f : 0f;
        if (percentageLabel != null && percentageLabel.enabled != percentageVisible) percentageLabel.enabled = percentageVisible;
        if (!running && !completed) return;
        if (Time.unscaledTime >= nextMeasure || completed)
        {
            nextMeasure = Time.unscaledTime + .25f;
            if (completed) progress.Complete();
            else if (ChapterRunProgress.TryMeasure(progression, player, out var reading)) progress.Update(reading, false);
        }
        Render(progression != null ? progression.chapter : 1, progress.Value);
        if (completed) SaveCurrentBest();
    }

    private void Render(int chapter, float value)
    {
        chapter = Mathf.Clamp(chapter, 1, 5);
        if(!layoutCanvas)layoutCanvas=GetComponentInParent<Canvas>();
        var director=player?Chapter45Director.For(player):null;
        int floor=director && director.chapter==chapter && director.route && director.route.segments!=null &&
            director.CurrentSegment>=0 && director.CurrentSegment<director.route.segments.Length?director.CurrentFloor:0;
        var key=(value,chapter,progression?progression.RunStage.Index:-1,floor,progression && progression.Completed,
            MaterText.Language,SelectedHudLayout.Safe,layoutCanvas?layoutCanvas.scaleFactor:1f,((RectTransform)transform.parent).rect);
        if(renderValid && rendered.Equals(key))return;
        renderValid=true; rendered=key;
        for (int i = 0; i < nodes.Length; i++)
        {
            int n = i + 1;
            nodes[i].color = n < chapter || n == chapter && value >= 1f ? Done : Future;
        }
        float campaign = CampaignPosition(chapter, value);
        fill.rectTransform.anchorMax = new Vector2(1, campaign);
        marker.anchorMin = marker.anchorMax = new Vector2(.5f, Mathf.Lerp(.07f, .93f, campaign));
        marker.anchoredPosition = Vector2.zero;
        int percent = ChapterPercent(value, progression != null && progression.Completed);
        if (percentageLabel != null && percent != lastPercentage)
        {
            lastPercentage = percent;
            MaterText.SetFormat(percentageLabel, "{0}%", percent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        var chapterCaption = FullUIHudChapterCaption.Refresh((RectTransform)transform, percentageLabel, progression, player);
        FullUIHudPresentation.ChapterRoute((RectTransform)transform, nodes, fill, marker, percentageLabel, chapter, value, chapterCaption, progression != null && progression.Completed);
    }

    public static float CampaignPosition(int chapter, float value)
        => (Mathf.Clamp(chapter, 1, 5) - 1 + Mathf.Clamp01(value)) / 5f;

    public void SaveCurrentBest()
    {
        if (progression != null) ChapterRunProgress.SaveBestIfHigher(progression.RunStage.Chapter>0?progression.RunStage:CampaignProgress.Stage(progression.chapter), progress.Value);
    }

    private void OnApplicationPause(bool paused) { if (paused) SaveCurrentBest(); }
    private void OnDisable()
    {
        renderValid=false;
        percentageVisible = false;
        if (percentageLabel != null) percentageLabel.enabled = false;
    }

    private void OnDestroy()
    {
        SaveCurrentBest();
        // A later HUD composition may parent the owned text outside this root.
        if (percentageLabel != null && !percentageLabel.transform.IsChildOf(transform))
            Destroy(percentageLabel.gameObject);
    }
}
