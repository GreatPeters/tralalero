using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Reviewed market, road, boss and base HUD subset; other combat owners retain native presentation.
// Display-only methods from the R101/R106/R108/R109-verified clone.
public static class FullUIHudPresentation
{
    static readonly Vector2 Center = Vector2.one * .5f;

    public static void Damage(Image panel, TMP_Text amount, TMP_Text cause)
    {
        if (!FullUIHybridArt.Apply(panel, "button-danger")) return;
        // Keep the exact outer rect: the directional pad reserves it even at alpha zero.
        Box(amount.rectTransform, .08f, .40f, .92f, .80f);
        Box(cause.rectTransform, .08f, .16f, .92f, .40f);
        amount.enableAutoSizing = cause.enableAutoSizing = true;
        amount.fontSizeMin = 24; amount.fontSizeMax = 44;
        cause.fontSizeMin = 14; cause.fontSizeMax = 26;
        amount.textWrappingMode = cause.textWrappingMode = TextWrappingModes.NoWrap;
        FullUIHudArt.Text(amount, Color.white);
        FullUIHudArt.Text(cause, Color.white);
            ChoiceReferencePresentation.Damage(panel,amount,cause);
    }

    public static void MarketTimerCaption(TMP_Text seconds)
    {
        if(ChoiceReferencePresentation.Active){ChoiceReferencePresentation.MarketCaption(seconds);return;}
        if (seconds == null || !(seconds.transform.parent is RectTransform back)) return;
        var clock = back.Find("Native timer stopwatch") as RectTransform;
        if (clock == null) return;
        float width = Mathf.Max(1, back.rect.width), height = Mathf.Max(1, back.rect.height);
        float side = height * .47f, gap = 12f;
        float textWidth = Mathf.Min(width * .88f - side - gap,
            Mathf.Max(1, seconds.GetPreferredValues(seconds.text).x + 8f));
        float start = (width - side - gap - textWidth) * .5f;
        Box(clock, start / width, .445f, (start + side) / width, .915f);
        Box(seconds.rectTransform, (start + side + gap) / width, .47f,
            (start + side + gap + textWidth) / width, .89f);
    }

    public static void Market(Image banner, TMP_Text caption, RectTransform timer, TMP_Text seconds, Image fill)

    {

        if (FullUIHudArt.Apply(banner, "warning-banner") && caption != null)
        {
            FullUIHudArt.Text(caption, Color.white);
            var megaphone = Resources.Load<Sprite>("UI/Notice20261019/NoticeIcon");
            if (megaphone != null)
            {
                var icon = banner.transform.Find("Market announcement icon")?.GetComponent<Image>();
                if (icon == null)
                {
                    icon = new GameObject("Market announcement icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    icon.transform.SetParent(banner.transform, false);
                }
                icon.sprite = megaphone; icon.type = Image.Type.Simple;
                icon.preserveAspect = true; icon.raycastTarget = false;
                Box(icon.rectTransform, .018f, .08f, .155f, .92f);
            }
            Box(caption.rectTransform, megaphone != null ? .17f : .07f, .20f, .94f, .80f);
            caption.enableAutoSizing = true; caption.fontSizeMin = 24f; caption.fontSizeMax = 44f;
            caption.textWrappingMode = TextWrappingModes.Normal;
        }

        var back = timer != null ? timer.Find("Back")?.GetComponent<Image>() : null;

        if (!FullUIHudArt.Apply(back, "navy-strip") || seconds == null || fill == null) return;

        // Native progress remains driven by the event owner; only its envelope,

        // readable caption and rounded track change to match B14.

        timer.sizeDelta = new Vector2(780, 132);

        Box(back.rectTransform, 0, 0, 1, 1);

        // Reuse the approved separate stopwatch icon. The countdown stays native TMP.
        var clockSprite = Resources.Load<Sprite>("UI/FullUIHybrid20261029/Bonus/stopwatch");
        if (clockSprite != null)
        {
            var clock = new GameObject("Native timer stopwatch", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            clock.transform.SetParent(back.transform, false); clock.raycastTarget = false;
            clock.sprite = clockSprite; clock.preserveAspect = true; clock.type = Image.Type.Simple;
            Box(clock.rectTransform, .065f, .44f, .14f, .91f);
            Box(seconds.rectTransform, .155f, .47f, .94f, .89f);
        }
        else Box(seconds.rectTransform, .06f, .47f, .94f, .89f);

        FullUIHudArt.Text(seconds, Color.white);

        seconds.enableAutoSizing = true; seconds.fontSizeMin = 20; seconds.fontSizeMax = 32;

        seconds.textWrappingMode = TextWrappingModes.NoWrap;

        var track = new GameObject("Native timer track", typeof(RectTransform), typeof(Image)).GetComponent<Image>();

        track.transform.SetParent(back.transform, false); track.transform.SetAsFirstSibling();

        track.raycastTarget = false; track.sprite = HarborSettingsStyle.Rounded;

        track.type = Image.Type.Sliced; track.color = new Color(.04f, .11f, .20f, 1);

        Box(track.rectTransform, .055f, .17f, .945f, .39f);

        fill.rectTransform.SetParent(track.transform, false);

        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;

        fill.rectTransform.offsetMin = new Vector2(3, 3); fill.rectTransform.offsetMax = new Vector2(-3, -3);

        fill.sprite = HarborSettingsStyle.Rounded; fill.preserveAspect = false;

        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0;

        fill.color = new Color(1, .77f, .08f, 1);

            ChoiceReferencePresentation.Market(banner,caption,timer,seconds,fill);
    }

    public static Vector2 DifficultyContentInset() => FullUIHudArt.Get("navy-strip") != null ? new Vector2(36f, 26f) : new Vector2(18f, 10f);

    public static void Difficulty(Button badge, Button tooltip, TMP_Text caption, CampaignDifficulty difficulty, params TMP_Text[] explanation)
    {
        FullUIDifficultyIllustrations.Apply(badge, caption, difficulty);
        if (tooltip != null && FullUIHudArt.Apply(tooltip.targetGraphic as Image, "navy-strip"))
        {
            ((Image)tooltip.targetGraphic).pixelsPerUnitMultiplier = 2.5f;
            if (KoreanConceptStyle.Active) KoreanConceptStyle.Paper((Image)tooltip.targetGraphic);
            foreach (var label in explanation) FullUIHudArt.Text(label, KoreanConceptStyle.Active ? KoreanConceptStyle.Ink : Color.white);
        }
        // Existing tooltip scroll/height measurement and pointer ownership remain untouched.
            if(tooltip!=null)ChoiceReferencePresentation.Tooltip(tooltip.transform);
    }

    public static float BelowTopHud(Canvas canvas, float previousTop, bool reserveDifficulty = true)

    {

        if (canvas == null || !TopHudReady()) return previousTop;

        TopRowRects(canvas, out var weapon, out _, out var route, out _);

        float scale = Mathf.Max(.01f, canvas.scaleFactor);

        float bottom = SelectedHudLayout.TopBottom;

        // Exactly this canvas's existing owner. Normal mode stays hidden; no

        // global scan or visibility override, and the badge excludes itself.

        var difficulty = reserveDifficulty ? canvas.transform.Find(DifficultyHud.ObjectName)?.GetComponent<DifficultyHud>() : null;

        if (difficulty != null && difficulty.IsVisible)

            bottom = Mathf.Min(bottom, DifficultyHud.CalculateBadgeRect(Safe(), Mathf.Max(scale, .64f), bottom).yMin - 12f * scale);

        return Mathf.Min(previousTop, bottom);

    }

    static readonly string[] topHudKeys = { "status-strip", "navy-strip", "control-idle", "control-selected" };
    public static bool TopHudReady()

    {

        // All parts of the top composition move together or retain native layout.

        bool ready = true;

        foreach (string key in topHudKeys)

            ready &= FullUIHudArt.Get(key) != null;

        return ready;

    }

    static void TopRowRects(Canvas canvas, out Rect weapon, out Rect speed, out Rect route, out Rect mode)
    {
        weapon = SelectedHudLayout.Weapon; speed = SelectedHudLayout.Speed;
        route = SelectedHudLayout.Route; mode = SelectedHudLayout.Mode;
    }

    static Rect Safe() => Screen.safeArea.width > 0 && Screen.safeArea.height > 0

        ? Screen.safeArea : new Rect(0, 0, Screen.width, Screen.height);

    static void Box(RectTransform rect, float x0, float y0, float x1, float y1)

    {

        if (rect == null) return;

        rect.anchorMin = new Vector2(x0, y0); rect.anchorMax = new Vector2(x1, y1);

        rect.offsetMin = rect.offsetMax = Vector2.zero;

    }


    public static void RoadNearMiss(TMP_Text caption)
    {
        if (caption == null) return;
        caption.color = new Color(.1f, .85f, 1f, 1f);
        caption.enableAutoSizing = true; caption.fontSizeMin = 32f; caption.fontSizeMax = 110f;
        caption.textWrappingMode = TextWrappingModes.NoWrap;
        var outline = caption.GetComponent<FullUIHudNearMissOutline>() ?? caption.gameObject.AddComponent<FullUIHudNearMissOutline>();
        outline.Configure(caption);
    }

    public static void RoadNews(RectTransform strip, TMP_Text ticker)

    {

        if (strip == null || !FullUIHudArt.Apply(strip.GetComponent<Image>(), "navy-strip")) return;

        var viewport = strip.Find("Ticker viewport")?.GetComponent<Image>();

        if (viewport != null) viewport.color = Color.clear;

        FullUIHudArt.Text(ticker, Color.white);

        var captionObject = strip.Find("News label");

        if (captionObject != null && captionObject.TryGetComponent<TMP_Text>(out var caption))
        {
            FullUIHudArt.Text(caption, Color.white);
            caption.enableAutoSizing = true; caption.fontSizeMin = 18f; caption.fontSizeMax = 42f;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
        }

        var megaphone = Resources.Load<Sprite>("UI/Notice20261019/NoticeIcon");
        if (megaphone != null && captionObject != null)
        {
            var icon = strip.Find("News announcement icon")?.GetComponent<Image>();
            if (icon == null)
            {
                icon = new GameObject("News announcement icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(strip, false);
            }
            icon.sprite = megaphone; icon.preserveAspect = true; icon.raycastTarget = false;
            icon.rectTransform.sizeDelta = new Vector2(50, 56);
            icon.rectTransform.anchoredPosition = new Vector2(-485, 0);
            var captionRect = captionObject.GetComponent<RectTransform>();
            captionRect.sizeDelta = new Vector2(72, 62); captionRect.anchoredPosition = new Vector2(-418, 0);
        }

        // The native RectMask2D, ticker offset/speed and expiry are retained.

            ChoiceReferencePresentation.News(strip);
    }

    public static void WorldCaption(TMP_Text label)

    {

        if (label == null) return;

        var preset = label.GetComponent<FullUIHudWorldCaption>() ?? label.gameObject.AddComponent<FullUIHudWorldCaption>();

        preset.Configure(label);

    }

    public static void Boss(RectTransform card, TMP_Text heading, TMP_Text title, TMP_Text hint, TMP_Text hp)
    {
        if (card == null || FullUIHudArt.Get("navy-strip") == null || FullUIHudArt.Get("warning-banner") == null) return;
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 160f);
        var inherited = card.GetComponent<Image>(); if (inherited != null) inherited.enabled = false;
        BossSurface(card, "Boss name and health surface", "navy-strip", .0f, .34f, 1f, 1f);
        BossSurface(card, "Boss phase and pattern surface", "warning-banner", .10f, .0f, .90f, .29f);
        var mark = card.Find("Boss emblem")?.GetComponent<Image>();
        if (mark == null) { mark = new GameObject("Boss emblem", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); mark.transform.SetParent(card, false); }
        mark.sprite = Resources.Load<Sprite>("UI/FullUIHybrid20261029/Hud/boss-skull");
        mark.enabled = mark.sprite != null; mark.preserveAspect = true; mark.raycastTarget = false;
        mark.color = new Color32(255, 92, 78, 255);
        Box(mark.rectTransform, .035f, .46f, .145f, .95f);
        Box(title.rectTransform, .175f, .66f, .70f, .95f);
        Box(hp.rectTransform, .71f, .66f, .955f, .95f);
        Box(card.Find("Boss HP track") as RectTransform, .175f, .46f, .955f, .60f);
        Box(heading.rectTransform, .13f, .025f, .34f, .27f);
        Box(hint.rectTransform, .36f, .025f, .875f, .27f);
        title.alignment = TextAlignmentOptions.MidlineLeft; hp.alignment = TextAlignmentOptions.MidlineRight;
        heading.fontSizeMax = 25; heading.fontSizeMin = 18;
        title.fontSizeMax = 36; title.fontSizeMin = 24;
        hint.fontSizeMax = 24; hint.fontSizeMin = 17;
        hp.fontSizeMax = 25; hp.fontSizeMin = 19;
        if (KoreanConceptStyle.Active)
        {
            KoreanConceptStyle.Skin(card.Find("Boss name and health surface").GetComponent<Image>(), "row");
            var warning = card.Find("Boss phase and pattern surface").GetComponent<Image>();
            KoreanConceptStyle.Skin(warning, "gold"); warning.pixelsPerUnitMultiplier = 3f;
            // The source emblem includes a dark disc: tinting its white skull ink
            // would remove the foreground contrast. Preserve the authored whites.
            mark.color = Color.white;
        }
        foreach (var label in new[] { heading, title, hint, hp }) FullUIHudArt.Text(label, KoreanConceptStyle.Active ? KoreanConceptStyle.Ink : Color.white);
            ChoiceReferencePresentation.Boss(card,heading,title,hint,hp);
    }

    static void BossSurface(RectTransform card, string name, string skin, float x0, float y0, float x1, float y1)
    {
        var image = card.Find(name)?.GetComponent<Image>();
        if (image == null) { image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>(); image.transform.SetParent(card, false); }
        FullUIHudArt.Apply(image, skin); image.raycastTarget = false; Box(image.rectTransform, x0, y0, x1, y1); image.transform.SetAsFirstSibling();
    }

    public static void CounterAndPause(TMP_Text score, GameObject pause)

    {

        // Keep the existing score value, pop animation and visibility owner.

        WorldCaption(score);

        // The existing pause face contains its icon. Keep it until a verified

        // separate pause glyph is available; a blank face would erase the action.

    }

    public static bool Status(Transform owner, TMP_Text hp, Image fill, TMP_Text attack)

    {

        if (!TopHudReady()) return false;

        if (FullUIHudTopBar.TryLayout(owner, hp, fill, attack)) return true;

        if (owner == null || hp == null || attack == null || fill == null) return false;

        var card = owner.Find("HealthCard") as RectTransform;

        if (card == null || hp.transform.parent != card || attack.transform.parent != card ||

            !FullUIHudArt.Apply(card.GetComponent<Image>(), "status-strip")) return false;

        var canvas = card.GetComponentInParent<Canvas>();

        if (canvas == null) return false;

        float scale = Mathf.Max(.01f, canvas.scaleFactor); var safe = Safe();

        float margin = 12f * scale, height = Mathf.Min(100f * scale, safe.height * .16f);

        PlaceScreen(card, canvas, new Rect(safe.xMin + margin, safe.yMax - margin - height,

            Mathf.Max(1, safe.width * .80f - margin), height));

        Box(card.Find("Heart") as RectTransform, .025f, .30f, .105f, .91f);

        Box(card.Find("HealthLabel") as RectTransform, .11f, .44f, .25f, .91f);

        Box(hp.rectTransform, .25f, .42f, .60f, .93f);

        Box(card.Find("Sword") as RectTransform, .64f, .21f, .73f, .86f);

        Box(card.Find("AttackLabel") as RectTransform, .74f, .53f, .98f, .91f);

        Box(attack.rectTransform, .74f, .09f, .98f, .55f);

        Box(card.Find("HealthTrack") as RectTransform, .035f, .10f, .61f, .29f);

        foreach (string name in new[] { "HealthLabel", "AttackLabel" })

        {

            var child = card.Find(name);

            if (child != null && child.TryGetComponent<TMP_Text>(out var label)) FullUIHudArt.Text(label, FullUIHudArt.Ink);

        }

        fill.color = new Color(.12f, .84f, .35f);

        FullUIHudArt.Text(hp, FullUIHudArt.Ink); FullUIHudArt.Text(attack, FullUIHudArt.Ink);

        return true;

    }

    public static bool Weapon(Image surface, TMP_Text label, Sprite original, bool rapid)
        => SelectedHudLayout.WeaponFace(surface, label, original, rapid);

    public static bool Control(Image surface, TMP_Text label, bool selected)
        => SelectedHudLayout.SpeedFace(surface, label, selected);

    public static bool ControlLayout(RectTransform rect, Canvas canvas, bool weapon)

    {

        if (rect == null || canvas == null || !TopHudReady()) return false;

        TopRowRects(canvas, out var weaponRect, out var speedRect, out _, out _);

        PlaceScreen(rect, canvas, weapon ? weaponRect : speedRect);

        return true;

    }

    public static bool RunMode(RectTransform rect, Canvas canvas)

    {

        if (!Application.isPlaying || !TimeManager.isGameRunning || CanvasScript.isGameOver ||

            rect == null || canvas == null || rect.parent != canvas.transform || !TopHudReady()) return false;

        TopRowRects(canvas, out _, out _, out _, out var modeRect);

        PlaceScreen(rect, canvas, modeRect);
        HudReferencePresentation.Mode(rect);

        return true;

    }

    public static void ChapterRoute(RectTransform root, Image[] nodes, Image fill,
        RectTransform marker, TMP_Text percent, int chapter, float fraction, TMP_Text caption = null, bool completed = false)
    {
        if (root == null || nodes == null || fill == null || marker == null || percent == null) return;
        SelectedHudLayout.Progress(root, nodes, fill, marker, percent, fraction, caption, completed);
    }

    static void PlaceScreen(RectTransform rect, Canvas canvas, Rect screen)

    {

        if (!(rect.parent is RectTransform parent)) return;

        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen.center, camera, out var local)) return;

        rect.anchorMin = rect.anchorMax = rect.pivot = Center;

        rect.anchoredPosition = local; rect.sizeDelta = screen.size / Mathf.Max(.01f, canvas.scaleFactor);

    }

    public static void Objective(GameObject panel, TMP_Text title, TMP_Text detail, bool adaptive = true, float textLeft = .04f)
    {
        if (panel == null || !FullUIHudArt.Apply(panel.GetComponent<Image>(), "navy-strip")) return;
        if (title != null) FullUIHudArt.Text(title, Color.white);
        if (detail != null) { FullUIHudArt.Text(detail, Color.white); detail.textWrappingMode = TextWrappingModes.Normal; FullUIKoreanNoticeWords.Apply(detail); }
        var rect = panel.transform as RectTransform;
        if (!adaptive || rect == null || title == null || detail == null)
        {
            if (title != null) Box(title.rectTransform, .035f, .54f, .965f, .93f);
            if (detail != null) Box(detail.rectTransform, .035f, .08f, .965f, .53f);
            return;
        }
        // Measure the actual localized, combined notice. The queue still owns
        // priority, content and expiry; only the sliced display grows downward.
        title.enableAutoSizing = true; title.fontSizeMin = 18; title.fontSizeMax = 32;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        detail.enableAutoSizing = false; detail.fontSize = 24;
        float width = Mathf.Max(1, rect.rect.width * (.96f - textLeft));
        float wanted = detail.GetPreferredValues(detail.textPreprocessor != null ? detail.textPreprocessor.PreprocessText(detail.text) : detail.text, width, float.PositiveInfinity).y;
        var canvas = rect.GetComponentInParent<Canvas>();
        float scale = canvas != null ? Mathf.Max(.001f, canvas.scaleFactor) : 1;
        float maximum = Mathf.Max(152, Screen.safeArea.height * .26f / scale);
        float height = Mathf.Clamp(wanted + 104, 152, maximum);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        // Reserve the painted inner rim above the live heading and below its detail.
        Box(title.rectTransform, textLeft, 1 - 62f / height, .96f, 1 - 30f / height);
        Box(detail.rectTransform, textLeft, 30f / height, .96f, 1 - 74f / height);
        if (wanted > height - 104) { detail.enableAutoSizing = true; detail.fontSizeMin = 18; detail.fontSizeMax = 24; }
            ChoiceReferencePresentation.Objective(panel,title,detail,adaptive);
    }

    public static void HoldoutControls(TMP_Text title, TMP_Text detail)
    {
        if (title == null || detail == null) return;
        Box(title.rectTransform, .05f, .50f, .95f, .82f);
        Box(detail.rectTransform, .05f, .18f, .95f, .49f);
        title.enableAutoSizing = detail.enableAutoSizing = true;
        title.fontSizeMin = 18; title.fontSizeMax = 32;
        detail.fontSizeMin = 14; detail.fontSizeMax = 26;
        title.textWrappingMode = detail.textWrappingMode = TextWrappingModes.NoWrap;
            ChoiceReferencePresentation.HoldoutControls(title,detail);
    }

    public static bool Holdout(RectTransform root, TMP_Text title, TMP_Text timer, TMP_Text stamp, bool cardinal = false)

    {

        if (root == null || !FullUIHudArt.Apply(root.GetComponent<Image>(), "warning-banner")) return false;

        if (cardinal)
        {
            root.GetComponent<Image>().color = Color.clear;
            var body = new GameObject("Hybrid timer body", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            body.transform.SetParent(root, false); body.raycastTarget = false;
            FullUIHudArt.Apply(body, "navy-strip"); Box(body.rectTransform, 0, 0, 1, .62f); body.transform.SetAsFirstSibling();
            var header = new GameObject("Hybrid survival header", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            header.transform.SetParent(root, false); header.raycastTarget = false;
            FullUIHudArt.Apply(header, "warning-banner"); Box(header.rectTransform, 0, .64f, 1, 1); header.transform.SetAsFirstSibling();
            Box(title.rectTransform, .08f, .68f, .92f, .94f);
            Box(timer.rectTransform, .41f, .25f, .62f, .57f);
            FullUIHudArt.Text(title, Color.white); FullUIHudArt.Text(timer, Color.white);
            title.enableAutoSizing = timer.enableAutoSizing = true;
            title.fontSizeMin = 18; title.fontSizeMax = 32;
            timer.fontSizeMin = 22; timer.fontSizeMax = 42;
            title.textWrappingMode = timer.textWrappingMode = TextWrappingModes.NoWrap;
            var track = root.Find("Track") as RectTransform; Box(track, .08f, .10f, .92f, .18f);
            for (int i = 0; i < 3; i++) Box(root.Find("Phase" + (i + 1)) as RectTransform, .08f + i * .025f, .34f, .095f + i * .025f, .43f);
            var clockSprite = Resources.Load<Sprite>("UI/FullUIHybrid20261029/Bonus/stopwatch");
            if (clockSprite != null)
            {
                var clock = new GameObject("Hybrid survival stopwatch", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                clock.transform.SetParent(root, false); clock.sprite = clockSprite; clock.preserveAspect = true; clock.raycastTarget = false;
                Box(clock.rectTransform, .33f, .27f, .40f, .57f);
            }
            if (stamp != null)
            {
                // Keep the native landing animation inside the banner envelope.
                Box(stamp.rectTransform.parent as RectTransform, .39f, .32f, .61f, .46f);
                Box(stamp.rectTransform, 0, 0, 1, 1);
                stamp.enableAutoSizing = true; stamp.fontSizeMin = 10; stamp.fontSizeMax = 32;
                stamp.textWrappingMode = TextWrappingModes.NoWrap;
                stamp.color = new Color(1, .83f, .25f);
            }
            ChoiceReferencePresentation.Holdout(root,title,timer,stamp,cardinal);return true;
        }
        // Preserve the native banner envelope and slide/urgent/stamp animation bounds.

        Box(title.rectTransform, .08f, .63f, .92f, .91f);

        Box(timer.rectTransform, .29f, .22f, .71f, .64f);

        FullUIHudArt.Text(title, Color.white); FullUIHudArt.Text(timer, Color.white);

        if (stamp != null) stamp.enableAutoSizing = true;

        ChoiceReferencePresentation.Holdout(root,title,timer,stamp,cardinal);return true;

    }

    public static void Direction(Button key, Image outline, TMP_Text arrow, bool selected, bool warning)

    {

        if (key == null || outline == null || FullUIHudArt.Get("direction-face") == null ||

            FullUIHudArt.Get("direction-selected") == null) return;

        if (!FullUIHudArt.Apply(key.targetGraphic as Image, "direction-face")) return;
        // Preserve native upcoming-door colors and pulse on a circular silhouette.
        outline.sprite = HarborSettingsStyle.Disc; outline.type = Image.Type.Simple; outline.preserveAspect = true;


        // The delivered sheet has no warning ring. Keep the owner's existing

        // orange pulsing outline (including its timing and upcoming direction).

        var selectedImage = key.transform.Find("Hybrid selected rim")?.GetComponent<Image>();

        if (selectedImage == null)

        {

            selectedImage = new GameObject("Hybrid selected rim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();

            selectedImage.transform.SetParent(key.transform, false); selectedImage.raycastTarget = false;

            Box(selectedImage.rectTransform, .05f, .05f, .95f, .95f);

        }

        FullUIHudArt.Apply(selectedImage, "direction-selected"); selectedImage.enabled = selected;

        var colors = key.colors;

        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;

        colors.pressedColor = new Color(.7f, .85f, 1f); key.colors = colors;

        FullUIHudArt.Text(arrow, Color.white);

            ChoiceReferencePresentation.Direction(key,outline,arrow,selected,warning);
            if(SelectedHudLayout.Korean) {
                var face=ApprovedControlGraphic.Ensure(key.transform,"Approved aim face",ApprovedControlGraphic.Shape.Face);
                SelectedHudLayout.Box(face.rectTransform,0,0,1,1);face.transform.SetAsLastSibling();
                var kind=key.name.Contains("Left")?ApprovedControlGraphic.Shape.Left:key.name.Contains("Right")?ApprovedControlGraphic.Shape.Right:key.name.Contains("Up")?ApprovedControlGraphic.Shape.Up:ApprovedControlGraphic.Shape.Down;
                var glyph=ApprovedControlGraphic.Ensure(key.transform,"Approved aim chevron",kind);
                SelectedHudLayout.Box(glyph.rectTransform,.20f,.18f,.80f,.82f);glyph.transform.SetAsLastSibling();
                arrow.enabled=false;
                // Native outline and button interaction remain active for warning/selection.
            } else { arrow.enabled=true;
                var face=key.transform.Find("Approved aim face");if(face!=null)face.gameObject.SetActive(false);
                var glyph=key.transform.Find("Approved aim chevron");if(glyph!=null)glyph.gameObject.SetActive(false);
            }
    }

    public static void Growth(RectTransform card)
    {
        if (card == null) return;
        // B14 uses cyan for giant shot and gold for lifesteal; both are choices.
        string skin = card.name == "Lifesteal" ? "warning-banner" : "navy-strip";
        if (!FullUIHudArt.Apply(card.GetComponent<Image>(), skin)) return;
        var background = card.Find("Background")?.GetComponent<Image>();
        if (background != null) background.color = Color.clear;
        foreach (string name in new[] { "Name", "Effect" })
        {
            var child = card.Find(name);
            if (child != null && child.TryGetComponent<TMP_Text>(out var text))
            {
                FullUIHudArt.Text(text, Color.white);
                text.enableAutoSizing = true;
                text.fontSizeMin = name == "Name" ? 20f : 18f;
            }
        }
            ChoiceReferencePresentation.Growth(card);
    }
}

public sealed class FullUIHudWorldCaption : MonoBehaviour

{

    bool configured;

    public void Configure(TMP_Text label)

    {

        if (configured || label == null) return;

        configured = true;

        float maximum = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;

        float minimum = label.enableAutoSizing ? label.fontSizeMin : maximum * .8f;

        label.enableAutoSizing = true; label.fontSizeMax = maximum;

        label.fontSizeMin = Mathf.Min(maximum, Mathf.Max(maximum * .75f, minimum));

        label.textWrappingMode = TextWrappingModes.Normal;

        label.overflowMode = TextOverflowModes.Overflow;

    }

}
