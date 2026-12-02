using System;

using System.Collections.Generic;

using System.Globalization;

using System.Linq;

using TMPro;

using UnityEngine;

using UnityEngine.UI;

using IndianOceanAssets.ShooterSurvival;



// Runtime-only presentation. AccountLedger owns every wallet/reward transaction.

public sealed partial class AccountLobbyUI : MonoBehaviour

{

    const string Art="UI/Account20261018/";

    const string LightArt="UI/LobbyLight20261026/";

    static AccountLobbyUI instance;

    public static bool Blocking => instance!=null&&(instance.conceptDrawerOpen||instance.modal!=null&&instance.modal.gameObject.activeInHierarchy);

    public static AccountLobbyUI Current => instance;

    CanvasScript canvas;

    RectTransform chrome,modal,body;

    TMP_Text profileLevel,profileName,status,runModeLabel,countdown;

    Image avatar,profileXp;

    RectTransform runMode;

    TMP_FontAsset font;

    string screen,missionTab="Daily",nicknameDraft,lastModeKey,profileTab="icons",selectedIcon,displayedMissionPeriod;

    bool requiredName;

    string profileTooltipId;

    RectTransform profileTooltip,profileTooltipAnchor;

    int viewGeneration,rankRequestGeneration;

    float nextTick;
    AccountLedger lastProfileLedger;
    Canvas presentationCanvas;
    bool layoutDirty = true;
    bool conceptDirty = true;
    (bool lobby, bool overlay, LobbyNoticeUI notice) conceptState;
    (bool running, bool over, bool endless) layoutState;
    float lastCanvasScale;

    readonly List<EndlessRankRow> ranks=new();

    EndlessRankPage rankPage;

    public static void Create(CanvasScript owner)

    {

        if(owner.GetComponent<AccountLobbyUI>()!=null)return;

        var ui=owner.gameObject.AddComponent<AccountLobbyUI>();ui.Initialize(owner);

    }

    public static string T(string key,params object[] args)=>MaterText.Get(key,key,args);

    void Initialize(CanvasScript owner)

    {

        canvas=owner;instance=this;font=Resources.Load<TMP_FontAsset>("UI/CoastalRoundedJua SDF");
        presentationCanvas=owner.GetComponent<Canvas>();

        chrome=Rect(transform,"AccountLobby",0,0,1,1);

        chrome.gameObject.AddComponent<MobileSafeArea>();

        var profile=Button(chrome,"Profile","",.025f,.91f,.155f,.985f,ShowProfile);

        profile.GetComponent<Image>().sprite=Resources.Load<Sprite>("UI/ArtCraft20261015/Card");

        avatar=Icon(profile.transform,"Avatar","AvatarShark",.015f,.06f,.30f,.96f);

        profileName=Label(profile.transform,"Nickname","",31,.32f,.55f,.975f,.94f,TextAlignmentOptions.MidlineLeft);

        profileName.color=HarborSettingsStyle.Ink;profileName.textWrappingMode=TextWrappingModes.NoWrap;

        profileLevel=Label(profile.transform,"Level","",22,.32f,.32f,.97f,.57f,TextAlignmentOptions.MidlineLeft);

        profileLevel.color=new Color(.15f,.38f,.46f);

        var track=Panel(profile.transform,"XPTrack",null,.32f,.15f,.965f,.28f,new Color(.035f,.10f,.16f));

        profileXp=Panel(track.transform,"Fill",null,0,0,0,1,new Color(.50f,.88f,.29f));

        Nav("Event","EventIcon","event.endless",.035f,.63f,.19f,.742f,ShowEvent);

        Nav("Login","LoginIcon","login.tab",.81f,.63f,.965f,.742f,ShowLogin);

        Nav("LevelPass","PassIcon","pass.title",.035f,.495f,.19f,.607f,ShowPass);

        WireCurrency("UI/Top/Resource/Coin",()=>ShowStore(false));WireCurrency("UI/Top/Resource/Jewel",()=>ShowStore(true));

        var story=transform.Find("UI/Main/Bottom/Story_Button");

        if(story!=null)

        {

            var b=story.GetComponent<Button>();if(b!=null){b.onClick=new Button.ButtonClickedEvent();b.onClick.AddListener(ShowLobbyStatsOrMissions);}

            var icon=story.Find("Icon")?.GetComponent<Image>();if(icon!=null){icon.sprite=Resources.Load<Sprite>(Art+"MissionIcon");icon.preserveAspect=true;}

            var label=story.Find("Label")?.GetComponent<TMP_Text>();if(label!=null)User(label,StatsAvailable?"스펙":T("mission.title"));

        }

        StyleLobbyDock();

        // Chapters 1–3 still carry a width-driven fitter; the safe-area layout owns both axes now.

        var titleAspect=transform.Find("UI/Main/Center/ChapterTitle")?.GetComponent<AspectRatioFitter>();

        if(titleAspect!=null)titleAspect.enabled=false;

        runMode=Panel(transform,"RunMode","NavyButton",.34f,.86f,.66f,.895f,Color.white).rectTransform;

        runModeLabel=Label(runMode,"Label","",27,.04f,.08f,.96f,.92f);runModeLabel.color=HarborSettingsStyle.Cream;

        AccountLocalStore.Changed+=RefreshProfile;MaterText.Changed+=LanguageChanged;MasterCatalog.Reloaded+=LanguageChanged;EndlessRun.Ended+=ShowEndlessResult;

        RefreshProfile();if(EndlessRun.Active&&EndlessRun.Finished)ShowEndlessResult();

        StyleHybridLobby();

    }

    void OnDestroy()

    {

        AccountLocalStore.Changed-=RefreshProfile;MaterText.Changed-=LanguageChanged;MasterCatalog.Reloaded-=LanguageChanged;EndlessRun.Ended-=ShowEndlessResult;

        foreach(var sprite in aiSlices.Values)if(sprite!=null)Destroy(sprite);aiSlices.Clear();

        RestoreHybridLobbyBackdrop();

        if(instance==this)instance=null;

    }

    void LanguageChanged()

    {

        lastModeKey=null;lastLayoutSize=Vector2.zero;layoutDirty=conceptDirty=true;SetConceptDrawer(false);if(!KoreanConceptStyle.Active)HideWeeklyRewardInformation();

        RefreshProfile();

        User(chrome.Find("Event/Label")?.GetComponent<TMP_Text>(),T("event.endless"));

        User(chrome.Find("Login/Label")?.GetComponent<TMP_Text>(),T("login.tab"));

        User(chrome.Find("LevelPass/Label")?.GetComponent<TMP_Text>(),T("pass.title"));

        RefreshStatsDockLabel();

        if(modal==null)return;

        switch(screen){case "stats":if(StatsAvailable)ShowStats();else Close();break;case "mail_info":if(KoreanConceptStyle.Active)ShowMailboxInformation();else Close();break;case "profile":ShowProfile();break;case "icons":ShowIcons();break;case "nickname":ShowNickname();break;case "missions":ShowMissions();break;case "login":ShowLogin();break;case "pass":ShowPass();break;case "coins":ShowStore(false);break;case "gems":ShowStore(true);break;case "event":RenderRanking();break;case "endless_result":ShowEndlessResult();break;}

    }

    internal static bool LobbyVisible(CanvasScript canvas) =>
        !TimeManager.isGameRunning && !CanvasScript.isGameOver && !EndlessRun.Active &&
        !ReplayFeaturePolicy.BonusOpen && !LoadingOverlay.IsLoading && !OpeningStoryUI.IsBlockingGameplay &&
        !(canvas.settingsMenuUI && canvas.settingsMenuUI.activeInHierarchy) &&
        !(canvas.pauseMenuUI && canvas.pauseMenuUI.activeInHierarchy) && !CosmeticShopUI.IsOpen;

    void Update()

    {

        TickPassPresentation();TickStats();

        if(chrome==null)return;

        if(screen=="profile"&&Input.GetMouseButtonDown(0))ProfilePointerDown(Input.mousePosition);

        bool lobby=LobbyVisible(canvas);
        if(Time.unscaledTime>=nextTick)

        {

            nextTick=Time.unscaledTime+1;

            var ledger=AccountLocalStore.Ledger;
            if(ledger!=lastProfileLedger)RefreshProfile();

            if((screen=="missions"||screen=="login")&&ledger!=null&&displayedMissionPeriod!=ledger.Period(missionTab=="Login"?"Daily":missionTab,AccountRuntimeClock.Utc)){if(screen=="login")ShowLogin();else ShowMissions();}

            else if(countdown!=null&&ledger!=null)RefreshCountdown(ledger);

        }

        TickWeeklySettlement(lobby); TickEarnedExperience(lobby);

        if(ControllerMenuNavigation.FallbackCancelPressed)ControllerBack();

    }

    void RefreshLobbyVisibility()
    {
        bool lobby=LobbyVisible(canvas);
        if(chrome.gameObject.activeSelf!=lobby)
        {
            chrome.gameObject.SetActive(lobby);
            var strip=transform.Find("UI/Top/Sports account strip");
            if(strip && strip.gameObject.activeSelf!=lobby)strip.gameObject.SetActive(lobby);
        }

        // A fresh account has a visible initial name; choosing a personal name stays opt-in and free.

        bool showMode=!ReplayFeaturePolicy.BonusOpen&&!LoadingOverlay.IsLoading&&!OpeningStoryUI.IsBlockingGameplay&&!CanvasScript.isGameOver&&

            (lobby||TimeManager.isGameRunning)&&!(modal!=null&&modal.gameObject.activeInHierarchy)&&!(canvas.pauseMenuUI!=null&&canvas.pauseMenuUI.activeInHierarchy)&&!(canvas.settingsMenuUI!=null&&canvas.settingsMenuUI.activeInHierarchy);

        if(runMode.gameObject.activeSelf!=showMode)runMode.gameObject.SetActive(showMode);

        if(showMode)

        {

            string key=EndlessRun.Active?"event.endless":"lobby.campaign";

            if(lastModeKey!=key)

            {

                lastModeKey=key;User(runModeLabel,KoreanConceptStyle.Active&&!EndlessRun.Active?"일반모드 (노말)":T(key));

                runMode.GetComponent<Image>().sprite=EndlessRun.Active?HarborSettingsArt.Current.primaryButton:HarborSettingsArt.Current.navyButton;

                runModeLabel.color=EndlessRun.Active?HarborSettingsStyle.Ink:HarborSettingsStyle.Cream;

            }

        }

        bool overlay=modal!=null&&modal.gameObject.activeInHierarchy || LobbyNoticeUI.Blocking ||
            canvas.youWinUI!=null&&canvas.youWinUI.activeInHierarchy || canvas.gameOverUI!=null&&canvas.gameOverUI.activeInHierarchy ||
            canvas.settingsMenuUI!=null&&canvas.settingsMenuUI.activeInHierarchy || canvas.pauseMenuUI!=null&&canvas.pauseMenuUI.activeInHierarchy;
        var state=(lobby,overlay,LobbyNoticeUI.Current);
        if(conceptDirty || conceptState!=state)
        {
            conceptDirty=false;conceptState=state;TickConceptDrawer(lobby,overlay);
        }
    }

    public void ControllerBack(){if(screen=="weekly_settlement"){DismissWeeklySettlement();return;}if(weeklyInformationOpen){HideWeeklyRewardInformation();return;}if(conceptDrawerOpen){SetConceptDrawer(false);return;}if(profileTooltip!=null){HideProfileTooltip();return;}if(modal!=null&&!requiredName&&!EndlessRun.Active){if(screen=="nickname")CancelNickname();else if(screen=="icons")ShowProfile();else Close();}}

    void RefreshProfile()

    {

        if(avatar==null)return;var ledger=AccountLocalStore.Ledger;
        lastProfileLedger=ledger;

        if(ledger==null)return;

        var p=ledger.Current.progress;

        int shownLevel=ledger.LevelAtExperience(PresentedHeaderXp(ledger));
        string level=T("account.level",shownLevel);
        if(profileLevel.text!=level)User(profileLevel,level);

        string nickname=AccountLedger.DisplayNickname(p.nickname,T("account.initial_name"));
        if(profileName.text!=nickname)User(profileName,nickname);

        long start=ledger.Catalog.levels[shownLevel-1].xp,end=shownLevel<50?ledger.Catalog.levels[shownLevel].xp:start;

        var anchor=new Vector2(end==start?1:Mathf.Clamp01((float)(PresentedHeaderXp(ledger)-start)/(end-start)),1);
        if(profileXp.rectTransform.anchorMax!=anchor)profileXp.rectTransform.anchorMax=anchor;

        var definition=ledger.Catalog.icons.FirstOrDefault(i=>i.id==ProfileIconRules.Resolve(p.icon));var sprite=definition==null?Resources.Load<Sprite>(Art+"AvatarShark"):ProfileCharacter(definition);

        if(sprite!=null && avatar.sprite!=sprite)avatar.sprite=sprite;
        RefreshLobbyReferenceXp();

    }

    void WireCurrency(string path,Action action)

    {

        var target=transform.Find(path);if(target==null)return;

        var b=target.GetComponent<Button>()??target.gameObject.AddComponent<Button>();b.onClick=new Button.ButtonClickedEvent();b.onClick.AddListener(()=>{if(!TimeManager.isGameRunning&&!EndlessRun.Active)action();});

        var image=target.GetComponent<Image>();if(image!=null){image.raycastTarget=true;b.targetGraphic=image;}

        var amount=target.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault();

        if(amount!=null)

        {

            var text=amount.rectTransform;text.anchorMin=new Vector2(.29f,.12f);text.anchorMax=new Vector2(.78f,.88f);text.offsetMin=text.offsetMax=Vector2.zero;

            amount.enableAutoSizing=true;amount.fontSizeMin=20;amount.fontSizeMax=37;amount.textWrappingMode=TextWrappingModes.NoWrap;

        }

        var plus=Button(target,"Plus","+",.79f,.08f,.99f,.92f,()=>{if(!TimeManager.isGameRunning&&!EndlessRun.Active)action();});plus.GetComponentInChildren<TMP_Text>().fontSize=42;

    }

    void Nav(string name,string icon,string key,float x0,float y0,float x1,float y1,Action action)

    {

        var b=Button(chrome,name,"",x0,y0,x1,y1,action);

        b.GetComponent<Image>().color=Color.clear;

        var picture=Icon(b.transform,"Icon",icon,.12f,.27f,.88f,.98f);b.targetGraphic=picture;

        var plate=Panel(b.transform,"CaptionPlate","NavyButton",.015f,.005f,.985f,.29f,new Color(1,1,1,.94f));plate.transform.SetAsFirstSibling();

        var caption=b.transform.Find("Label").GetComponent<TMP_Text>();

        caption.rectTransform.anchorMin=new Vector2(.02f,.02f);caption.rectTransform.anchorMax=new Vector2(.98f,.30f);

        caption.rectTransform.offsetMin=caption.rectTransform.offsetMax=Vector2.zero;

        caption.fontSize=caption.fontSizeMax=28;caption.fontSizeMin=name=="Event"?18:21;caption.color=HarborSettingsStyle.Cream;User(caption,T(key));

    }

    Vector2 lastLayoutSize;

    Vector2 lastSafeMin,lastSafeMax;


    Rect lastSafeArea;

    Vector2 profileLayoutSize,rewardLayoutSize;

    void LateUpdate()

    {
        if(!chrome)return;
        RefreshLobbyVisibility();

        RefreshHybridLobbyBackdrop();

        RefreshHybridModalSize();ResizeServiceInformation();
        if((screen=="coins"||screen=="gems")&&modal!=null&&body!=null&&modal.rect.size!=shopReferenceSize)StyleShopReference(screen=="gems");
        if(screen=="nickname"&&modal!=null&&body!=null&&modal.rect.size!=nicknameReferenceSize)StyleNicknameReference();

        if(screen=="profile"&&modal!=null&&body!=null&&modal.rect.size!=profileLayoutSize&&AccountLocalStore.Ledger!=null)RenderProfile(AccountLocalStore.Ledger);

        if((screen=="missions"||screen=="login")&&modal!=null&&body!=null&&modal.rect.size!=rewardLayoutSize&&AccountLocalStore.Ledger!=null)

        {

            if(screen=="missions")RenderMissions(AccountLocalStore.Ledger);else RenderLogin(AccountLocalStore.Ledger);

        }

        var root=(RectTransform)transform;

        var state=(TimeManager.isGameRunning,CanvasScript.isGameOver,EndlessRun.Active);
        float scale=presentationCanvas.scaleFactor;
        if(!layoutDirty&&state==layoutState&&scale==lastCanvasScale&&root.rect.size==lastLayoutSize&&Screen.safeArea==lastSafeArea&&chrome.anchorMin==lastSafeMin&&chrome.anchorMax==lastSafeMax)return;
        layoutState=state;layoutDirty=false;lastCanvasScale=scale;
        bool hudMode=FullUIHudPresentation.RunMode(runMode,presentationCanvas);
        RefreshSportsLobbyVisibility(hudMode);


        lastLayoutSize=root.rect.size;lastSafeArea=Screen.safeArea;

        lastSafeMin=chrome.anchorMin;lastSafeMax=chrome.anchorMax;

        // All header controls share the safe-area basis while retaining their existing parents/callbacks.

        float ratio=chrome.rect.width/Mathf.Max(1,chrome.rect.height);

        float top=1-.02f*ratio,bottom=top-.12f*ratio;

        FitCanvasBounds(chrome.Find("Profile") as RectTransform,.02f,bottom,.40f,top);

        FitCanvasBounds(transform.Find("UI/Top/Resource/Jewel") as RectTransform,.415f,bottom+.025f*ratio,.64f,top-.025f*ratio);

        FitCanvasBounds(transform.Find("UI/Top/Resource/Coin") as RectTransform,.655f,bottom+.025f*ratio,.88f,top-.025f*ratio);

        FitCanvasBounds(transform.Find("UI/Top/Setting/Image") as RectTransform,.895f,bottom+.025f*ratio,.985f,top-.025f*ratio);

        float titleTop=bottom-.028f*ratio,titleBottom=titleTop-.13f*ratio;

        FitCanvasBounds(transform.Find("UI/Main/Center/ArtCraftChapterPlate") as RectTransform,.075f,titleBottom,.925f,titleTop);

        FitCanvasBounds(transform.Find("UI/Main/Center/ChapterTitle") as RectTransform,.10f,titleBottom+.01f*ratio,.90f,titleTop-.01f*ratio);

        if(!hudMode)FitCanvasBounds(runMode,.35f,titleBottom-.065f*ratio,.65f,titleBottom-.01f*ratio);

        // Reserve the complete rewarded-ad row (176px + margins) above the side shortcuts.

        float shortcutTop=titleBottom-.235f*ratio,shortcutBottom=shortcutTop-.17f*ratio;

        FitCanvasBounds(chrome.Find("Event") as RectTransform,.035f,shortcutBottom,.195f,shortcutTop);

        FitCanvasBounds(chrome.Find("Login") as RectTransform,.805f,shortcutBottom,.965f,shortcutTop);

        FitCanvasBounds(chrome.Find("LevelPass") as RectTransform,.035f,shortcutBottom-.195f*ratio,.195f,shortcutBottom-.025f*ratio);

        FitCanvasBounds(transform.Find("NoticeLobby/Notices") as RectTransform,.805f,shortcutBottom-.195f*ratio,.965f,shortcutBottom-.025f*ratio);

        float dockBottom=.025f*ratio,dockTop=dockBottom+(hybridLobbyReady?.215f:.185f)*ratio;

        FitCanvasBounds(transform.Find("UI/Main/Bottom/HarborDock") as RectTransform,.025f,dockBottom,.975f,dockTop);

        string[] buttons={"Skin_Button","Upgrade_Button","Story_Button"};

        for(int i=0;i<buttons.Length;i++)

        {

            float x=hybridLobbyReady?.025f+i*.318f:.035f+i*.315f;

            FitCanvasBounds(transform.Find("UI/Main/Bottom/"+buttons[i]) as RectTransform,x,dockBottom+.008f*ratio,x+(hybridLobbyReady?.314f:.30f),dockTop-.008f*ratio);

        }

        LayoutHybridLobbyControls();

        LayoutHybridLobbyStartHint(ratio,dockTop);

        LayoutSportsLobby(hudMode);
        conceptDirty=true;
        RefreshLobbyVisibility();

    }

    void StyleLobbyDock()

    {

        var bottom=transform.Find("UI/Main/Bottom");if(bottom==null)return;

        var dock=Panel(bottom,"HarborDock","CardFrame",-.025f,-.12f,1.025f,1.03f,Color.white);dock.transform.SetAsFirstSibling();

        for(int i=1;i<3;i++)Panel(dock.transform,"Divider"+i,null,i/3f,.16f,i/3f+.0015f,.84f,new Color(.10f,.24f,.31f,.18f));

        foreach(var button in bottom.GetComponentsInChildren<Button>(true))

        {

            var image=button.GetComponent<Image>();if(image!=null)image.color=Color.clear;

            var selected=button.transform.Find("ReferenceSelected");if(selected!=null)selected.gameObject.SetActive(false);

            var icon=button.transform.Find("Icon") as RectTransform;if(icon!=null){HarborSettingsStyle.Place(icon,.29f,.30f,.71f,.98f);button.targetGraphic=icon.GetComponent<Image>();}

            var label=button.transform.Find("Label")?.GetComponent<TMP_Text>();if(label!=null){HarborSettingsStyle.Place(label.transform,.025f,.04f,.975f,.29f);label.fontSize=label.fontSizeMax=36;label.fontSizeMin=28;label.color=HarborSettingsStyle.Ink;}

        }

    }

    void FitCanvasBounds(RectTransform target,float x0,float y0,float x1,float y1)

    {

        if(target==null)return;

        var root=chrome;var parent=(RectTransform)target.parent;

        Vector3 a=parent.InverseTransformPoint(root.TransformPoint(new Vector3(root.rect.xMin+x0*root.rect.width,root.rect.yMin+y0*root.rect.height)));

        Vector3 b=parent.InverseTransformPoint(root.TransformPoint(new Vector3(root.rect.xMin+x1*root.rect.width,root.rect.yMin+y1*root.rect.height)));

        target.anchorMin=target.anchorMax=parent.pivot;target.pivot=new Vector2(.5f,.5f);target.anchoredPosition=(a+b)*.5f;target.sizeDelta=b-a;

    }

    bool Option2Modal => modal != null && screen is "coins" or "gems" or "event" or "endless_result";

    void Open(string name,string title,bool close=true)

    {

        hybridModalReady=false;if(name!="event")weeklyInformationOpen=false;

        if(name!="profile")HideProfileTooltip();

        if(modal!=null){modal.gameObject.SetActive(false);Destroy(modal.gameObject);}viewGeneration++;screen=name;countdown=null;

        SetConceptDrawer(false);

        modal=Rect(transform,"AccountModal",0,0,1,1);modal.SetAsLastSibling();

        Panel(modal,"Shade",null,0,0,1,1,new Color(0,0,0,.88f)).raycastTarget=true;

        modal.gameObject.AddComponent<MobileSafeArea>();

        var frame=Panel(modal,"Frame","PanelFrame",.025f,.065f,.975f,.94f,Color.white).rectTransform;

        var header=Panel(frame,"Header","CardFrame",.018f,.905f,.982f,.984f,Color.white);

        var titleLabel=Label(header.transform,"Title",title,49,.035f,.08f,.84f,.92f,TextAlignmentOptions.MidlineLeft);titleLabel.color=HarborSettingsStyle.Ink;

        if(close){var closeButton=Button(frame,"Close","X",.85f,.905f,.96f,.974f,Close,modalLifetime:true);closeButton.GetComponent<Image>().sprite=HarborSettingsArt.Current.closeButton;closeButton.GetComponent<Image>().pixelsPerUnitMultiplier=1;closeButton.GetComponentInChildren<TMP_Text>().color=HarborSettingsStyle.Cream;}

        status=Label(frame,"Status","",24,.06f,.012f,.94f,.052f);

        body=Rect(frame,"Body",.035f,.065f,.965f,.895f);

        if(Option2Modal)

        {

            CasualPopupArt.Apply(frame.GetComponent<Image>(),"main-panel");header.enabled=false;

            // Reserve the source fin cap above the live header.

            header.rectTransform.anchorMin=new Vector2(.055f,.825f);header.rectTransform.anchorMax=new Vector2(.945f,.895f);

            body.anchorMax=new Vector2(.965f,.815f);

            var exit=frame.Find("Close")?.GetComponent<Button>();

            if(exit!=null){HarborSettingsStyle.Place(exit.transform,.85f,.825f,.95f,.895f);CasualPopupArt.Close(exit);}

        }

        StyleHybridOpen();

    }

    public void Close(){if(screen=="level_reward"&&!AcknowledgeShownLevelReward())return;if(requiredName||EndlessRun.Active&&EndlessRun.Finished)return;weeklyInformationOpen=false;if(modal!=null){modal.gameObject.SetActive(false);Destroy(modal.gameObject);modal=null;}screen=null;selectedIcon=null;HideProfileTooltip();viewGeneration++;}

    void Message(string key){User(status,T(key));StyleHybridStoreStatus(key);RefreshMissionProfileStatus();}

    bool Change(Func<AccountLedger,bool> action,string failure="account.save_failed")

    {bool success=AccountLocalStore.Change(action);Message(success?"common.saved":failure);return success;}

    const string ProfileArt="UI/ProfileCollection20261027/";

    public void ShowProfile()

    {

        if(requiredName){ShowNickname();return;}

        // Keep the same safe-area modal and frame when switching profile tabs.
        if(screen!="profile"||modal==null||profileReferenceWasActive!=ProfileReferenceActive)Open("profile",T("passport.title"));
        else{viewGeneration++;countdown=null;User(status,"");}
        profileReferenceWasActive=ProfileReferenceActive;
        var l=AccountLocalStore.Ledger;

        if(l==null){User(status,AccountLocalStore.Error??T("account.save_failed"));return;}

        var p=l.Current.progress;

        if(string.IsNullOrEmpty(selectedIcon)||!l.Catalog.icons.Any(i=>i.id==selectedIcon))selectedIcon=l.Catalog.icons.FirstOrDefault(i=>i.id==ProfileIconRules.Resolve(p.icon))?.id??l.Catalog.icons[0].id;

        RenderProfile(l);

    }

    void RenderProfile(AccountLedger l)

    {

        foreach(Transform child in body){child.gameObject.SetActive(false);Destroy(child.gameObject);}

        profileTooltip=null;profileTooltipAnchor=null;StyleProfileChrome(l);var p=l.Current.progress;

        var definition=(hybridModalReady?l.Catalog.icons.FirstOrDefault(i=>i.id==ProfileIconRules.Resolve(p.icon)):null)??l.Catalog.icons.First(i=>i.id==selectedIcon);

        float unit=body.rect.width/body.rect.height,top=1-.012f*unit;

        var head=Rect(body,"ProfileHeader",.012f,top-.17f*unit,.988f,top);

        float portraitWidth=head.rect.height/Mathf.Max(1,head.rect.width);

        // The avatar and collection use the same square, editable teal frame.

        var portraitFrame=Rect(head,"AvatarFrame",0,0,portraitWidth,1);

        var portrait=Icon(head,"Avatar",null,portraitWidth*.12f,.12f,portraitWidth*.88f,.88f);portrait.sprite=AiPortrait(definition);portraitFrame.SetAsLastSibling();

        AiSurface(portraitFrame,"Artwork","portrait-frame",0,0,1,1,false).preserveAspect=true;

        float textLeft=portraitWidth+.024f;

        Label(head,"Nickname",AccountLedger.DisplayNickname(p.nickname,T("account.initial_name")),36,textLeft,.53f,.77f,.99f,TextAlignmentOptions.MidlineLeft);

        Label(head,"Level",T("account.level",l.Level),24,textLeft,.23f,.48f,.52f,TextAlignmentOptions.MidlineLeft);

        ProfileButton(head,"EditName",T("account.edit"),.80f,.54f,.99f,.99f,()=>{nicknameDraft=null;ShowNickname();},true);

        long start=l.Catalog.levels[l.Level-1].xp,end=l.Level<50?l.Catalog.levels[l.Level].xp:start;

        float fraction=end==start?1:Mathf.Clamp01((float)(l.Experience-start)/(end-start));

        var track=ProfileSurface(head,"XPTrack","ProgressTrack",textLeft,.025f,.99f,.17f);

        AiProgressFill(track,fraction);

        Label(head,"Progress",end==start?T("account.max"):T("account.xp",(l.Experience-start).ToString("N0"),(end-start).ToString("N0")),21,.49f,.23f,.99f,.52f,TextAlignmentOptions.MidlineRight);

        top-=.182f*unit;

        var growth=ProfileLayoutSurface(body,"AccountLevelAttack","CompactBonus",.012f,top-.067f*unit,.988f,top).rectTransform;

        Label(growth,"Label",T("profile.level_attack",l.AttackPercent.ToString("0.0")),28,.035f,.13f,.965f,.87f).color=HarborSettingsStyle.Ink;

        top-=.079f*unit;

        float tabHeight=(hybridModalReady?HybridProfileTabHeight:.158f)*unit;

        ProfileButton(body,"IconsTab",T("passport.collection")+"  "+l.Catalog.icons.Count(i=>l.IconUnlocked(i.id))+"/"+l.Catalog.icons.Length,.012f,top-tabHeight,.494f,top,()=>{HideProfileTooltip();profileTab="icons";ShowProfile();},profileTab=="icons");

        ProfileButton(body,"RecordsTab",T("account.records"),.506f,top-tabHeight,.988f,top,()=>{HideProfileTooltip();profileTab="records";ShowProfile();},profileTab=="records");

        if(profileTab=="icons"){ProfileIcons(l);return;}

        string[] keys={"time","kills","runs","clears","coins","attack"};

        string[] values={T("account.hours",(p.activeMilliseconds/3600000d).ToString("#,0.##")),p.kills.ToString("N0"),p.runs.ToString("N0"),p.chaptersCleared.ToString("N0"),p.coinsEarned.ToString("N0"),"+"+l.AttackPercent.ToString("0.0")+"%"};

        for(int i=0;i<6;i++)

        {

            float x=.03f+(i%3)*.32f,y=i<3?.40f:.16f;

            var cell=AiSurface(body,"Record_"+keys[i],"detail-plate",x,y,x+.30f,y+.22f).rectTransform;

            Label(cell,"Value",values[i],38,.055f,.43f,.945f,.95f);

            Label(cell,"Label",T("account.stat_"+keys[i]),24,.055f,.06f,.945f,.43f);

        }

        Label(body,"ExperienceNote",T("account.xp_note"),23,.03f,.025f,.97f,.115f,TextAlignmentOptions.TopLeft);

        StyleSportsRecords();

        StyleConceptRecords();
        StyleProfileReference();

    }

    public void ShowIcons(){profileTab="icons";ShowProfile();}

    void ProfileIcons(AccountLedger l)

    {

        float width=body.rect.width,height=body.rect.height,gap=.014f*width;

        float side=(width-5*gap)/4,stride=side+gap,gridTop=height-.445f*width,gridHeight=2*side+gap;

        var content=Scroll(body,"Icons",(gridTop-gridHeight)/height,gridTop/height,2,stride);content.sizeDelta=new Vector2(0,gridHeight);

        float left=(width-(4*side+3*gap))*.5f;

        for(int i=0;i<l.Catalog.icons.Length;i++)

        {

            var d=l.Catalog.icons[i];bool selected=selectedIcon==d.id,current=ProfileIconRules.Resolve(l.Current.progress.icon)==d.id,unlocked=l.IconUnlocked(d.id);

            var slot=Rect(content,"Slot_"+d.id,0,1,0,1);slot.pivot=new Vector2(0,1);slot.sizeDelta=new Vector2(side,side);slot.anchoredPosition=new Vector2(left+(i%4)*stride,-(i/4)*stride);

            var b=Button(slot,"Select","",0,0,1,1,()=>ProfileStampClicked(d.id));b.GetComponent<Image>().color=Color.clear;

            var face=Icon(b.transform,"Portrait",null,.13f,.09f,.88f,.84f);face.sprite=AiPortrait(d);

            AiSurface(b.transform,"PortraitFrame",selected?"selection-outline":"portrait-frame",0,0,1,1,false).preserveAspect=true;

            if(!unlocked)

            {

                face.color=new Color(.48f,.60f,.70f);

                var badge=Icon(b.transform,"Locked",null,.67f,.045f,.95f,.325f);badge.sprite=Resources.Load<Sprite>(AiArt+"badge-lock");

            }

            // Selection is the single gold frame above, without a second nested border.

            if(current){var check=Icon(b.transform,"Equipped",null,.045f,.73f,.27f,.955f);check.sprite=Resources.Load<Sprite>("UI/ArtCraft20261015/Check");check.color=new Color(1,.89f,.42f);}

            if(profileTooltipId==d.id)profileTooltipAnchor=slot;

        }

        var icon=l.Catalog.icons.First(i=>i.id==selectedIcon);var progress=l.ProfileIconView(icon.id);

        bool inUse=selectedIcon==ProfileIconRules.Resolve(l.Current.progress.icon),available=progress.unlocked;

        var detail=PassportSurface(body,"SelectionDetail","DetailPlate",.012f,.016f*width/height,.988f,.216f*width/height).rectTransform;

        Label(detail,"SelectedName",T(icon.title),27,.07f,.60f,.65f,.81f,TextAlignmentOptions.MidlineLeft).fontSizeMin=20;

        Label(detail,"UnlockCondition",ProfileCondition(icon),22,.07f,.42f,.65f,.60f,TextAlignmentOptions.MidlineLeft);

        Label(detail,"UnlockProgress",progress.legacy?T("passport.legacy"):string.IsNullOrEmpty(icon.unlockMetric)?T("passport.tap_locked"):T("mission.progress",progress.value.ToString("N0"),progress.target.ToString("N0")),18,.07f,.24f,.65f,.42f,TextAlignmentOptions.MidlineLeft);

        var apply=ProfileButton(detail,"ApplyIcon",T(inUse?"account.in_use":available?"account.use_icon":"common.locked"),.68f,.53f,.975f,.93f,()=>ApplySelectedProfileIcon(l),available&&!inUse);apply.interactable=available&&!inUse&&AccountLocalStore.CanWrite;if(!apply.interactable){apply.GetComponent<Image>().sprite=Resources.Load<Sprite>(AiArt+"button-disabled");var colors=apply.colors;colors.disabledColor=Color.white;apply.colors=colors;}

        ProfileButton(detail,"CancelSelection",T("account.cancel"),.68f,.07f,.975f,.47f,()=>{HideProfileTooltip();selectedIcon=ProfileIconRules.Resolve(l.Current.progress.icon);ShowProfile();});

        StyleHybridProfileCollection(l,content,detail,icon);

        StyleSportsProfileCollection(l,content,detail);

        StyleConceptProfileCollection(detail);

        if(!MissionProfileSelectionActive&&!string.IsNullOrEmpty(profileTooltipId))ShowProfileTooltip(l);
        StyleProfileReference();

    }

    void ApplySelectedProfileIcon(AccountLedger ledger)
    {
        var id = selectedIcon;
        if (screen != "profile" || profileTab != "icons" || !AccountLocalStore.CanWrite ||
            string.IsNullOrEmpty(id) || !ledger.IconUnlocked(id) || id == ProfileIconRules.Resolve(ledger.Current.progress.icon)) return;
        if (Change(v => v.SetIcon(id))) ShowProfile();
    }

    string ProfileCondition(MasterCatalog.Icon icon)

    {

        switch(icon.unlockMetric)

        {

            case "chapter_clear":return T("passport.unlock_chapter",icon.unlockTarget);

            case "endless_plays":return T("passport.unlock_endless",icon.unlockTarget);

            case "profile_plays":return T("passport.unlock_plays",icon.unlockTarget);

            case "login_days":return T("passport.unlock_login",icon.unlockTarget);

            default:return T("profile.default_icon");

        }

    }

    void ProfileStampClicked(string id)

    {

        var ledger=AccountLocalStore.Ledger;if(ledger==null)return;
        if (MissionProfileSelectionActive)
        {
            // Selection and every visible status change use the same id, in the click callback.
            if (ledger.Catalog.icons.All(icon => icon.id != id)) return;
            selectedIcon = id;
            UpdateMissionProfileSelection(ledger);
            return;
        }


        if(!ledger.IconUnlocked(id))

        {

            if(profileTooltipId==id){HideProfileTooltip();return;}

            profileTooltipId=id;RenderProfile(ledger);return;

        }

        HideProfileTooltip();selectedIcon=id;RenderProfile(ledger);

    }

    void ShowProfileTooltip(AccountLedger ledger)

    {

        var icon=ledger.Catalog.icons.FirstOrDefault(i=>i.id==profileTooltipId);if(icon==null){HideProfileTooltip();return;}

        var progress=ledger.ProfileIconView(icon.id);float unit=body.rect.width/body.rect.height;

        var selectedDetail=body.Cast<Transform>().LastOrDefault(x=>x.name=="SelectionDetail");if(selectedDetail!=null)selectedDetail.gameObject.SetActive(false);

        profileTooltip=PassportSurface(body,"LockedTooltip","TooltipPanel",.045f,.01f*unit,.955f,.242f*unit).rectTransform;

        Label(profileTooltip,"Name",T(icon.title),28,.08f,.60f,.82f,.87f,TextAlignmentOptions.MidlineLeft);

        Label(profileTooltip,"Condition",ProfileCondition(icon),24,.08f,.43f,.955f,.64f,TextAlignmentOptions.MidlineLeft);

        Label(profileTooltip,"Progress",T("mission.progress",progress.value.ToString("N0"),progress.target.ToString("N0")),24,.08f,.22f,.955f,.42f,TextAlignmentOptions.MidlineLeft);

        var close=ProfileButton(profileTooltip,"CloseTooltip","",.875f,.66f,.965f,.91f,HideProfileTooltip);var closeImage=close.GetComponent<Image>();closeImage.sprite=Resources.Load<Sprite>(AiArt+"button-close");closeImage.type=Image.Type.Simple;closeImage.preserveAspect=true;

        StyleHybridProfileTooltip(icon,progress);

        StyleConceptLockedProfile();

    }

    void HideProfileTooltip()

    {

        profileTooltipId=null;profileTooltipAnchor=null;

        var selectedDetail=body!=null?body.Cast<Transform>().LastOrDefault(x=>x.name=="SelectionDetail"):null;if(selectedDetail!=null)selectedDetail.gameObject.SetActive(true);

        if(profileTooltip!=null){profileTooltip.gameObject.SetActive(false);Destroy(profileTooltip.gameObject);profileTooltip=null;}

        RefreshHybridProfileFocus();
        StyleProfileReference();

    }

    void ProfilePointerDown(Vector2 point)

    {

        if(profileTooltip==null)return;

        if(RectTransformUtility.RectangleContainsScreenPoint(profileTooltip,point,null)||profileTooltipAnchor!=null&&RectTransformUtility.RectangleContainsScreenPoint(profileTooltipAnchor,point,null))return;

        HideProfileTooltip();

    }

    const string PassportArt="UI/PassportAttendance20261027/";

    Image PassportSurface(Transform parent,string name,string sprite,float x0,float y0,float x1,float y1,bool sliced=true)

    {

        return AiSurface(parent,name,sprite=="GoldSelection"?"selection-outline":"detail-plate",x0,y0,x1,y1,sprite!="GoldSelection");

    }

    const string ProfilePortraitArt="UI/ProfileChapterAction20261116/";

    static Sprite ProfileCharacter(MasterCatalog.Icon icon)=>Resources.Load<Sprite>(ProfilePortraitArt+"Portrait-"+ProfileIconRules.Resolve(icon.id))??Resources.Load<Sprite>(ProfilePortraitArt+"Portrait-shark");

    const string AiArt="UI/AiCasual20261027/";

    readonly Dictionary<string,Sprite> aiSlices=new();

    Sprite AiSprite(string id)

    {

        if(aiSlices.TryGetValue(id,out var cached))return cached;

        var source=Resources.Load<Sprite>(AiArt+id);if(source==null)return null;

        Rect crop;Vector4 border;

        switch(id)

        {

            // Remove only the atlas's empty margins in UV space; exact PNG/alpha pixels remain intact.

            case "mission_row_normal":crop=new Rect(25,31,600,147);border=new Vector4(49,31,58,34);break;

            case "mission_row_claimable":crop=new Rect(15,30,607,148);border=new Vector4(59,32,51,34);break;

            case "attendance_day":crop=new Rect(39,45,365,386);border=new Vector4(27,21,46,104);break;

            case "attendance_seventh":crop=new Rect(20,57,817,239);border=new Vector4(52,15,47,22);break;

            default:return source;

        }

        var sprite=Sprite.Create(source.texture,crop,new Vector2(.5f,.5f),source.pixelsPerUnit,0,SpriteMeshType.FullRect,border);sprite.name=source.name;aiSlices.Add(id,sprite);return sprite;

    }

    // One uncropped shared sprite for lobby, equipped header, collection and detail.
    static Sprite AiPortrait(MasterCatalog.Icon icon)=>ProfileCharacter(icon);

    Image AiSurface(Transform parent,string name,string sprite,float x0,float y0,float x1,float y1,bool sliced=true)

    {

        var image=Panel(parent,name,null,x0,y0,x1,y1,Color.white);

        image.sprite=AiSprite(sprite);image.type=sliced?Image.Type.Sliced:Image.Type.Simple;

        if(sliced&&image.sprite!=null)image.pixelsPerUnitMultiplier=image.sprite.rect.height/Mathf.Max(1,image.rectTransform.rect.height);

        StyleHybridAiSurface(image,sprite);

        return image;

    }

    Image AiProgressFill(Image track,float fraction)

    {

        fraction=Mathf.Clamp01(fraction);

        var clip=Rect(track.transform,"FillClip",.025f,.19f,.025f+.95f*fraction,.81f);clip.gameObject.AddComponent<RectMask2D>();

        var fill=AiSurface(clip,"Fill","progress-fill",0,0,0,1);

        fill.rectTransform.pivot=new Vector2(0,.5f);fill.rectTransform.sizeDelta=new Vector2(track.rectTransform.rect.width*.95f,0);fill.rectTransform.anchoredPosition=Vector2.zero;

        fill.enabled=fraction>0;return fill;

    }

    Image ProfileSurface(Transform parent,string name,string sprite,float x0,float y0,float x1,float y1)

        =>AiSurface(parent,name,sprite=="ProgressTrack"?"progress-track":"progress-fill",x0,y0,x1,y1);

    Button ProfileButton(Transform parent,string name,string label,float x0,float y0,float x1,float y1,Action action,bool gold=false)

    {

        var button=Button(parent,name,label,x0,y0,x1,y1,action,gold);var image=button.GetComponent<Image>();

        bool tab=name.EndsWith("Tab");image.sprite=Resources.Load<Sprite>(AiArt+(tab?(gold?"tab-selected":"tab-idle"):(gold?"button-primary":"button-secondary")));

        image.type=tab?Image.Type.Simple:Image.Type.Sliced;image.preserveAspect=tab;

        image.pixelsPerUnitMultiplier=image.sprite.rect.height/Mathf.Max(1,image.rectTransform.rect.height);

        var text=button.GetComponentInChildren<TMP_Text>();text.color=tab&&!gold?HarborSettingsStyle.Cream:HarborSettingsStyle.Ink;

        if(tab){text.rectTransform.anchorMin=new Vector2(.07f,.06f);text.rectTransform.anchorMax=new Vector2(.93f,.62f);text.fontSize=text.fontSizeMax=28;text.fontSizeMin=20;}

        if(hybridModalReady)

        {

            if(tab){if(FullUIHybridArt.Tab(button,gold))HarborSettingsStyle.Place(text.transform,.055f,.09f,.945f,.92f);}

            else if(name!="CloseTooltip")FullUIHybridArt.Bind(button,gold);

        }

        return button;

    }

    Image ProfileLayoutSurface(Transform parent,string name,string sprite,float x0,float y0,float x1,float y1)

        =>AiSurface(parent,name,"detail-plate",x0,y0,x1,y1);

    void StyleAiChrome(float aspect)

    {

        Canvas.ForceUpdateCanvases();var frame=(RectTransform)modal.Find("Frame");

        float w=Mathf.Min(modal.rect.width*.89f,modal.rect.height*.92f/aspect),h=w*aspect;

        frame.anchorMin=frame.anchorMax=new Vector2(.5f,.5f);frame.sizeDelta=new Vector2(w,h);frame.anchoredPosition=Vector2.zero;

        var shell=frame.GetComponent<Image>();shell.sprite=Resources.Load<Sprite>(AiArt+"modal_body");shell.type=Image.Type.Sliced;

        // Zero horizontal borders make a full-width three-slice. Top 280px / bottom 336px stay uniform; only the 20px band extends.

        shell.pixelsPerUnitMultiplier=shell.sprite.rect.width/w;

        body.anchorMin=new Vector2(.085f,.105f*w/h);body.anchorMax=new Vector2(.915f,1-.325f*w/h);

        var header=frame.Find("Header").GetComponent<Image>();header.sprite=null;header.color=Color.clear;

        header.rectTransform.anchorMin=new Vector2(.235f,1-.282f*w/h);header.rectTransform.anchorMax=new Vector2(.805f,1-.165f*w/h);

        var title=header.transform.Find("Title").GetComponent<TMP_Text>();title.rectTransform.anchorMin=Vector2.zero;title.rectTransform.anchorMax=Vector2.one;

        title.fontSize=title.fontSizeMax=43;title.fontSizeMin=26;title.alignment=TextAlignmentOptions.Center;title.textWrappingMode=TextWrappingModes.NoWrap;

        var oldIcon=header.transform.Find("HeadingIcon");if(oldIcon!=null)oldIcon.gameObject.SetActive(false);

        var close=frame.Find("Close").GetComponent<Image>();close.sprite=Resources.Load<Sprite>(AiArt+"button-close");close.type=Image.Type.Simple;close.preserveAspect=true;

        User(close.GetComponentInChildren<TMP_Text>(),"");close.rectTransform.anchorMin=new Vector2(.84f,1-.278f*w/h);close.rectTransform.anchorMax=new Vector2(.935f,1-.183f*w/h);

        status.rectTransform.anchorMin=new Vector2(.12f,.065f*w/h);status.rectTransform.anchorMax=new Vector2(.88f,.097f*w/h);status.fontSize=status.fontSizeMax=18;

        Canvas.ForceUpdateCanvases();

        StyleHybridChrome(aspect);

    }

    void StyleProfileChrome(AccountLedger ledger)

    {

        if(ProfileReferenceActive)
        {
            StyleProfileReferenceChrome(profileTab=="records",FitProfileReferenceFrame());
            profileLayoutSize=modal.rect.size;return;
        }

        float aspect=HybridExpandedProfileSelection(ledger)?1.72f:1.47f;

        if(hybridModalReady&&profileTab=="icons")aspect=HybridProfileCollectionAspect(ledger);

        StyleAiChrome(aspect);StyleSportsProfileChrome();StyleConceptProfileChrome();profileLayoutSize=modal.rect.size;

    }



    void CollectionFrame()

    {

        var frame=(RectTransform)modal.Find("Frame");float h=Mathf.Min(.90f,chrome.rect.width*1.62f/Mathf.Max(1,chrome.rect.height));

        frame.anchorMin=new Vector2(.04f,.5f-h*.5f);frame.anchorMax=new Vector2(.96f,.5f+h*.5f);

        Canvas.ForceUpdateCanvases();

    }

    public void ShowNickname()

    {

        var referenceBackdrop=CreateNicknameReferenceBackdrop();
        Open("nickname",T("account.nickname"),!requiredName);var l=AccountLocalStore.Ledger;
        AttachNicknameReferenceBackdrop(referenceBackdrop);

        if(l==null){Message("account.save_failed");return;}var p=l.Current.progress;

        var frame=(RectTransform)modal.Find("Frame");frame.anchorMin=new Vector2(.055f,.27f);frame.anchorMax=new Vector2(.945f,.75f);

        body.anchorMin=new Vector2(.045f,.14f);body.anchorMax=new Vector2(.955f,.86f);

        var close=frame.Find("Close")?.GetComponent<Button>();if(close!=null){close.onClick.RemoveAllListeners();close.onClick.AddListener(CancelNickname);}

        nicknameDraft??=p.nickname;

        Label(body,"NameCost",string.IsNullOrEmpty(p.nickname)?T("account.first_name"):T("account.rename_cost",l.Catalog.renameGems),29,.03f,.83f,.97f,.99f,TextAlignmentOptions.MidlineLeft);

        var inputRect=Panel(body,"NameField","CardFrame",.03f,.50f,.97f,.82f,Color.white).rectTransform;

        var edge=inputRect.gameObject.AddComponent<Outline>();edge.effectColor=new Color(1,.83f,.26f);edge.effectDistance=new Vector2(3,-3);

        var input=inputRect.gameObject.AddComponent<TMP_InputField>();

        var inputImage=inputRect.GetComponent<Image>();inputImage.raycastTarget=true;input.targetGraphic=inputImage;

        var viewport=Rect(inputRect,"Viewport",.04f,.30f,.96f,.95f);viewport.gameObject.AddComponent<RectMask2D>();

        var inputText=Label(viewport,"Text",nicknameDraft,34,0,0,1,1,TextAlignmentOptions.MidlineLeft);

        // TMP's input and label must agree: plain-text IME composition adds no <u> tags.

        input.richText=false;inputText.richText=false;input.isRichTextEditingAllowed=false;

        input.onValidateInput=(text,index,ch)=>ch=='<'||ch=='>'||char.IsControl(ch)?'\0':ch;

        inputText.raycastTarget=true;input.textComponent=(TextMeshProUGUI)inputText;input.textViewport=viewport;input.characterLimit=128;input.lineType=TMP_InputField.LineType.SingleLine;

        var placeholder=Label(viewport,"Placeholder",T("account.name_hint",l.Catalog.minName,AccountLedger.NicknameLimit),25,0,0,1,1,TextAlignmentOptions.MidlineLeft);placeholder.color=new Color(.35f,.47f,.53f);input.placeholder=placeholder;

        var counter=Label(inputRect,"Counter","",23,.55f,.02f,.96f,.29f,TextAlignmentOptions.MidlineRight);

        input.SetTextWithoutNotify(nicknameDraft);

        Label(body,"NameNote",T("account.name_note"),24,.03f,.30f,.97f,.49f,TextAlignmentOptions.TopLeft);

        Label(body,"SaveRule",T(requiredName?"account.name_required":"account.name_cancel_note"),23,.03f,.15f,.97f,.30f,TextAlignmentOptions.TopLeft);

        var save=Button(body,"SaveName",T("account.save_name"),requiredName?.03f:.50f,.01f,.97f,.15f,()=>{

            if(Change(x=>x.Rename(input.text),"account.name_failed")){requiredName=false;nicknameDraft=null;ShowProfile();}

        },true);

        if(!requiredName)Button(body,"CancelName",T("account.cancel"),.03f,.01f,.47f,.15f,CancelNickname);

        void Changed(string value)

        {

            nicknameDraft=value;bool valid=AccountLedger.TryNormalizeNickname(value,l.Catalog.minName,l.Catalog.maxName,out var normalized,out int length);

            User(counter,T("account.name_counter",length,AccountLedger.NicknameLimit));counter.color=valid?new Color(.05f,.18f,.29f):new Color(.65f,.14f,.1f);

            save.interactable=valid&&normalized!=p.nickname&&(string.IsNullOrEmpty(p.nickname)||l.Current.gems>=l.Catalog.renameGems);

        }

        input.onValueChanged.AddListener(Changed);Changed(input.text);

        StyleHybridNickname();
        StyleNicknameReference();

    }

    void CancelNickname(){if(requiredName)return;nicknameDraft=null;ShowProfile();}

    RectTransform Scroll(Transform parent,string name,float y0,float y1,int count,float rowHeight)

    {

        var holder=Rect(parent,name,0,y0,1,y1);var scroll=holder.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;

        var view=Rect(holder,"Viewport",0,0,1,1);view.gameObject.AddComponent<RectMask2D>();var hit=view.gameObject.AddComponent<Image>();hit.color=new Color(1,1,1,.001f);hit.raycastTarget=true;

        var content=Rect(view,"Content",0,1,1,1);content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(0,Math.Max(1,count)*rowHeight);

        scroll.viewport=view;scroll.content=content;scroll.scrollSensitivity=55;scroll.inertia=true;

        return content;

    }

    RectTransform Row(RectTransform content,int index,float height,string name)

    {

        var r=Panel(content,name,"CardFrame",0,1,1,1,Color.white).rectTransform;r.pivot=new Vector2(.5f,1);r.anchoredPosition=new Vector2(0,-index*height);r.sizeDelta=new Vector2(0,height-14);return r;

    }

    const string RewardArt="UI/MissionAttendanceC20261027/";

    Image RewardSurface(Transform parent,string name,string sprite,float x0,float y0,float x1,float y1,bool sliced=true)

        =>AiSurface(parent,name,sprite.StartsWith("ProgressTrack")?"progress-track":sprite.StartsWith("ProgressFill")?"progress-fill":"detail-plate",x0,y0,x1,y1,sliced);

    Button RewardButton(Transform parent,string name,string text,float x0,float y0,float x1,float y1,Action action,string style)

    {

        var button=Button(parent,name,text,x0,y0,x1,y1,action,style=="gold");var image=button.GetComponent<Image>();bool tab=name.StartsWith("Tab_");

        image.sprite=Resources.Load<Sprite>(AiArt+(tab?(style=="gold"?"tab-selected":"tab-idle"):style=="gold"?"button-primary":style=="cream"?"button-disabled":"button-secondary"));

        image.type=tab?Image.Type.Simple:Image.Type.Sliced;image.preserveAspect=tab;image.pixelsPerUnitMultiplier=image.sprite.rect.height/Mathf.Max(1,image.rectTransform.rect.height);

        var label=button.GetComponentInChildren<TMP_Text>();label.color=tab&&style!="gold"?HarborSettingsStyle.Cream:HarborSettingsStyle.Ink;label.fontSize=label.fontSizeMax=29;label.fontSizeMin=20;

        if(tab){label.rectTransform.anchorMin=new Vector2(.07f,.06f);label.rectTransform.anchorMax=new Vector2(.93f,.62f);}

        var colors=button.colors;colors.disabledColor=Color.white;button.colors=colors;

        if(hybridModalReady)

        {

            if(tab){if(FullUIHybridArt.Tab(button,style=="gold"))HarborSettingsStyle.Place(label.transform,.055f,.09f,.945f,.92f);}

            else FullUIHybridArt.Bind(button,style=="gold");

        }

        return button;

    }

    void StyleRewardChrome(float aspect,string icon)

    {

        StyleAiChrome(aspect);rewardLayoutSize=modal.rect.size;

        if(KoreanConceptStyle.Active && icon=="MissionIcon")

        {

            var frame=modal.Find("Frame");KoreanConceptStyle.Workshop(frame.GetComponent<Image>());

            var header=frame.Find("Header");

            var emblem=header.Find("HeadingIcon")?.GetComponent<Image>() ?? SportsDashboardStyle.Part(header,"HeadingIcon");

            emblem.sprite=Resources.Load<Sprite>(Art+"MissionIcon");emblem.color=Color.white;emblem.preserveAspect=true;

            emblem.raycastTarget=false;emblem.gameObject.SetActive(emblem.sprite!=null);

            SportsBox(emblem.transform,.06f,.14f,.23f,.70f);

            SportsBox(header.Find("Title"),.24f,.12f,.93f,.76f);
            KoreanConceptStyle.Type(header.Find("Title")?.GetComponent<TMP_Text>(),136,96);

        }

    }



    void ClearRewardBody()

    {

        foreach(Transform child in body){child.gameObject.SetActive(false);Destroy(child.gameObject);}countdown=null;

    }

    public void ShowMissions()

    {

        if(missionTab=="Login")missionTab="Daily";

        Open("missions",T("mission.title"));var l=AccountLocalStore.Ledger;if(l==null){Message("account.save_failed");return;}

        RenderMissions(l);

    }

    void RenderMissions(AccountLedger l)

    {

        ClearRewardBody();var definitions=l.Catalog.missions.Where(m=>m.period==missionTab).ToArray();

        StyleRewardChrome(hybridModalReady ? 1.48f : 1.37f,"MissionIcon");

        long utc=AccountRuntimeClock.Utc;displayedMissionPeriod=l.Period(missionTab,utc);

        float unit=body.rect.width/body.rect.height,top=1-.01f*unit;MissionTabs(top,.112f*unit);

        top-=.124f*unit;countdown=Label(body,"Reset","",24,.025f,top-.043f*unit,.975f,top,TextAlignmentOptions.MidlineRight);RefreshCountdown(l);if(KoreanConceptStyle.Active)countdown.color=KoreanConceptStyle.Cream;

        top-=.055f*unit;int completed=definitions.Count(d=>l.MissionView(d,utc).value>=d.target),available=definitions.Count(d=>{var p=l.MissionView(d,utc);return p.value>=d.target&&!p.claimed;});

        var summary=ProfileLayoutSurface(body,"MissionProgress","CompactBonus",.012f,top-.062f*unit,.988f,top).rectTransform;

        Label(summary,"Count",T("mission.completed_count",completed,definitions.Length),27,.035f,.08f,.62f,.92f,TextAlignmentOptions.MidlineLeft).color=HarborSettingsStyle.Ink;

        Label(summary,"Available",available>0?T("login.available")+"  "+available:"",24,.64f,.08f,.965f,.92f,TextAlignmentOptions.MidlineRight).color=new Color(.75f,.31f,.035f);

        top-=.074f*unit;float rowHeight=body.rect.width*.255f;

        float foot = .13f*unit;
        var content=Scroll(body,"MissionList",foot,top,definitions.Length,rowHeight);
        string shownTab = missionTab, shownPeriod = displayedMissionPeriod;
        var claimAll = RewardButton(body,"ClaimAll",T("mission.claim_all"),.14f,.012f,.86f,foot-.012f*unit,()=>
        {
            if (missionTab == shownTab && Change(x=>x.ClaimMissionTab(shownTab,shownPeriod,AccountRuntimeClock.Utc))) ShowMissions();
        },available>0?"gold":"cream");
        claimAll.interactable=available>0 && AccountLocalStore.CanWrite;

        for(int i=0;i<definitions.Length;i++)

        {

            var d=definitions[i];var progress=l.MissionView(d,utc);bool ready=progress.value>=d.target;

            var row=Row(content,i,rowHeight,d.id);var surface=row.GetComponent<Image>();surface.sprite=AiSprite(ready&&!progress.claimed?"mission_row_claimable":"mission_row_normal");surface.type=Image.Type.Sliced;surface.pixelsPerUnitMultiplier=surface.sprite.rect.height/Mathf.Max(1,row.rect.height);surface.color=progress.claimed?new Color(.82f,.91f,.97f):Color.white;

            if(d.coin>0&&d.gem>0)

            {

                Icon(row,"CoinReward","CoinShopIcon",.025f,.55f,.09f,.86f);Label(row,"CoinAmount",l.MissionRewardCoins(d).ToString("N0"),23,.09f,.55f,.185f,.86f);

                Icon(row,"GemReward","GemShopIcon",.025f,.14f,.09f,.46f);Label(row,"GemAmount",d.gem.ToString("N0"),23,.09f,.14f,.185f,.46f);

            }

            else

            {

                Icon(row,"RewardIcon",d.gem>0?"GemShopIcon":"CoinShopIcon",.035f,.34f,.175f,.87f);

                Label(row,"RewardAmount",(d.gem>0?d.gem:l.MissionRewardCoins(d)).ToString("N0"),30,.025f,.08f,.185f,.35f);

            }

            Label(row,"Title",MissionDisplayTitle(d),31,.215f,.58f,.97f,.94f,TextAlignmentOptions.MidlineLeft);

            var track=RewardSurface(row,"ProgressTrack","ProgressTrackC",.215f,.18f,.69f,.40f);

            float fraction=Mathf.Clamp01((float)progress.value/d.target);

            AiProgressFill(track,fraction);

            string progressUnit=KoreanConceptStyle.Active&&d.metric=="play_seconds"?"초":"";
            Label(track.transform,"Progress",T("mission.progress",Math.Min(progress.value,d.target).ToString("N0")+progressUnit,d.target.ToString("N0")+progressUnit),22,.035f,.05f,.965f,.95f).color=HarborSettingsStyle.Cream;

            Label(row,"State",T(progress.claimed?"common.claimed":ready?"login.available":"mission.in_progress"),20,.215f,.42f,.69f,.57f,TextAlignmentOptions.MidlineLeft);

            var button=RewardButton(row,"Claim",T(progress.claimed?"common.claimed":ready?"common.claim":"mission.go"),.735f,.12f,.975f,.45f,()=>{if(!ready){Close();return;}if(Change(x=>x.ClaimMission(d.id,progress.period,AccountRuntimeClock.Utc)))ShowMissions();},progress.claimed?"cream":ready?"gold":"navy");

            button.interactable=!progress.claimed&&(!ready||AccountLocalStore.CanWrite);

            if(progress.claimed){button.GetComponentInChildren<TMP_Text>().color=new Color(.27f,.43f,.47f);var check=Icon(row,"ClaimedCheck",null,.92f,.72f,.96f,.88f);check.sprite=Resources.Load<Sprite>("UI/ArtCraft20261015/Check");check.color=new Color(.16f,.48f,.47f);}

            StyleHybridMissionRow(row,ready,progress.claimed,button);

            if(KoreanConceptStyle.Active&&missionTab=="Achievement"&&progress.claimed)

            {

                User(row.Find("State")?.GetComponent<TMP_Text>(),"수령 완료");

                User(button.GetComponentInChildren<TMP_Text>(),"수령 완료");

            }

        }
        StyleMissionReference(l);
        for(int i=0;i<definitions.Length;i++)
            if(l.MissionView(definitions[i],utc).claimed)
                DimClaimedMissionReward(content.GetChild(i));

    }

    void MissionTabs(float top,float height)

    {

        string[] tabs={"Daily","Weekly","Achievement"};

        for(int i=0;i<tabs.Length;i++)

        {

            string tab=tabs[i];var b=RewardButton(body,"Tab_"+tab,T("mission."+tab),.012f+i*.329f,top-height,.329f+i*.329f,top,()=>{missionTab=tab;ShowMissions();},tab==missionTab?"gold":"cream");

            var label=b.GetComponentInChildren<TMP_Text>();label.fontSize=label.fontSizeMax=KoreanConceptStyle.Active?56:30;label.fontSizeMin=22;
            if(KoreanConceptStyle.Active)FullUIHybridArt.Tab(b,tab==missionTab);

        }

    }

    public void ShowLogin()

    {

        missionTab="Login";Open("login",T("login.title"));var ledger=AccountLocalStore.Ledger;

        if(ledger==null){Message("account.save_failed");return;}

        RenderLogin(ledger);

    }

    void RenderLogin(AccountLedger l)

    {

        ClearRewardBody();StyleRewardChrome(hybridModalReady?1.47f:1.64f,"LoginIcon");displayedMissionPeriod=l.Period("Daily",AccountRuntimeClock.Utc);

        long utc=AccountRuntimeClock.Utc;bool available=l.CanClaimLogin(utc);int days=l.Current.progress.loginDays;

        int claimed=days%7;if(!available&&claimed==0&&days>0)claimed=7;

        float unit=body.rect.width/body.rect.height,top=1-.01f*unit;

        var summary=Rect(body,"LoginProgress",.012f,top-.10f*unit,.988f,top);

        var calendar=Icon(summary,"Calendar",null,.005f,.04f,.12f,.96f);calendar.sprite=Resources.Load<Sprite>(RewardArt+"CalendarIcon");

        Label(summary,"Total",T("login.total_days",days),30,.15f,.51f,.98f,1.04f,TextAlignmentOptions.MidlineLeft);

        Label(summary,"Cycle",T("login.cycle"),22,.15f,.15f,.98f,.63f,TextAlignmentOptions.MidlineLeft).textWrappingMode=TextWrappingModes.NoWrap;

        var track=RewardSurface(summary,"CycleTrack","ProgressTrackC",.15f,.005f,.98f,.20f);

        AiProgressFill(track,claimed/7f);

        top-=.112f*unit;countdown=Label(body,"Reset","",23,.025f,top-.042f*unit,.975f,top,TextAlignmentOptions.MidlineRight);RefreshCountdown(l);

        top-=.054f*unit;float gridTop=top,tileHeight=.245f*unit,gap=.012f*unit;

        foreach(var reward in l.Catalog.loginRewards.Where(r=>r.day<=6))

        {

            int index=reward.day-1;bool today=available&&index==claimed,done=index<claimed;float x=.012f+(index%3)*.329f,y=gridTop-(index/3)*(tileHeight+gap);

            var tile=Button(body,"LoginDay"+reward.day,"",x,y-tileHeight,x+.317f,y,()=>{if(today)ClaimLogin();},today);

            var tileImage=tile.GetComponent<Image>();tileImage.sprite=AiSprite("attendance_day");tileImage.type=Image.Type.Sliced;tileImage.pixelsPerUnitMultiplier=tileImage.sprite.rect.height/Mathf.Max(1,tileImage.rectTransform.rect.height);tileImage.color=done?new Color(.79f,.89f,.97f):Color.white;

            if(today)AiSurface(tile.transform,"TodayOutline","selection-outline",0,0,1,1);

            tile.interactable=today&&AccountLocalStore.CanWrite;var colors=tile.colors;colors.disabledColor=Color.white;tile.colors=colors;

            Label(tile.transform,"Day",(today?T("login.today")+" · ":"")+T("login.day",reward.day),26,.07f,.77f,.93f,.97f).color=HarborSettingsStyle.Cream;

            Icon(tile.transform,"Reward",reward.gem>0?"GemShopIcon":"CoinShopIcon",.31f,.39f,.69f,.74f);

            Label(tile.transform,"Amount",(reward.gem>0?reward.gem:l.DisplayRewardCoins(reward.coin)).ToString("N0"),31,.06f,.21f,.94f,.43f);

            Label(tile.transform,"State",T(done?"common.claimed":today?"login.available":"login.upcoming"),21,.07f,.07f,.93f,.23f);

            if(done){var check=Icon(tile.transform,"Done","Check",.80f,.50f,.95f,.71f);check.sprite=Resources.Load<Sprite>("UI/ArtCraft20261015/Check");}

        }

        top=gridTop-2*tileHeight-gap-.017f*unit;

        var final=l.Catalog.loginRewards.Single(r=>r.day==7);bool seventhToday=available&&claimed==6,seventhDone=claimed==7;

        var banner=Button(body,"LoginDay7","",.012f,top-.39f*unit,.988f,top,()=>{if(seventhToday)ClaimLogin();},seventhToday);

        var bannerImage=banner.GetComponent<Image>();bannerImage.sprite=AiSprite("attendance_seventh");bannerImage.type=Image.Type.Sliced;bannerImage.pixelsPerUnitMultiplier=bannerImage.sprite.rect.height/Mathf.Max(1,bannerImage.rectTransform.rect.height);

        banner.interactable=seventhToday&&AccountLocalStore.CanWrite;var bannerColors=banner.colors;bannerColors.disabledColor=Color.white;banner.colors=bannerColors;

        var character=Icon(banner.transform,"Character",null,.005f,.025f,.59f,.975f);character.sprite=Resources.Load<Sprite>(PassportArt+"TralaleroThreeLegs");

        Label(banner.transform,"Day",T("login.day",7),30,.59f,.73f,.94f,.93f);

        Label(banner.transform,"Special",T("login.final_day"),23,.59f,.64f,.94f,.77f);

        Icon(banner.transform,"CoinReward","CoinShopIcon",.62f,.39f,.75f,.62f);Label(banner.transform,"CoinAmount",l.DisplayRewardCoins(final.coin).ToString("N0"),34,.76f,.39f,.97f,.62f);

        Icon(banner.transform,"GemReward","GemShopIcon",.62f,.17f,.75f,.39f);Label(banner.transform,"GemAmount",final.gem.ToString("N0"),34,.76f,.17f,.97f,.39f);

        Label(banner.transform,"State",T(seventhDone?"common.claimed":seventhToday?"login.available":"login.upcoming"),21,.59f,.075f,.94f,.19f);

        top-=.402f*unit;

        var hint=PassportSurface(body,"AttendancePortrait","DetailPlate",.012f,top-.080f*unit,.988f,top,false).rectTransform;

        Label(hint,"UnlockInfo",T("passport.attendance_hint"),20,.07f,.22f,.80f,.78f,TextAlignmentOptions.MidlineLeft).textWrappingMode=TextWrappingModes.NoWrap;

        Label(hint,"Progress",Math.Min(days,10)+" / 10",23,.81f,.22f,.965f,.78f,TextAlignmentOptions.MidlineRight);

        top-=.092f*unit;

        var claim=RewardButton(body,"ClaimToday",T(available?"login.claim_today":"common.claimed"),.012f,top-.085f*unit,.988f,top,ClaimLogin,available?"gold":"cream");claim.interactable=available&&AccountLocalStore.CanWrite;

        StyleHybridAttendance(l,available,claimed);
        StyleAttendanceReference(l,available,claimed);

    }

    void ClaimLogin(){if(Change(v=>v.ClaimLogin(AccountRuntimeClock.Utc)))ShowLogin();}

    void RefreshCountdown(AccountLedger ledger)

    {

        if(countdown==null)return;

        if(missionTab=="Achievement"){User(countdown,T("mission.lifetime"));return;}

        long now=AccountRuntimeClock.Utc;

        long seconds=Math.Max(0,NextReset(ledger,missionTab=="Login"?"Daily":missionTab,now).ToUnixTimeSeconds()-Math.Max(now,ledger.Current.progress.clockUtc));

        User(countdown,T("mission.reset",(seconds/3600).ToString("00")+":"+(seconds/60%60).ToString("00")+":"+(seconds%60).ToString("00")));

    }

    static DateTimeOffset NextReset(AccountLedger l,string period,long utc)

    {

        var shifted=DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(Math.Max(utc,l.Current.progress.clockUtc),0,253401609600L)).AddMinutes(l.Catalog.utcOffsetMinutes).AddHours(-l.Catalog.resetHour);

        var day=shifted.Date.AddDays(1);if(period=="Weekly")while((((int)day.DayOfWeek+6)%7)+1!=l.Catalog.weekStart)day=day.AddDays(1);

        return new DateTimeOffset(day,TimeSpan.Zero).AddHours(l.Catalog.resetHour).AddMinutes(-l.Catalog.utcOffsetMinutes);

    }

    void Buy(MasterCatalog.Product p,Action refresh)

    {

        int generation=viewGeneration;StorePurchaseBridge.Buy(p,(ok,key)=>{if(this==null||generation!=viewGeneration)return;refresh();Message(key);});

    }

    public void ShowStore(bool gems)

    {

        Open(gems?"gems":"coins",T(gems?"store.gems":"store.coins"));var l=AccountLocalStore.Ledger;if(l==null){Message("account.save_failed");return;}

        Label(body,"Balance",T("store.balance",l.Current.coins.ToString("N0"),l.Current.gems.ToString("N0")),29,.03f,.89f,.97f,.99f);

        var products=l.Catalog.products.Where(p=>p.kind==(gems?"GemCash":"CoinExchange")).ToArray();var content=Scroll(body,"Products",.13f,.88f,products.Length,300);

        for(int i=0;i<products.Length;i++)

        {

            var d=products[i];var row=Row(content,i,300,d.id);Icon(row,"ProductIcon",gems?"GemShopIcon":"CoinShopIcon",.03f,.19f,.28f,.89f);

            Label(row,"Amount",T(gems?"store.gem_amount":"store.coin_amount",(gems?d.gem:d.coin).ToString("N0")),38,.3f,.56f,.96f,.95f);

            var offer=gems?StorePurchaseBridge.Offer(d):null;string value=gems?offer?.localizedPrice??T("store.unavailable"):T("store.exchange",d.cost.ToString("N0"));

            var b=Button(row,"Buy",value,.3f,.1f,.96f,.52f,()=>{if(gems)Buy(d,()=>ShowStore(true));else if(Change(x=>x.Exchange(d.id),"store.insufficient")){ShowStore(false);Message("common.saved");}},true);

            b.interactable=gems?StorePurchaseBridge.CanPurchase(d):d.enabled&&AccountLocalStore.CanWrite;

        }

        if(gems)Button(body,"Restore",T("store.restore"),.1f,.015f,.9f,.12f,()=>{int generation=viewGeneration;StorePurchaseBridge.Restore((ok,key)=>{if(this!=null&&generation==viewGeneration)Message(key);});});

        StyleHybridStore(gems);
        StyleShopReference(gems);

    }

    public void ShowEvent(){ranks.Clear();rankPage=null;RenderRanking();LoadRanks(null);}

    void LoadRanks(object next)

    {

        int generation=++rankRequestGeneration;Message("event.loading");EndlessLeaderboard.Ensure().Load(page=>{

            if(this==null||screen!="event"||rankRequestGeneration!=generation)return;

            rankPage=page;if(page.error==null)ranks.AddRange(page.rows.Where(row=>!ranks.Any(old=>old.rank==row.rank&&old.score==row.score&&old.name==row.name)));

            RenderRanking();if(page.error!=null&&ranks.Count>0)Message("event.offline");

        },next);

    }

    void RenderRanking()

    {

        Open("event",T("event.endless"));

        var hero=Panel(body,"ChallengeHeader","NavyButton",.02f,.79f,.98f,.985f,Color.white).rectTransform;

        Icon(hero,"Trophy","EventIcon",.015f,.02f,.27f,.98f);

        var heroTitle=Label(hero,"Heading",T("event.ranking"),37,.29f,.58f,.97f,.92f,TextAlignmentOptions.MidlineLeft);heroTitle.color=HarborSettingsStyle.Ink;

        var rule=Label(hero,"Rules",T("event.rules_short"),25,.29f,.10f,.96f,.59f,TextAlignmentOptions.MidlineLeft);rule.color=HarborSettingsStyle.Ink;

        var headings=Panel(body,"ColumnHeaders","NavyButton",.02f,.715f,.98f,.775f,Color.white).rectTransform;

        foreach(var label in new[]{Label(headings,"Rank",T("event.rank_column"),25,.02f,0,.17f,1),Label(headings,"Name",T("account.nickname"),25,.22f,0,.62f,1,TextAlignmentOptions.MidlineLeft),Label(headings,"Score",T("event.record_column"),25,.65f,0,.98f,1)})label.color=HarborSettingsStyle.Ink;

        var content=Scroll(body,"Leaderboard",.28f,.71f,Math.Max(1,ranks.Count),118);

        if(ranks.Count==0)

        {

            var empty=Panel(body,"RankingState","CardFrame",.02f,.29f,.98f,.70f,Color.white).rectTransform;

            Icon(empty,"Trophy","EventIcon",.36f,.52f,.64f,.94f);

            string state=rankPage==null?"event.loading":rankPage.error==null?"event.empty":"event.offline";

            Label(empty,"State",T(state),29,.08f,.27f,.92f,.52f);

            if(rankPage?.error!=null)Button(empty,"Retry",T("event.refresh"),.27f,.06f,.73f,.24f,ShowEvent,true);

        }

        for(int i=0;i<ranks.Count;i++)

        {

            var data=ranks[i];var row=Row(content,i,118,"Rank"+data.rank);

            var medal=Panel(row,"RankBadge",data.rank<=3?"ActionButton":"NavyButton",.025f,.15f,.15f,.85f,Color.white);

            var place=Label(medal.transform,"Rank",data.rank.ToString("N0"),35,.04f,.04f,.96f,.96f);place.color=data.rank<=3?HarborSettingsStyle.Ink:HarborSettingsStyle.Ink;

            Label(row,"Player",AccountLedger.DisplayNickname(data.name,T("account.player")),30,.19f,.1f,.61f,.9f,TextAlignmentOptions.MidlineLeft);

            Label(row,"Score",EndlessRules.Describe(data.score,EndlessRules.LastChapter),26,.63f,.1f,.98f,.9f);

        }

        if(rankPage?.next!=null)Button(body,"More",T("event.more"),.66f,.225f,.98f,.28f,()=>LoadRanks(rankPage.next));

        Label(body,"PublicNote",T("event.public_note"),20,.03f,.225f,rankPage?.next!=null?.64f:.97f,.28f,TextAlignmentOptions.MidlineLeft);

        string own=T("event.none");try{long best=Math.Max(EndlessLeaderboard.ReadRecord(EndlessLeaderboard.Owner).localBest,rankPage?.mine?.score??0);if(best>0)own=EndlessRules.Describe(best,EndlessRules.LastChapter);}catch{own=T("account.save_failed");}

        string rank=rankPage?.mine!=null&&rankPage.mine.rank>0?T("event.rank",rankPage.mine.rank.ToString("N0")):"—";

        var mine=Panel(body,"OwnRecord","NavyButton",.02f,.12f,.98f,.22f,Color.white).rectTransform;

        var mineTitle=Label(mine,"Title",T("event.mine"),24,.04f,.55f,.96f,.95f,TextAlignmentOptions.MidlineLeft);mineTitle.color=HarborSettingsStyle.Ink;

        var mineValue=Label(mine,"Value",rank+" · "+own,29,.04f,.05f,.96f,.57f,TextAlignmentOptions.MidlineLeft);mineValue.color=HarborSettingsStyle.Ink;

        Button(body,"Start",T("event.start"),.05f,.005f,.95f,.11f,()=>{Close();if(!EndlessRun.StartChallenge()){ShowEvent();Message("account.save_failed");}},true);

        StyleHybridRanking();

    }

    public void ShowEndlessResult()

    {

        requiredName=false;Open("endless_result",T("event.result"),false);

        Icon(body,"Trophy","EventIcon",.28f,.64f,.72f,.94f);

        Label(body,"Score",EndlessRules.Describe(EndlessRun.Result,EndlessRules.LastChapter),46,.04f,.49f,.96f,.63f);

        Label(body,"Eligibility",T(!EndlessRun.ResultSaved?"account.save_failed":EndlessRun.ResultEligible?"event.queued":"event.local"),28,.04f,.37f,.96f,.48f);

        Button(body,"Retry",T("event.retry"),.08f,.19f,.92f,.32f,()=>EndlessRun.StartChallenge(),true);

        Button(body,"Lobby",T("event.lobby"),.08f,.035f,.92f,.165f,EndlessRun.ReturnToLobby);

        StyleHybridEndlessResult();

    }

    static RectTransform Rect(Transform parent,string name,float x0,float y0,float x1,float y1)

    {

        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;

    }

    Image Panel(Transform parent,string name,string art,float x0,float y0,float x1,float y1,Color color)

    {

        var image=Rect(parent,name,x0,y0,x1,y1).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;

        if(art!=null)

        {

            var shared=HarborSettingsArt.Current;

            image.sprite=art switch{"PanelFrame" or "CardFrame"=>Resources.Load<Sprite>("UI/ArtCraft20261015/Card"),"ActionButton"=>Resources.Load<Sprite>("UI/ArtCraft20261015/Primary"),"NavyButton"=>shared.navyButton,_=>Resources.Load<Sprite>(Art+art)};

            image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=image.sprite!=null&&image.sprite.rect.width>128?4:1;

        }

        if(art!=null&&Option2Modal&&image.transform.IsChildOf(modal))

        {

            if(hybridModalReady&&art=="NavyButton"&&(name is "ColumnHeaders" or "OwnRecord" or "RankBadge"))image.sprite=HarborSettingsArt.Current.navyButton;

            else if(!hybridModalReady||!FullUIHybridArt.Apply(image,art=="ActionButton"?"button-primary":"item-card"))

                CasualPopupArt.Apply(image,art=="ActionButton"?"button-primary":"content-card");

        }

        return image;

    }

    Image Icon(Transform parent,string name,string art,float x0,float y0,float x1,float y1)

    {

        var i=Panel(parent,name,null,x0,y0,x1,y1,Color.white);i.type=Image.Type.Simple;i.preserveAspect=true;if(art!=null)i.sprite=Resources.Load<Sprite>(LightArt+(art=="CoinShopIcon"?"RewardCoin":art=="GemShopIcon"?"RewardGem":art))??Resources.Load<Sprite>(Art+art);return i;

    }

    TMP_Text Label(Transform parent,string name,string value,float size,float x0,float y0,float x1,float y1,TextAlignmentOptions align=TextAlignmentOptions.Center)

    {

        var label=Rect(parent,name,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)label.font=font;

        var material=Resources.Load<Material>("UI/ArtCraft20261015/TextInk");if(material!=null)label.fontSharedMaterial=material;

        label.fontSize=size;label.fontSizeMin=Mathf.Min(size,Mathf.Max(14,size*.78f));label.fontSizeMax=size;label.enableAutoSizing=true;label.color=new Color(.05f,.18f,.29f);label.alignment=align;

        label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Ellipsis;label.raycastTarget=false;User(label,value);return label;

    }

    Button Button(Transform parent,string name,string value,float x0,float y0,float x1,float y1,Action action,bool gold=false,bool modalLifetime=false)

    {

        var image=Panel(parent,name,gold?"ActionButton":"CardFrame",x0,y0,x1,y1,Color.white);image.raycastTarget=true;var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;

        var colors=b.colors;colors.disabledColor=new Color(.72f,.76f,.78f,.8f);b.colors=colors;

        int generation=modal!=null&&image.transform.IsChildOf(modal)?viewGeneration:-1;
        var owningModal=modalLifetime?modal:null;

        // Persistent chrome survives body/tab generations, but never a different modal.
        b.onClick.AddListener(()=>{bool current=modalLifetime?owningModal!=null&&modal==owningModal:generation<0||generation==viewGeneration;if(b!=null&&b.isActiveAndEnabled&&b.interactable&&current)action();});

        Label(image.transform,"Label",value,30,.035f,.06f,.965f,.94f);

        if(hybridModalReady&&modal!=null&&image.transform.IsChildOf(modal)&&(name is not "Select" and not "CloseTooltip")&&!name.StartsWith("LoginDay",StringComparison.Ordinal))FullUIHybridArt.Bind(b,gold);

        else if(Option2Modal&&image.transform.IsChildOf(modal))CasualPopupArt.Bind(b,gold);

        return b;

    }

    static void User(TMP_Text target,string value)
    {
        if(!target)return;
        if(!target.richText && target.text==value &&
            (!target.TryGetComponent<MaterTextBinding>(out var binding) || !binding.enabled))return;
        target.richText=false;
        MaterText.SetUserText(target,value);
    }

}

