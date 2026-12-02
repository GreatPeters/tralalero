using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// R11 PhotoCraft art, with a live localized caption bound to the player's actual mode.
// The whole touch target stays above the lower movement gesture region.
public sealed class WeaponModeToggle : Button, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public const string ObjectName = "WeaponModeToggle";
    private PlayerWeaponMode mode;
    private TMP_Text label;
    private Image surface;
    private Sprite longRangeSprite, rapidFireSprite;
    private Image cooldownShade, boostIcon;
    private TMP_Text cooldownText;
    private static Sprite cooldownMask;
    private int shownTenths = -1;
    private RectTransform rect;
    private Canvas canvas;
    private Vector2 pressStart;
    private bool cancelled;
    private bool pressed, released;
    private int activePointerId;
    public string CurrentCaption => label != null ? label.text : "";

    public static WeaponModeToggle Create(CanvasScript owner, PlayerScript player)
    {
        if (owner == null || player == null) return null;
        var existing = owner.transform.Find(ObjectName);
        if (existing != null) return existing.GetComponent<WeaponModeToggle>();
        var go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image));
        go.SetActive(false);
        go.transform.SetParent(owner.transform, false);
        if (owner.pauseButton != null) go.transform.SetSiblingIndex(owner.pauseButton.transform.GetSiblingIndex() + 1);
        var toggle = go.AddComponent<WeaponModeToggle>();
        toggle.mode = player.WeaponMode;
        toggle.rect = (RectTransform)go.transform;
        toggle.canvas = owner.GetComponent<Canvas>();
        toggle.rect.anchorMin = toggle.rect.anchorMax = toggle.rect.pivot = Vector2.zero;
        toggle.surface = go.GetComponent<Image>();
        toggle.surface.type = Image.Type.Simple;
        toggle.surface.preserveAspect = true;
        toggle.longRangeSprite = Resources.Load<Sprite>("UI/HudSelectedR183/HudWeaponLongRange");
        toggle.rapidFireSprite = Resources.Load<Sprite>("UI/HudSelectedR183/HudWeaponRapidFire");
        toggle.targetGraphic = toggle.surface;
        toggle.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = toggle.colors;
        colors.normalColor = colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(.86f, .90f, .94f, 1);
        colors.fadeDuration = .06f;
        toggle.colors = colors;
        toggle.onClick.AddListener(toggle.SwitchMode);
        var text = new GameObject("Localized current mode", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(go.transform, false);
        var tr = text.rectTransform;
        // R11 caption box: top-origin x28..292, y248..296 after a 6px source rise.
        // The visible glyph target stays y254..290, below the y247 art separator.
        // The box begins 1px below the separator; live TMP ink retains the inset.
        const float captionRiseSourcePixels = 6f;
        tr.anchorMin = new Vector2(28f / 320f, (18f + captionRiseSourcePixels) / 320f);
        tr.anchorMax = new Vector2(292f / 320f, (66f + captionRiseSourcePixels) / 320f);
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        // R11's bounded captions use a baked atlas in device builds. Keep its
        // material paired with its own atlas; TextInk targets the shared Jua atlas.
        var captionFont = Resources.Load<TMP_FontAsset>("UI/WeaponModeR11/WeaponModeCaption SDF");
        text.font = captionFont ?? Resources.Load<TMP_FontAsset>("UI/CoastalRoundedJua SDF") ?? text.font;
        var ink = Resources.Load<Material>("UI/ArtCraft20261015/TextInk");
        if (captionFont != null) text.fontSharedMaterial = captionFont.material;
        else if (ink != null) text.fontSharedMaterial = ink;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = text.fontSizeMax = 29.9f;
        text.fontSizeMin = 19f;
        text.enableAutoSizing = true;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = new Color32(31, 49, 67, 255);
        text.raycastTarget = false;
        toggle.label = text;
        toggle.CreateSwitchFeedback(owner);
        toggle.Refresh(); toggle.ApplyLayout();
        return toggle;
    }

    private void SwitchMode()
    {
        if (mode == null || !IsActive() || !IsInteractable()) return;
        if (mode.TryToggle()) GameAudioService.Play(GameSound.Tab);
        UpdateSwitchFeedback();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (mode != null) mode.Changed += Refresh;
        Canvas.willRenderCanvases += ApplyLayout;
        Refresh(); ApplyLayout();
    }
    protected override void OnDisable()
    {
        if (mode != null) mode.Changed -= Refresh;
        Canvas.willRenderCanvases -= ApplyLayout;
        cancelled = true;
        pressed = released = false;
        if (boostIcon != null) boostIcon.gameObject.SetActive(false);
        base.OnDisable();
    }
    private void OnApplicationFocus(bool focused) { if (!focused) CancelPress(); }
    private void OnApplicationPause(bool paused) { if (paused) CancelPress(); }
    private void CancelPress()
    {
        pressed = released = false; cancelled = true;
        InstantClearState();
    }
    private void Refresh()
    {
        if (mode == null || label == null || surface == null) return;
        bool rapid = mode.Mode == WeaponFireMode.RapidFire;
        surface.sprite = rapid ? rapidFireSprite : longRangeSprite;
        MaterText.Set(label, rapid ? "연사 ON" : "장거리 ON");
        FullUIHudPresentation.Weapon(surface, label, rapid ? rapidFireSprite : longRangeSprite, rapid);
    }

    public override void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || pressed) return;
        activePointerId = data.pointerId; pressed = true; released = false;
        pressStart = data.position; cancelled = false;
        base.OnPointerDown(data);
    }
    public override void OnPointerExit(PointerEventData data)
    {
        if (pressed && data.pointerId == activePointerId) cancelled = true;
        if (!pressed || data.pointerId == activePointerId) base.OnPointerExit(data);
    }
    private void CheckDrag(PointerEventData data)
    {
        if (data.pointerId != activePointerId) return;
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float threshold = Mathf.Max(EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 5f,
            10f * scale);
        // StandaloneInputModule uses non-negative finger IDs and negative mouse IDs.
        // A finger naturally shifts while lifting. Allow 2mm on known displays,
        // with a small UI-scaled fallback; real swipes and exits still cancel.
        if (data.pointerId >= 0)
        {
            threshold = Mathf.Max(threshold, 24f * scale);
            float dpi = Screen.dpi;
            if (dpi >= 72f && dpi <= 1000f) threshold = Mathf.Max(threshold, dpi * 2f / 25.4f);
        }
        if ((data.position - pressStart).sqrMagnitude > threshold * threshold) cancelled = true;
    }
    public void OnBeginDrag(PointerEventData data) => CheckDrag(data);
    public void OnDrag(PointerEventData data) => CheckDrag(data);
    public void OnEndDrag(PointerEventData data) => CheckDrag(data);
    public override void OnPointerUp(PointerEventData data)
    {
        if (!pressed || data.pointerId != activePointerId) return;
        CheckDrag(data); pressed = false; released = true;
        base.OnPointerUp(data);
    }
    public override void OnPointerClick(PointerEventData data)
    {
        if (!released || data.pointerId != activePointerId) return;
        CheckDrag(data);
        released = false;
        if (!cancelled) base.OnPointerClick(data);
    }

    private void CreateSwitchFeedback(CanvasScript owner)
    {
        // This white runtime sprite only supplies uGUI's radial fill geometry;
        // the approved weapon artwork and captions remain unchanged underneath.
        if (cooldownMask == null)
        {
            var white = Texture2D.whiteTexture;
            cooldownMask = Sprite.Create(white, new Rect(0, 0, white.width, white.height), Vector2.one * .5f);
            cooldownMask.hideFlags = HideFlags.HideAndDontSave;
        }
        cooldownShade = SelectedHudLayout.Part(transform, "Weapon cooldown radial");
        cooldownShade.sprite = cooldownMask;
        cooldownShade.type = Image.Type.Filled;
        cooldownShade.fillMethod = Image.FillMethod.Radial360;
        cooldownShade.fillOrigin = (int)Image.Origin360.Top;
        cooldownShade.fillClockwise = true;
        cooldownShade.color = new Color(.04f, .09f, .11f, .72f);
        cooldownShade.rectTransform.anchorMin = new Vector2(.035f,.04f);
        cooldownShade.rectTransform.anchorMax = new Vector2(.965f,.96f);
        cooldownShade.rectTransform.offsetMin = cooldownShade.rectTransform.offsetMax = Vector2.zero;
        cooldownText = SelectedHudLayout.Text(transform, "Weapon cooldown countdown", label);
        cooldownText.rectTransform.anchorMin = new Vector2(.15f,.42f);
        cooldownText.rectTransform.anchorMax = new Vector2(.85f,.86f);
        cooldownText.rectTransform.offsetMin = cooldownText.rectTransform.offsetMax = Vector2.zero;
        cooldownText.color = Color.white;
        cooldownText.fontStyle = FontStyles.Bold;
        cooldownText.enableAutoSizing = true;
        cooldownText.textWrappingMode = TextWrappingModes.NoWrap;
        cooldownText.outlineColor = new Color32(8,20,26,255);
        cooldownText.outlineWidth = .18f;
        cooldownShade.gameObject.SetActive(false);
        cooldownText.gameObject.SetActive(false);

        // No input target; keep it outside the health card and away from pause.
        boostIcon = SelectedHudLayout.Part(owner.transform, "Weapon swap attack buff");
        boostIcon.sprite = ModeUpgradeCards.Icon(UpgradeTables.SwitchPowerUpgradeId) ?? Resources.Load<Sprite>("UI/ArtCraft20261015/Attack");
        boostIcon.preserveAspect = true;
        boostIcon.color = Color.white;
        boostIcon.gameObject.SetActive(false);
    }

    private void UpdateSwitchFeedback()
    {
        if (mode == null || cooldownShade == null) return;
        bool locked = mode.CooldownRemaining > 0f;
        if (cooldownShade.gameObject.activeSelf != locked)
        {
            cooldownShade.gameObject.SetActive(locked);
            cooldownText.gameObject.SetActive(locked);
            shownTenths = -1;
        }
        if (locked)
        {
            cooldownShade.transform.SetAsLastSibling();
            cooldownText.transform.SetAsLastSibling();
            cooldownShade.fillAmount = mode.CooldownFraction;
            float unit = SelectedHudLayout.Unit(canvas);
            if (SelectedHudLayout.Korean)
            {
                // Workshop art places the glyph left and the caption right.
                SelectedHudLayout.Box(cooldownText.rectTransform, .43f, .39f, .93f, .85f);
                SelectedHudLayout.Box(label.rectTransform, .43f, .10f, .93f, .37f);
                label.fontSizeMin = 17f * unit;
                label.fontSizeMax = 30f * unit;
                label.transform.SetAsLastSibling();
            }
            cooldownText.fontSizeMin = 24f * unit;
            cooldownText.fontSizeMax = 56f * unit;
            int tenths = Mathf.CeilToInt(mode.CooldownRemaining * 10f);
            if (tenths != shownTenths)
            {
                shownTenths = tenths;
                cooldownText.SetText("{0:1}", tenths * .1f);
            }
        }

        bool boosted = mode.BoostRemaining > 0f;
        if (boostIcon.gameObject.activeSelf != boosted) boostIcon.gameObject.SetActive(boosted);
        if (boosted)
        {
            var hp = SelectedHudLayout.Health;
            float unit = SelectedHudLayout.Scale;
            SelectedHudLayout.Place(boostIcon.rectTransform, canvas, new Rect(hp.xMax + 13f*unit,
                hp.center.y - 21f*unit, 42f*unit, 42f*unit));
        }
    }

    private void LateUpdate()
    {
        ApplyLayout();
        UpdateSwitchFeedback();
    }
    private void ApplyLayout()
    {
        if (rect == null || canvas == null) return;
        if (FullUIHudPresentation.ControlLayout(rect, canvas, true))
        {
            bool rapid = mode != null && mode.Mode == WeaponFireMode.RapidFire;
            FullUIHudPresentation.Weapon(surface, label, rapid ? rapidFireSprite : longRangeSprite, rapid);
            return;
        }
        float scale = Mathf.Max(.01f, canvas.scaleFactor);
        var screenRect = CalculateScreenRect(Screen.width, Screen.height, Screen.safeArea, scale, Screen.dpi);
        rect.anchoredPosition = screenRect.position / scale;
        rect.sizeDelta = screenRect.size / scale;
    }

    public static Rect CalculateScreenRect(float width, float height, Rect safe, float scale, float dpi)
    {
        scale = Mathf.Max(.01f, scale);
        if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, width, height);
        float margin = 28f * scale;
        float size = Mathf.Min(208f * scale, Mathf.Min(safe.width - 2f * margin, safe.height * .24f));
        size = Mathf.Max(1f, size);
        // 2026-10-18: lower the control slightly while reserving 3.2cm for movement where reliable
        // device DPI and available height permit. Unknown DPI remains an estimate.
        float gestureHeight = dpi >= 72f && dpi <= 1000f ? dpi * 3.2f / 2.54f : height * .24f;
        // X1/X2 is 96 units high, at safe-bottom + 40; retain 24 units above it.
        float bottom = safe.yMin + Mathf.Max(gestureHeight + 12f * scale, 160f * scale);
        bottom = Mathf.Clamp(bottom, safe.yMin + margin, Mathf.Max(safe.yMin + margin, safe.yMax - size - margin));
        return new Rect(safe.xMax - margin - size, bottom, size, size);
    }
}
