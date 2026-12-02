using System;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(2300)]
public sealed class HighwayChapter2UI : MonoBehaviour
{
    public TMP_FontAsset font;
    public Sprite enamelPanel, jamPicture, openPicture;
    public Sprite missileIcon, shieldIcon, shatterIcon, magnetIcon;
    public Action<int> Chosen;
    public Action Cancelled;
    public bool Pending { get; private set; }
    public bool TollChoice { get; private set; }
    public float Remaining { get; private set; }
    public int PopupCount { get; private set; }
    public int TimeoutCount { get; private set; }
    private RectTransform popup, news, whoosh;
    private TMP_Text title, countdown, ticker, whooshText;
    private readonly TMP_Text[] labels = new TMP_Text[2], descriptions = new TMP_Text[2];
    private readonly Image[] pictures = new Image[2];
    private Image timer;
    private Sprite timerSprite;
    private HighwayRushLines rushLines;
    private int displayedSeconds=-1;
    private string displayedNews;
    private bool newsBound;
    public bool RushShown => rushLines!=null&&rushLines.gameObject.activeSelf;
    private float duration, newsUntil, whooshUntil, clock, newsClock;
    private readonly System.Collections.Generic.List<(RectTransform rect,Canvas canvas)> topHud=new();
    private readonly Vector3[] hudCorners=new Vector3[4];
    private readonly Chapter45NoticeQueue newsQueue = new();
    private readonly Color navy = new(.045f, .10f, .25f), cream = new(1, .965f, .85f);

    private void Awake() => Build();
    private RectTransform Box(Transform parent, string name, Vector2 size, Vector2 position, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.sizeDelta = size; rect.anchoredPosition = position;
        var image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false;
        return rect;
    }
    private TMP_Text Text(Transform parent, string name, string value, Vector2 size, Vector2 position, float fontSize, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var text = go.GetComponent<TextMeshProUGUI>(); text.rectTransform.SetParent(parent, false);
        text.rectTransform.sizeDelta = size; text.rectTransform.anchoredPosition = position;
        text.font = font; MaterText.Set(text, value); text.fontSize = fontSize; text.color = color;
        text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false; text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private void Build()
    {
        if (popup != null) return;
        var canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 550;
        var scaler = GetComponent<CanvasScaler>(); if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 2340); scaler.matchWidthOrHeight = .5f;
        if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

        var rush=new GameObject("Open-road speed lines",typeof(RectTransform),typeof(CanvasRenderer),typeof(HighwayRushLines));
        // Main HUD uses a camera canvas, so overlay sorting alone cannot put ink behind it.
        // Keep the whole upper HUD strip outside the effect's geometry instead.
        var rushRect=rush.GetComponent<RectTransform>();rushRect.SetParent(transform,false);rushRect.anchorMin=Vector2.zero;rushRect.anchorMax=new Vector2(1,.88f);rushRect.offsetMin=rushRect.offsetMax=Vector2.zero;
        rushLines=rush.GetComponent<HighwayRushLines>();rushLines.raycastTarget=false;rush.SetActive(false);

        popup = Box(transform, "Choice dimmer", Vector2.zero, Vector2.zero, new Color(0, 0, 0, .62f));
        popup.anchorMin = Vector2.zero; popup.anchorMax = Vector2.one; popup.offsetMin = popup.offsetMax = Vector2.zero;
        popup.GetComponent<Image>().raycastTarget = true;
        var border = Box(popup, "Cream enamel choice panel", new Vector2(980, 900), new Vector2(0, -50), navy);
        var panel = Box(border, "Cream inset", new Vector2(960, 880), Vector2.zero, cream);
        if (enamelPanel != null) { panel.GetComponent<Image>().sprite = enamelPanel; panel.GetComponent<Image>().type = Image.Type.Sliced; panel.GetComponent<Image>().color = Color.white; }
        title = Text(panel, "Title", "어디로 갈까?", new Vector2(900, 100), new Vector2(0, 345), 70, navy);
        for (int i = 0; i < 2; i++)
        {
            int choice = i;
            var card = Box(panel, "Choice " + i, new Vector2(414, 560), new Vector2(i == 0 ? -222 : 222, -2), navy);
            var face = Box(card, "Card face", new Vector2(404, 550), Vector2.zero, new Color(1, .98f, .9f));
            face.GetComponent<Image>().raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>(); button.targetGraphic = face.GetComponent<Image>();
            button.onClick.AddListener(() => Select(choice));
            pictures[i] = Box(face, "Road picture", new Vector2(376, 286), new Vector2(0, 106), Color.white).GetComponent<Image>();
            pictures[i].preserveAspect = true;
            labels[i] = Text(face, "Road name", "", new Vector2(390, 90), new Vector2(0, -92), 49, navy);
            descriptions[i] = Text(face, "Road description", "", new Vector2(380, 74), new Vector2(0, -177), 33, navy);
        }
        var ring = Box(panel, "Timer ring", new Vector2(104, 104), new Vector2(0, -352), new Color(.72f, .77f, .82f));
        timer = Box(ring, "Timer fill", new Vector2(104, 104), Vector2.zero, new Color(.12f, .5f, .95f)).GetComponent<Image>();
        timer.sprite = RoundSprite(); timer.type = Image.Type.Filled; timer.fillMethod = Image.FillMethod.Radial360; timer.fillOrigin = 2; timer.fillClockwise = false;
        ring.GetComponent<Image>().sprite = timer.sprite;
        var timerFace = Box(ring, "Timer centre", new Vector2(78, 78), Vector2.zero, cream); timerFace.GetComponent<Image>().sprite = timer.sprite;
        countdown = Text(ring, "Seconds", "5", new Vector2(100, 100), Vector2.zero, 62, navy);
        FullUIHybridRouteChoicePresentation.TryBind(border, panel, title, pictures, labels, descriptions, ring, countdown);
        popup.gameObject.SetActive(false);

        news = Box(transform, "Breaking news", new Vector2(1040, 70), Vector2.zero, new Color(.75f, .045f, .06f));
        news.anchorMin = news.anchorMax = news.pivot = new Vector2(.5f, 1); news.anchoredPosition = new Vector2(0, -320);
        Text(news, "News label", "속보", new Vector2(136, 62), new Vector2(-440, 0), 42, Color.white);
        var viewport = Box(news, "Ticker viewport", new Vector2(877, 62), new Vector2(75, 0), cream);
        viewport.gameObject.AddComponent<RectMask2D>();
        ticker = Text(viewport, "Ticker", "", new Vector2(1600, 62), Vector2.zero, 37, navy);
        FullUIHudPresentation.RoadNews(news, ticker);
        news.gameObject.SetActive(false);
        whoosh = Box(transform, "Near miss", new Vector2(350, 160), new Vector2(380, -180), Color.clear);
        whooshText = Text(whoosh, "Whoosh", "쌩!", new Vector2(350, 160), Vector2.zero, 110, Color.white);
        whooshText.outlineColor = navy; whooshText.outlineWidth = .25f;
        FullUIHudPresentation.WorldCaption(whooshText);
        FullUIHudPresentation.RoadNearMiss(whooshText);
        whoosh.gameObject.SetActive(false);
    }

    private Sprite RoundSprite()
    {
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        var pixels = new Color[64 * 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) pixels[y * 64 + x] = (new Vector2(x - 31.5f, y - 31.5f)).sqrMagnitude <= 31 * 31 ? Color.white : Color.clear;
        texture.SetPixels(pixels); texture.Apply();
        timerSprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one * .5f);
        return timerSprite;
    }

    public void Open(bool toll, HighwayUniqueBonus left, HighwayUniqueBonus right)
    {
        Build();
        if (Pending) return;
        TollChoice = toll; Pending = true; PopupCount++;
        duration = Remaining = HighwayChapter2Data.Value("popupSeconds");
        MaterText.Set(title, toll ? "요금소 출구" : "어디로 갈까?");
        MaterText.Set(labels[0], toll ? "하이패스" : "정체 구간");
        MaterText.Set(labels[1], toll ? "현금" : "뻥 뚫린 길");
        MaterText.Set(descriptions[0], toll ? BonusName(left) : "차 많음·느림");
        MaterText.Set(descriptions[1], toll ? BonusName(right) : "상어 가속·빠른 선택");
        pictures[0].sprite = toll ? BonusSprite(left) : jamPicture;
        pictures[1].sprite = toll ? BonusSprite(right) : openPicture;
        if (!toll) FullUIHybridRouteChoicePresentation.TryUseHighwayPictures(pictures[0], pictures[1]);
        timer.fillAmount = 1; RefreshCountdown();
        popup.gameObject.SetActive(true);
    }

    // Reuse the chapter choice presentation without importing Highway balance/reward rules.
    public void OpenCustom(string heading, string leftName, string rightName, string leftDetail,
        string rightDetail, Sprite leftImage, Sprite rightImage, float seconds = 5)
    {
        Build();
        if (Pending) return;
        TollChoice = false; Pending = true; PopupCount++;
        duration = Remaining = Mathf.Max(.1f, seconds);
        MaterText.Set(title, heading);
        MaterText.Set(labels[0], leftName); MaterText.Set(labels[1], rightName);
        MaterText.Set(descriptions[0], leftDetail); MaterText.Set(descriptions[1], rightDetail);
        pictures[0].sprite = leftImage; pictures[1].sprite = rightImage;
        timer.fillAmount = 1; RefreshCountdown();
        popup.gameObject.SetActive(true);
    }

    public static string BonusName(HighwayUniqueBonus value) => value switch
    {
        HighwayUniqueBonus.ChainMissile => "연쇄 미사일", HighwayUniqueBonus.GoldenShield => "황금 방패",
        HighwayUniqueBonus.Shatter => "파쇄탄",
        HighwayUniqueBonus.LargerMissile => "미사일 크기 +50%",
        HighwayUniqueBonus.Lifesteal => "흡혈 +1", _ => "코인 자석"
    };
    public Sprite BonusSprite(HighwayUniqueBonus value) => value switch
    {
        HighwayUniqueBonus.ChainMissile => missileIcon, HighwayUniqueBonus.GoldenShield => shieldIcon,
        HighwayUniqueBonus.Shatter => shatterIcon,
        HighwayUniqueBonus.LargerMissile => Resources.Load<Sprite>("UI/FullUI20261016/hud/GrowthGiantProjectile") ?? missileIcon,
        HighwayUniqueBonus.Lifesteal => Resources.Load<Sprite>("UI/FullUI20261016/hud/GrowthLifesteal") ?? shieldIcon,
        _ => magnetIcon
    };

    public void Select(int index)
    {
        if (!Pending || index < 0 || index > 1) return;
        Pending = false; popup.gameObject.SetActive(false);
        Chosen?.Invoke(index);
    }
    public void Publish(string message) => Publish(message,Chapter45NoticeQueue.Kind.Information);
    public void PublishReward(string message) => Publish(message,Chapter45NoticeQueue.Kind.Reward);
    public void PublishWarning(string message) => Publish(message,Chapter45NoticeQueue.Kind.Warning);
    private void Publish(string message,Chapter45NoticeQueue.Kind kind)
    {
        Build();
        float duration=HighwayChapter2Data.Value("newsSeconds");
        if(kind==Chapter45NoticeQueue.Kind.Reward)newsQueue.Reward("",message,duration,newsClock);
        else if(kind==Chapter45NoticeQueue.Kind.Warning)newsQueue.Warning("",message,duration,newsClock);
        else newsQueue.Information("",message,duration,newsClock);
        ShowNews();
    }
    public void HoldHazard(string message){Build(); newsQueue.HoldHazard(message,newsClock); ShowNews();}
    public void ReleaseHazard(){newsQueue.ReleaseHazard();RefreshNews();}
    public void ClearNotices(){newsQueue.Clear();if(news)RefreshNews();}
    private void ShowNews()
    {
        if(newsBound && news.gameObject.activeSelf){RefreshNews();return;}
        CacheHud();
        ticker.transform.SetParent(news, false);
        var viewport = news.Find("Ticker viewport"); if (viewport != null) viewport.gameObject.SetActive(false);
        var label = news.Find("News label"); if (label != null) label.gameObject.SetActive(false);
        var icon = news.Find("News announcement icon"); if (icon != null) icon.gameObject.SetActive(false);
        ClassicNoticePresentation.Bind(news.gameObject, ticker).CacheMessageLayout=true;
        newsBound=true;
        RefreshNews();
    }
    private void RefreshNews()
    {
        bool shown = newsQueue.TryRead(newsClock, out var notice);
        string value=shown?notice.Detail:"";
        if(displayedNews!=value){MaterText.Set(ticker,value);displayedNews=value;}
        if (news.gameObject.activeSelf != shown) news.gameObject.SetActive(shown);
    }
    public void NearMiss(float lane)
    {
        Build(); whoosh.anchoredPosition = new Vector2(Mathf.Sign(lane) * 340, -180);
        whooshUntil = clock + HighwayChapter2Data.Value("windSeconds"); whoosh.gameObject.SetActive(true);
    }
    public void ResetForRun()
    {
        Cancel(); PopupCount = TimeoutCount = 0; clock = newsClock = 0; newsQueue.Clear();
        if (news != null) RefreshNews();
        if (whoosh != null) whoosh.gameObject.SetActive(false);
        SetRush(false);
    }
    public void SetRush(bool active)
    {
        if(!rushLines || rushLines.gameObject.activeSelf==active)return;
        if(active)CacheHud();
        rushLines.gameObject.SetActive(active);
    }
    private void Cancel()
    {
        bool wasPending = Pending; Pending = false;
        if (popup != null) popup.gameObject.SetActive(false);
        if (wasPending) Cancelled?.Invoke();
    }
    private void Update()
    {
        bool clockRunning=TimeManager.timeFactor>0 && !GameSpeed.ModalPaused && !GameSpeed.ReplayFrozen;
        if(TimeManager.isGameRunning && clockRunning && !Pending)
            newsClock += Time.unscaledDeltaTime;
        if (news != null && news.gameObject.activeSelf) RefreshNews();
        if (!TimeManager.isGameRunning) { Cancel(); SetRush(false); return; }
        clock += Time.deltaTime;
        if (Pending && clockRunning)
        {
            Remaining = Mathf.Max(0, Remaining - Time.unscaledDeltaTime);
            RefreshCountdown(); timer.fillAmount = Remaining / duration;
            if (Remaining <= 0) { TimeoutCount++; Select(0); }
        }
        if (whoosh != null && whoosh.gameObject.activeSelf && clock >= whooshUntil) whoosh.gameObject.SetActive(false);
    }
    private void RefreshCountdown()
    {
        int seconds=Mathf.CeilToInt(Remaining);
        if(seconds==displayedSeconds)return;
        displayedSeconds=seconds; MaterText.Set(countdown,seconds.ToString());
    }
    private void OnDisable()
    {
        Cancel(); SetRush(false); newsQueue.Clear();
        if (news != null) RefreshNews();
    }
    private void CacheHud()
    {
        topHud.Clear();
        var hud=FindFirstObjectByType<CanvasScript>();
        if(hud)
        {
            foreach(var r in hud.GetComponentsInChildren<RectTransform>(true))
                if(r.name=="Difficulty badge" || r.name=="HealthCard" || r.name=="RunMode" || r.name=="Boss card"
                    || r.name=="Chapter header" || r==hud.pauseButton?.transform)topHud.Add((r,r.GetComponentInParent<Canvas>()));
            rushLines.Bind(hud.transform.Find(WeaponModeToggle.ObjectName) as RectTransform,
                hud.transform.Find(GameSpeedToggle.ObjectName) as RectTransform,
                hud.transform.Find(ChapterProgressHud.ObjectName) as RectTransform);
        }
        var escape=transform.Find("Tunnel fire timer") as RectTransform;
        if(escape)topHud.Add((escape,escape.GetComponentInParent<Canvas>()));
    }

    private void LateUpdate()
    {
        if (news == null || !news.gameObject.activeSelf) return;
        var canvas = news.GetComponentInParent<Canvas>();
        float width=(SelectedHudLayout.NoticeRight-SelectedHudLayout.NoticeLeft)/Mathf.Max(.01f,canvas.scaleFactor);
        if(!Mathf.Approximately(news.rect.width,width))news.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        float bottom=SelectedHudLayout.Safe.yMax;
        foreach(var (r,other) in topHud)
        {
            if(!r || !r.gameObject.activeInHierarchy)continue;
            if(!other || !other.isActiveAndEnabled)continue;
            var camera=other.renderMode==RenderMode.ScreenSpaceOverlay?null:other.worldCamera;
            r.GetWorldCorners(hudCorners);
            foreach(var corner in hudCorners)bottom=Mathf.Min(bottom,RectTransformUtility.WorldToScreenPoint(camera,corner).y);
        }
        RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)news.parent,
            new Vector2(SelectedHudLayout.NoticeCenter,bottom-12f),null,out var top);
        if(news.position!=top)news.position=top;
        if (news.GetComponent<ClassicNoticePresentation>() != null) return;
        var viewport = news.Find("Ticker viewport") as RectTransform;
        if (viewport != null) SelectedHudLayout.Box(viewport, .19f, .06f, .98f, .94f);
        var heading = news.Find("News label") as RectTransform;
        if (heading != null) SelectedHudLayout.Box(heading, .09f, .06f, .19f, .94f);
        var icon = news.Find("News announcement icon") as RectTransform;
        if (icon != null) SelectedHudLayout.Box(icon, .015f, .09f, .085f, .91f);
    }
    private void OnDestroy()
    {
        if (timerSprite == null) return;
        Destroy(timerSprite.texture); Destroy(timerSprite);
    }
}
