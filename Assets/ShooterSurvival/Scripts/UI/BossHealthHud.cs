using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Uses the existing HUD slot. The entrance owns its own temporary pause lease.
public sealed class BossHealthHud : MonoBehaviour
{
    private PlayerScript player;
    private Canvas canvas;
    private RectTransform card;
    private TMP_Text heading, title, hint, health;
    private Image fill;
    private static Sprite healthGradient;
    private BossCombatant target;
    private RectTransform playerCard;
    private ChapterPatternHUD pattern;
    private RectTransform marketBanner, marketTimer;
    private RectTransform[] trafficBanners;
    private float entranceRemaining;
    private BossComicEntrance comicEntrance;
    private readonly Vector3[] corners = new Vector3[4];
    private int shownHp=-1, shownMax=-1, hudChildren=-1;
    private readonly System.Collections.Generic.List<RectTransform> hudRects=new();
    private (float width,float height,float top,float scale,Rect safe, Rect parent) layoutKey;
    public static BossHealthHud Create(CanvasScript owner,PlayerScript player)
    {
        var old=owner.GetComponentInChildren<BossHealthHud>(true);if(old!=null)return old;
        var go=new GameObject("Boss combat HUD",typeof(RectTransform));go.transform.SetParent(owner.transform,false);
        Place(go.GetComponent<RectTransform>(),Vector2.zero,Vector2.one);
        var ui=go.AddComponent<BossHealthHud>();ui.player=player;ui.canvas=owner.GetComponent<Canvas>();
        ui.Build();return ui;
    }
    private void Build()
    {
        var go=new GameObject("Boss card",typeof(RectTransform));
        go.transform.SetParent(transform,false);
        card=go.GetComponent<RectTransform>();card.anchorMin=card.anchorMax=new Vector2(.5f,1);
        card.pivot=new Vector2(.5f,1);card.sizeDelta=new Vector2(800,116);
        var ink=new Color32(21,63,67,255);
        var shadow=Panel("Comic rail shadow",card,new Vector2(0,-.065f),new Vector2(1,.935f),new Color32(193,155,82,255));
        shadow.rectTransform.anchoredPosition=new Vector2(7,0);
        Panel("Comic rail outline",card,Vector2.zero,Vector2.one,ink);
        Panel("Comic rail paper",card,new Vector2(.012f,.075f),new Vector2(.988f,.925f),new Color32(255,240,205,255));
        Panel("BOSS badge",card,new Vector2(.033f,.535f),new Vector2(.158f,.855f),new Color32(164,68,60,255));
        heading=Text("BOSS",new Vector2(.038f,.54f),new Vector2(.153f,.85f),24,18,new Color32(255,247,220,255));
        title=Text("",new Vector2(.18f,.52f),new Vector2(.65f,.89f),31,21,ink);
        title.alignment=TextAlignmentOptions.MidlineLeft;
        health=Text("",new Vector2(.655f,.52f),new Vector2(.961f,.89f),30,18,ink);
        health.alignment=TextAlignmentOptions.MidlineRight;
        // Attack cue replaces the name, never adds another warning panel.
        hint=Text("",Vector2.zero,Vector2.zero,20,16,ink);hint.gameObject.SetActive(false);
        var track=Panel("Boss HP track",card,new Vector2(.033f,.16f),new Vector2(.967f,.47f),ink);
        Panel("Boss HP empty",track.transform,new Vector2(.008f,.15f),new Vector2(.992f,.85f),new Color32(84,55,51,255));
        fill=Panel("Boss HP fill",track.transform,new Vector2(.008f,.15f),new Vector2(.992f,.85f),new Color32(229,83,69,255));
        fill.sprite=HealthGradient;fill.color=Color.white;fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;
        for(int i=1;i<10;i++)
            Panel("HP tick "+i,track.transform,new Vector2(i/10f,.15f),new Vector2(i/10f+.003f,.85f),new Color32(21,63,67,100)).sprite=null;
        var traffic=Object.FindObjectsByType<HighwayChapter2UI>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        trafficBanners=new RectTransform[traffic.Length];
        for(int i=0;i<traffic.Length;i++)trafficBanners[i]=traffic[i].transform.Find("Breaking news") as RectTransform;
        card.gameObject.SetActive(false);
        comicEntrance=BossComicEntrance.Create(transform);
    }
    private static Sprite HealthGradient
    {
        get
        {
            if(healthGradient!=null)return healthGradient;
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            texture.name="Boss rail coral gradient";texture.hideFlags=HideFlags.HideAndDontSave;
            texture.wrapMode=TextureWrapMode.Clamp;
            var bottom=new Color32(229,83,69,255);var top=new Color32(255,134,114,255);
            texture.SetPixels32(new[]{bottom,bottom,top,top});texture.Apply();
            healthGradient=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            healthGradient.hideFlags=HideFlags.HideAndDontSave;return healthGradient;
        }
    }
    private static Image Panel(string name,Transform parent,Vector2 min,Vector2 max,Color color)
    {
        var image=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent,false);Place(image.rectTransform,min,max);
        image.sprite=HarborSettingsStyle.Rounded;image.type=Image.Type.Sliced;
        image.color=color;image.raycastTarget=false;return image;
    }
    private TMP_Text Text(string content,Vector2 min,Vector2 max,float size,float minimum,Color color)
    {
        var t=new GameObject("Boss "+(content.Length>0?content:"label"),typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(card,false);Place(t.rectTransform,min,max);t.font=Resources.Load<TMP_FontAsset>("UI/HarborSettingsSans SDF");
        if(t.font!=null)t.fontSharedMaterial=t.font.material;t.color=color;t.enableAutoSizing=true;t.fontSize=size;t.fontSizeMin=minimum;t.fontSizeMax=size;
        t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;t.raycastTarget=false;MaterText.Set(t,content);return t;
    }
    private static void Place(RectTransform t,Vector2 min,Vector2 max){t.anchorMin=min;t.anchorMax=max;t.offsetMin=t.offsetMax=Vector2.zero;}
    public void DisplayState(string name,float current,float maximum)
        => DisplayHealth(current<=0?"처치 완료":name,current,maximum,true);

    private void DisplayHealth(string caption,float current,float maximum,bool visible)
    {
        float max=Mathf.Max(1,maximum), hp=Mathf.Clamp(current,0,max);
        if(title.text!=caption)MaterText.SetUserText(title,caption);
        int number=Mathf.CeilToInt(hp), limit=Mathf.CeilToInt(max);
        if(number!=shownHp || limit!=shownMax)
        {
            shownHp=number; shownMax=limit;
            MaterText.SetUserText(health,$"<b>{number:N0}</b> <size=70%><color=#788075>/ {limit:N0}</color></size>");
        }
        float ratio=Mathf.Clamp01(hp/max);
        if(fill.fillAmount!=ratio)fill.fillAmount=ratio;
        if(card.gameObject.activeSelf!=visible)card.gameObject.SetActive(visible);
    }
    private void LateUpdate()
    {
        if(player==null||!TimeManager.isGameRunning||CanvasScript.isGameOver)
        {card.gameObject.SetActive(false);comicEntrance.Cancel();return;}
        BossCombatant best=null;float distance=float.MaxValue;
        foreach(var boss in BossCombatant.Active)
            if(boss!=null&&boss.showBossPresentation&&boss.VisibleTo(player))
            {float d=(boss.transform.position-player.transform.position).sqrMagnitude;if(d<distance){distance=d;best=boss;}}
        bool changed=best!=target;
        if(changed){target=best;comicEntrance.Cancel();entranceRemaining=BossComicEntrance.RepeatDuration;}
        if(target==null){card.gameObject.SetActive(false);return;}
        // Resolve layout/notice references before suppressing duplicate overlays.
        Layout(Screen.width,Screen.height,Screen.safeArea);
        if(!GameSpeed.ModalPaused && target.TryConsumeEntrance())
        {
            var notices=new System.Collections.Generic.List<GameObject>();
            if(pattern!=null&&pattern.panel!=null)notices.Add(pattern.panel);
            if(marketBanner!=null)notices.Add(marketBanner.gameObject);
            if(trafficBanners!=null)foreach(var notice in trafficBanners)if(notice!=null)notices.Add(notice.gameObject);
            var art=PortraitFor(target.attackPattern,target.encounterId);
            comicEntrance.Begin(target.displayName,art,notices);
            entranceRemaining=0;GameAudioService.Play(GameSound.Warning);
        }
        float dt=Time.deltaTime*Mathf.Max(0,TimeManager.timeFactor);
        comicEntrance.Advance(Time.unscaledDeltaTime * (TimeManager.timeFactor > 0 ? 1f : 0f));
        string caption=target.StationaryHighwayCargo || target.AttackPhase==BossAttackPhase.Warning ?
            MaterText.Get(target.PatternHint) : target.Health<=0?"처치 완료":target.displayName;
        DisplayHealth(caption,target.Health,target.MaximumHealth,!comicEntrance.IsPlaying);
        entranceRemaining=Mathf.Max(0,entranceRemaining-dt);
        card.localScale=Vector3.one*(1+.035f*Mathf.Sin(Mathf.PI*entranceRemaining/BossComicEntrance.RepeatDuration));
    }
    public static Sprite PortraitFor(BossAttackPattern pattern, string encounterId = null)
    {
        // Several characters share an attack pattern. Their authored encounter IDs
        // distinguish the recognisable portraits for the warning strip.
        string key = encounterId switch
        {
            "ch1-dock-auction-foreman" => "ch1-dock-auction-foreman",
            "ch1-dock-crate-thrower" => "ch1-dock-crate-thrower",
            "ch2-highway-excavator" => "ch2-highway-excavator",
            "ch2-tunnel-rubble" => "ch2-tunnel-rubble",
            _ => pattern switch
            {
                BossAttackPattern.MarketGuard => "guard",
                BossAttackPattern.MarketOwner => "ch1-market-owner",
                BossAttackPattern.IndoorMotorcycle => "motorcycle",
                BossAttackPattern.Tanker => "ch2-tanker",
                BossAttackPattern.HeavyCargo => "ch2-heavy-cargo",
                BossAttackPattern.TireGuard => "ch3-tire-guard",
                BossAttackPattern.Chef => "ch3-chef",
                BossAttackPattern.DeliveryRider => "ch4-delivery-leader",
                BossAttackPattern.SecurityGuard => "ch4-security-leader",
                BossAttackPattern.Basketball => "ch5-basketball",
                BossAttackPattern.FinalManager => "ch5-final-manager",
                _ => null
            }
        };
        return key == null ? null : Resources.Load<Sprite>("UI/BossComicEntrance/" + key);
    }
    private void OnDisable(){if(comicEntrance!=null)comicEntrance.Cancel();}
    public void Layout(float width,float height,Rect safe)
    {
        float scale=canvas!=null?Mathf.Max(.01f,canvas.scaleFactor):1f;
        if(safe.width<=0||safe.height<=0)safe=new Rect(0,0,width,height);
        float top=safe.yMax-210f*scale;
        if(hudChildren!=canvas.transform.childCount || playerCard==null && hudRects.Count==0)
        {
            hudChildren=canvas.transform.childCount;
            canvas.GetComponentsInChildren(true,hudRects);
            foreach(var r in hudRects)if(r.name=="HealthCard"){playerCard=r;break;}
            pattern=canvas.GetComponentInChildren<ChapterPatternHUD>(true);
            marketBanner=canvas.transform.Find("NoryangjinRevampHud/Banner") as RectTransform;
            marketTimer=canvas.transform.Find("NoryangjinRevampHud/ShutterTimer") as RectTransform;
        }
        var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
        if(playerCard!=null&&playerCard.gameObject.activeInHierarchy){playerCard.GetWorldCorners(corners);top=Mathf.Min(top,RectTransformUtility.WorldToScreenPoint(camera,corners[0]).y-12f*scale);}
        if(pattern!=null&&pattern.panel!=null&&pattern.panel.activeInHierarchy&&pattern.panel.transform is RectTransform pr){pr.GetWorldCorners(corners);top=Mathf.Min(top,RectTransformUtility.WorldToScreenPoint(camera,corners[0]).y-8f*scale);}
        if(marketBanner!=null&&marketBanner.gameObject.activeInHierarchy){marketBanner.GetWorldCorners(corners);top=Mathf.Min(top,RectTransformUtility.WorldToScreenPoint(camera,corners[0]).y-8f*scale);}
        if(marketTimer!=null&&marketTimer.gameObject.activeInHierarchy){marketTimer.GetWorldCorners(corners);top=Mathf.Min(top,RectTransformUtility.WorldToScreenPoint(camera,corners[0]).y-8f*scale);}
        if(trafficBanners!=null)foreach(var news in trafficBanners)
            if(news!=null&&news.gameObject.activeInHierarchy){news.GetWorldCorners(corners);top=Mathf.Min(top,RectTransformUtility.WorldToScreenPoint(camera,corners[0]).y-8f*scale);}
        top=FullUIHudPresentation.BelowTopHud(canvas,top);
        var key=(width,height,top,scale,safe,((RectTransform)card.parent).rect);
        if(key.Equals(layoutKey))return;
        layoutKey=key;
        card.sizeDelta=new Vector2(Mathf.Min(900,(safe.width-40f*scale)/scale),192);
        card.anchoredPosition=new Vector2((safe.center.x-width*.5f)/scale,(top-height)/scale);
        // Skip the legacy 333-unit card and separate warning panel.
        SelectedHudLayout.FitCenterWidth(card, canvas);
        float w=card.rect.width;
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,w*.145f);
        title.fontSizeMax=w*.040f;title.fontSizeMin=w*.027f;
        health.fontSizeMax=w*.044f;health.fontSizeMin=w*.025f;
        heading.fontSizeMax=w*.027f;heading.fontSizeMin=w*.021f;
    }
}
