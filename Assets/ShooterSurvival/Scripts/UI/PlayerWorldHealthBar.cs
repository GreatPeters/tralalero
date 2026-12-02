using IndianOceanAssets.ShooterSurvival;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A screen-space health bar that follows the real player without moving the camera.</summary>
[DefaultExecutionOrder(900)] // After StableGameplayCamera (-20), holdout (200) and wave shake (500); before DamagePopupPool & hint avoidance (1300).
public sealed class PlayerWorldHealthBar : MonoBehaviour
{
    public PlayerScript player;
    public Camera gameplayCamera;
    public Image fill;
    public CanvasGroup visibility;
    public Vector3 worldOffset = new Vector3(0f, 2f, 0f);
    public Vector2 screenOffset = new Vector2(0f, 44f);

    private RectTransform rect;
    private Canvas canvas;
    private readonly Vector3[] corners = new Vector3[4];
    private RectTransform fillClip;

    private void Awake()
    {
        rect = (RectTransform)transform;
        var parentCanvas = GetComponentInParent<Canvas>();
        canvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
        // A projected world marker belongs below the existing UI branch. This
        // keeps the animated start hand in front without a sorting override
        // that could also draw it above settings, tutorial cards or modals.
        var ui = canvas != null ? canvas.transform.Find("UI") : null;
        if (ui != null && transform.parent == ui.parent && transform.GetSiblingIndex() > ui.GetSiblingIndex())
            transform.SetSiblingIndex(ui.GetSiblingIndex());
        // Retain the authored rounded surface and native horizontal fill binding.
        // B13 requires a readable green health bar rather than a compressed teal line.
        rect.sizeDelta = new Vector2(180f, 28f);
        var frame = GetComponent<Image>();
        if (frame != null) { frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 10f; }
        if (fill != null)
        {
            fill.color = new Color(.08f, .85f, .28f, 1f);
            // Clip a full-size sliced surface. Filled images stretch the rounded
            // sprite's corners into an ellipse at this shallow aspect ratio.
            fillClip = new GameObject("Health fill clip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            fillClip.SetParent(rect, false);
            fillClip.anchorMin = new Vector2(0f, .5f);
            fillClip.anchorMax = new Vector2(0f, .5f);
            fillClip.pivot = new Vector2(0f, .5f);
            fillClip.anchoredPosition = new Vector2(4f, 0f);
            fill.rectTransform.SetParent(fillClip, false);
            fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = new Vector2(0f, .5f);
            fill.rectTransform.pivot = new Vector2(0f, .5f);
            fill.rectTransform.anchoredPosition = Vector2.zero;
            fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 10f;
        }
    }

    private void LateUpdate()
    {
        if (player == null || gameplayCamera == null || fill == null || canvas == null)
        {
            if (visibility != null) visibility.alpha = 0f;
            return;
        }

        Vector3 screen = gameplayCamera.WorldToScreenPoint(player.RenderPose.position + worldOffset);
        bool visible = screen.z > 0f && gameplayCamera.pixelRect.Contains(screen) &&
            !FullUICosmeticWorldVisibility.Hides(this);
        if (visibility != null) visibility.alpha = visible ? 1f : 0f;
        if (!visible) return;

        var parent = (RectTransform)rect.parent;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 local))
        {
            // Keep the authored world anchor and give the head a small, stable
            // canvas-space clearance. Renderer culling bounds include animation
            // margins and can make a projected health bar float far above it.
            Vector2 position = local + screenOffset + Vector2.up * 64f;
            rect.anchoredPosition = position;
        }

        // A projected world marker must never cover fixed top HUD controls,
        // including the first frame after a camera/route transition. Keep the
        // true world position; hide only while it intersects the reserved band.
        if (TimeManager.isGameRunning && !CanvasScript.isGameOver && visibility != null)
        {
            rect.GetWorldCorners(corners);
            float top = float.NegativeInfinity; Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var corner in corners)
            {
                Vector2 point = RectTransformUtility.WorldToScreenPoint(uiCamera, corner);
                top = Mathf.Max(top, point.y); min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            if (top >= FullUIHudPresentation.BelowTopHud(canvas, float.PositiveInfinity) ||
                SelectedHudLayout.CoversWorldHealth(Rect.MinMaxRect(min.x, min.y, max.x, max.y)))
                visibility.alpha = 0f;
        }

        float maximum = player.MaxHealth;
        fill.fillAmount = maximum > 0f ? Mathf.Clamp01(player.currentHealth / maximum) : 0f;
        if (fillClip != null)
        {
            Vector2 size = new Vector2(Mathf.Max(0f, rect.rect.width - 8f), Mathf.Max(0f, rect.rect.height - 8f));
            fill.rectTransform.sizeDelta = size;
            fillClip.sizeDelta = new Vector2(size.x * fill.fillAmount, size.y);
            fill.enabled = fill.fillAmount > 0f;
        }
    }
}
