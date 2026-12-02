using IndianOceanAssets.ShooterSurvival.Account;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Latest gallery changes. Native AccountLobbyUI remains the only data/action owner.
public sealed partial class AccountLobbyUI
{
    bool conceptDrawerOpen;
    RectTransform conceptDrawer;
    Button conceptMenu, conceptDismiss;
    bool conceptWasKorean;
    static readonly string[] conceptHiddenShortcuts = { "Event", "LevelPass", "Login", "Sports shortcut rail" };

    void StyleConceptProfileChrome()
    {
        if (!KoreanConceptStyle.Active || modal == null) return;
        var frame = modal.Find("Frame");
        SportsBox(frame,.02f,.06f,.98f,.94f);
        KoreanConceptStyle.Skin(frame.GetComponent<Image>(), "passport");
        SportsBox(body,.035f,.025f,.965f,.865f);
        var header = frame.Find("Header");
        SportsBox(header,.10f,.875f,.88f,.995f);
        KoreanConceptStyle.Skin(header.GetComponent<Image>(), "passport-header");
        var stripes = header.Find("Sports diagonals"); if (stripes != null) stripes.gameObject.SetActive(false);
        var title = header.Find("Title")?.GetComponent<TMP_Text>();
        if (title != null) { User(title, "여권"); KoreanConceptStyle.Type(title, 72, 36); }
        SportsBox(frame.Find("Close"),.88f,.926f,.985f,.996f);
        KoreanConceptStyle.Close(frame.Find("Close")?.GetComponent<Button>());
        var oldBook=header.Find("Concept passport book"); if(oldBook!=null)oldBook.gameObject.SetActive(false);
        if (title != null) { User(title, "상어 여행 여권"); SportsBox(title.transform, .23f, .07f, .77f, .73f); }
    }

    void StyleConceptProfileHeader()
    {
        if (!KoreanConceptStyle.Active || body == null) return;
        var head = HybridActiveChild(body, "ProfileHeader");
        if (head == null) return;
        KoreanConceptStyle.Row(head, "Concept header card", -.01f, -.49f, 1.01f, 1.015f);
        KoreanConceptStyle.Skin(head.Find("Concept header card").GetComponent<Image>(),"paper-rounded");
        var edit = head.Find("EditName")?.GetComponent<Button>();
        if (edit != null)
        {
            SportsBox(edit.transform, .80f, .61f, .92f, .96f);
            KoreanConceptStyle.Action(edit);
            var label = edit.GetComponentInChildren<TMP_Text>();
            // Existing pencil sprite, not a font glyph that may be absent on Android.
            var pencil = Resources.Load<Sprite>("UI/ConceptsKorean20261106/pencil");
            if (pencil != null)
            {
                User(label, ""); var image = SportsDashboardStyle.Part(edit.transform, "Concept pencil");
                image.sprite = pencil; image.preserveAspect = true; SportsBox(image.transform, .14f, .14f, .86f, .86f);
            }
            else { User(label, "편집"); KoreanConceptStyle.Type(label, 24, 18); }
        }
        var growth = HybridActiveChild(body, "AccountLevelAttack");
        if (growth != null) { KoreanConceptStyle.Skin(growth.GetComponent<Image>(), "growth-ribbon"); KoreanConceptStyle.Type(growth.Find("Label")?.GetComponent<TMP_Text>(), 34, 24); }
        KoreanConceptStyle.Type(head.Find("Nickname")?.GetComponent<TMP_Text>(), 46, 30);
        KoreanConceptStyle.Type(head.Find("Level")?.GetComponent<TMP_Text>(), 30, 23);
        KoreanConceptStyle.Type(head.Find("Progress")?.GetComponent<TMP_Text>(), 27, 20);
        foreach (string tabName in new[] { "IconsTab", "RecordsTab" })
        {
            var tab = HybridActiveChild(body, tabName); if (tab == null) continue;
            bool selected = tabName == "IconsTab" ? profileTab == "icons" : profileTab == "records";
            FullUIHybridArt.Tab(tab.GetComponent<Button>(), selected);
            KoreanConceptStyle.Type(tab.GetComponentInChildren<TMP_Text>(), 40, 25);
            FullUIHybridArt.TextColor(tab.GetComponentInChildren<TMP_Text>(), selected ? KoreanConceptStyle.Ink : KoreanConceptStyle.Cream);
            var line = tab.Find("Active underline")?.GetComponent<Image>(); if (line != null) line.enabled = false;
        }
    }

    void StyleConceptProfileCollection(RectTransform detail)
    {
        if (!KoreanConceptStyle.Active) return;
        StyleConceptProfileHeader(); KoreanConceptStyle.Skin(detail.GetComponent<Image>(), "row");
        var collection = HybridActiveChild(body, "Icons");
        if (collection != null)
        {
            KoreanConceptStyle.Row(collection, "Concept collection ticket", -.01f, -.01f, 1.01f, 1.01f);
            KoreanConceptStyle.Skin(collection.Find("Concept collection ticket").GetComponent<Image>(),"paper-rounded");
        }
        foreach (var text in detail.GetComponentsInChildren<TMP_Text>(true))
            if (text.transform.parent == detail) text.margin = new Vector4(16, 0, 16, 0);
        var point = KoreanConceptStyle.Decoration(detail, "Concept selection point", "selection-pointer", .44f, .97f, .56f, 1.075f);
        point.transform.SetAsFirstSibling();
        KoreanConceptStyle.Type(detail.Find("SelectedName")?.GetComponent<TMP_Text>(), 46, 28);
        KoreanConceptStyle.Type(detail.Find("UnlockCondition")?.GetComponent<TMP_Text>(), 29, 21);
        KoreanConceptStyle.Type(detail.Find("UnlockProgress")?.GetComponent<TMP_Text>(), 25, 19);
        KoreanConceptStyle.Type(detail.Find("SelectedState")?.GetComponent<TMP_Text>(), 28, 20);
        var divider=detail.Find("Divider"); if(divider!=null)divider.gameObject.SetActive(false);
        KoreanConceptStyle.Skin(detail.GetComponent<Image>(),"paper-rounded");
        if(detail.Find("SelectedPortrait")==null && AccountLocalStore.Ledger!=null)
        {
            foreach(var candidate in AccountLocalStore.Ledger.Catalog.icons)
                if(candidate.id==selectedIcon)
                {
                    var slot=Rect(detail,"SelectedPortrait",.67f,.30f,.97f,.95f);
                    var picture=Icon(slot,"Portrait",null,0,0,1,1); picture.sprite=AiPortrait(candidate); picture.preserveAspect=true; break;
                }
        }
        var portrait=detail.Find("SelectedPortrait");
        if(portrait!=null)
        {
            SportsBox(portrait,.67f,.30f,.97f,.95f);
            SportsBox(detail.Find("SelectedName"),.06f,.74f,.67f,.95f);
            SportsBox(detail.Find("SelectedState"),.06f,.58f,.67f,.74f);
            SportsBox(detail.Find("UnlockCondition"),.06f,.41f,.67f,.59f);
            SportsBox(detail.Find("UnlockProgress"),.06f,.30f,.67f,.44f);
        }
        var cancel = detail.Find("CancelSelection"); if (cancel != null) cancel.gameObject.SetActive(false);
        var apply = detail.Find("ApplyIcon")?.GetComponent<Button>();
        if (apply != null)
        {
            SportsBox(apply.transform, .14f, .02f, .86f, .29f);
            KoreanConceptStyle.Action(apply, apply.interactable);
            KoreanConceptStyle.Type(apply.GetComponentInChildren<TMP_Text>(), 44, 26);
        }
    }

    void StyleConceptLockedProfile()
    {
        if (!KoreanConceptStyle.Active || profileTooltip == null) return;
        KoreanConceptStyle.Skin(profileTooltip.GetComponent<Image>(), "row");
        var inset = profileTooltip.Find("NavyInset"); if (inset != null) inset.gameObject.SetActive(false);
        // This card is informational. Locked selection never replaces selectedIcon.
        foreach (var text in profileTooltip.GetComponentsInChildren<TMP_Text>(true)) text.color = KoreanConceptStyle.Ink;
        var portrait = profileTooltip.Find("Portrait")?.GetComponent<Image>();
        if (portrait != null) SportsDashboardStyle.Portrait(portrait, true);
        var badge = Label(profileTooltip, "Concept locked state", "미해금", 22, .64f, .73f, .85f, .96f);
        KoreanConceptStyle.Type(badge, 30, 24);
        KoreanConceptStyle.Skin(profileTooltip.GetComponent<Image>(),"paper-rounded");
        SportsBox(profileTooltip.Find("Name"),.25f,.64f,.64f,.88f);
        KoreanConceptStyle.Type(profileTooltip.Find("Name")?.GetComponent<TMP_Text>(),42,30);
        SportsBox(profileTooltip.Find("Condition"),.25f,.38f,.94f,.65f);
        KoreanConceptStyle.Type(profileTooltip.Find("Condition")?.GetComponent<TMP_Text>(),30,24,true);
        SportsBox(profileTooltip.Find("Portrait"),.035f,.15f,.235f,.86f);
        SportsBox(profileTooltip.Find("Progress"),.25f,.09f,.52f,.35f);
        KoreanConceptStyle.Type(profileTooltip.Find("Progress")?.GetComponent<TMP_Text>(),28,22);
        SportsBox(badge.transform,.66f,.64f,.86f,.88f);
    }

    void StyleConceptRecords()
    {
        if (!KoreanConceptStyle.Active) return;
        StyleConceptProfileHeader();
        var attack = HybridActiveChild(body, "Record_attack"); if (attack != null) attack.gameObject.SetActive(false);
        var tab = HybridActiveChild(body, "RecordsTab") as RectTransform;
        float top = tab != null ? tab.anchorMin.y - .025f : .65f;
        float bottom = .14f, gap = .018f, height = (top - bottom - gap * 2) / 3;
        string[] keys = { "time", "kills", "runs", "clears", "coins" };
        for (int i = 0; i < keys.Length; i++)
        {
            var card = HybridActiveChild(body, "Record_" + keys[i]); if (card == null) continue;
            float x = i == 4 ? .02f : .02f + (i % 2) * .49f;
            float y = top - (i / 2 + 1) * height - i / 2 * gap;
            SportsBox(card, x, y, i == 4 ? .98f : x + .47f, y + height);
            KoreanConceptStyle.Skin(card.GetComponent<Image>(), "row");
            SportsBox(card.Find("Label"), .30f, .43f, .95f, .65f);
            KoreanConceptStyle.Type(card.Find("Label")?.GetComponent<TMP_Text>(),32,24);
            SportsBox(card.Find("Value"), .30f, .12f, .95f, .43f);
            var icon = card.Find("StatisticIcon");
            SportsBox(icon, .04f, .10f, .27f, .68f);
            KoreanConceptStyle.Type(card.Find("Value")?.GetComponent<TMP_Text>(), 36, 20, true);
        }
    }

    void EnsureConceptDrawer()
    {
        if (conceptMenu != null) return;
        // Transparent native Button closes the drawer and consumes outside taps.
        conceptDismiss = Button(chrome, "Concept drawer dismiss", "", 0, 0, 1, 1, () => SetConceptDrawer(false));
        conceptDismiss.GetComponent<Image>().sprite = null; conceptDismiss.GetComponent<Image>().color = new Color(0,0,0,.58f);
        conceptDrawer = Rect(chrome, "Concept menu drawer", .57f, .42f, .97f, .77f);
        var background = conceptDrawer.gameObject.AddComponent<Image>(); KoreanConceptStyle.Skin(background,"passport"); background.type=Image.Type.Sliced; background.raycastTarget = true;
        var inset=Panel(conceptDrawer,"Concept menu paper",null,.035f,.025f,.965f,.97f,Color.white);KoreanConceptStyle.Skin(inset,"paper-rounded");inset.raycastTarget=false;
        var close=Button(conceptDrawer,"Close drawer","×",.39f,.85f,.61f,.93f,()=>SetConceptDrawer(false));
        close.GetComponent<Image>().color=Color.clear;KoreanConceptStyle.Type(close.GetComponentInChildren<TMP_Text>(),70,50);
        close.GetComponentInChildren<TMP_Text>().enabled=false;
        for(int side=0;side<2;side++){
            var stroke=SportsDashboardStyle.Part(close.transform,"Concept close stroke "+side);stroke.sprite=HarborSettingsStyle.Rounded;stroke.type=Image.Type.Sliced;stroke.color=KoreanConceptStyle.Ink;stroke.raycastTarget=false;
            SportsBox(stroke.transform,.25f,.43f,.75f,.57f);stroke.transform.localRotation=Quaternion.Euler(0,0,side==0?45:-45);
        }
        string[] titles = { "무한 모드", "레벨 패스", "출석", "메일함", "공지", "미션", "설정" };
        string[] icons={"EventIcon","PassIcon","LoginIcon",null,null,"MissionIcon",null};
        System.Action[] actions = { ShowEvent, ShowPass, ShowLogin, ShowMailboxInformation, () => { SetConceptDrawer(false); LobbyNoticeUI.Current?.Open(); }, ShowMissions, () => canvas.SettingsMenu() };
        for (int i = 0; i < titles.Length; i++)
        {
            int index = i;
            bool compact=i==3||i==4;
            float x0=compact ? (i==3?.07f:.52f):.07f,x1=compact ? (i==3?.48f:.93f):.93f;
            int row=i==6?4:i==5?3:i;
            float y0=compact?.035f:.71f-row*.15f,y1=compact?.22f:.85f-row*.15f;
            var button = Button(conceptDrawer, "Entry " + i, titles[i], x0,y0,x1,y1,
                () => { SetConceptDrawer(false); actions[index](); });
            KoreanConceptStyle.Action(button); button.interactable = true;
            KoreanConceptStyle.Skin(button.GetComponent<Image>(),"paper-rounded");
            button.GetComponent<Image>().pixelsPerUnitMultiplier=2;
            var label=button.GetComponentInChildren<TMP_Text>();KoreanConceptStyle.Type(label,40,26);
            SportsBox(label.transform,compact?.04f:.32f,compact?.08f:.14f,.96f,compact?.42f:.86f);
            var icon=SportsDashboardStyle.Part(button.transform,"Concept menu icon");icon.raycastTarget=false;icon.preserveAspect=true;
            icon.sprite=i==6?Resources.Load<Sprite>("UI/LobbyHeaderFinalC/SettingsIcon"):i==0?KoreanConceptStyle.Sprite("infinity"):i==4?Resources.Load<Sprite>("UI/Notice20261019/NoticeIcon"):icons[i]!=null?Resources.Load<Sprite>("UI/Account20261018/"+icons[i]):null;
            SportsBox(icon.transform,compact?.22f:.06f,compact?.45f:.16f,compact?.78f:.30f,compact?.94f:.84f);
            if(i==3)
            {
                // This entry opens read-only availability information; mail service remains unavailable.
                SportsDashboardStyle.Paint(icon,new Color(.78f,.93f,1),KoreanConceptStyle.Ink,3,8);
                for(int side=0;side<2;side++){
                    var flap=SportsDashboardStyle.Part(icon.transform,"Envelope flap "+side);flap.color=KoreanConceptStyle.Ink;flap.raycastTarget=false;
                    SportsBox(flap.transform,side==0?.05f:.48f,.52f,side==0?.52f:.95f,.57f);flap.transform.localRotation=Quaternion.Euler(0,0,side==0?-28:28);
                }
                SportsBox(label.transform,.04f,.20f,.96f,.45f);KoreanConceptStyle.Type(label,34,26);
                var pending=Label(button.transform,"Service unavailable","준비 중",19,.06f,.055f,.94f,.20f);KoreanConceptStyle.Type(pending,19,16);
            }
        }
        conceptMenu = Button(chrome, "Concept menu", "메뉴", .82f, .69f, .97f, .77f, () => SetConceptDrawer(!conceptDrawerOpen));
        KoreanConceptStyle.Action(conceptMenu,true);
        conceptMenu.GetComponent<Image>().pixelsPerUnitMultiplier=3;
        User(conceptMenu.GetComponentInChildren<TMP_Text>(), "");
        var menuIcon = SportsDashboardStyle.Part(conceptMenu.transform, "Concept hamburger");
        menuIcon.sprite = KoreanConceptStyle.Sprite("hamburger"); menuIcon.preserveAspect = true;
        SportsBox(menuIcon.transform, .20f, .20f, .80f, .80f);
        SetConceptDrawer(false);
    }

    void SetConceptDrawer(bool open)
    {
        conceptDrawerOpen = open;
        if (conceptDrawer != null) conceptDrawer.gameObject.SetActive(open);
        if (conceptDismiss != null) conceptDismiss.gameObject.SetActive(open);
    }

    void TickConceptDrawer(bool lobby, bool overlay)
    {
        bool active = KoreanConceptStyle.Active;
        if (active && lobby) EnsureConceptDrawer();
        var fabric=transform.Find("UI/Top/Concept lobby fabric");
        if(fabric!=null)fabric.gameObject.SetActive(active&&lobby&&!overlay);
        if (!active || !lobby || overlay) SetConceptDrawer(false);
        if (conceptMenu != null) conceptMenu.gameObject.SetActive(active && lobby && !overlay);
        if (active || conceptWasKorean)
        {
            foreach (string name in conceptHiddenShortcuts)
            { var child = chrome.Find(name); if (child != null) child.gameObject.SetActive(!active); }
            var notice = transform.Find("NoticeLobby/Notices"); if (notice != null) notice.gameObject.SetActive(!active);
        }
        conceptWasKorean = active;
    }

    void LayoutConceptLobby(bool hudMode, float ratio, float headerBottom, float headerTop, float bandBottom, float bandTop)
    {
        if (!KoreanConceptStyle.Active) return;
        EnsureConceptDrawer();
        var strip = transform.Find("UI/Top/Sports account strip"); if (strip != null) KoreanConceptStyle.Skin(strip.GetComponent<Image>(), "button-paper");
        foreach(string currencyName in new[]{"Coin","Jewel"})
        {
            var plus=transform.Find("UI/Top/Resource/"+currencyName+"/Plus")?.GetComponent<Image>();
            KoreanConceptStyle.Skin(plus,"gold");
        }
        var fabric=SportsDashboardStyle.Part(transform.Find("UI/Top"),"Concept lobby fabric");
        fabric.sprite=KoreanConceptStyle.Sprite("fabric");fabric.type=Image.Type.Simple;fabric.color=Color.white;fabric.raycastTarget=false;
        FitCanvasBounds(fabric.rectTransform,0,bandBottom-.11f*ratio,1,headerBottom);fabric.transform.SetAsFirstSibling();
        fabric.gameObject.SetActive(!hudMode && (modal==null || !modal.gameObject.activeInHierarchy) &&
            (canvas.youWinUI==null || !canvas.youWinUI.activeInHierarchy) && (canvas.gameOverUI==null || !canvas.gameOverUI.activeInHierarchy));
        var title = transform.Find("UI/Main/Center/ChapterTitle");
        var plate = transform.Find("UI/Main/Center/ArtCraftChapterPlate") ?? title?.Find("Sports chapter plate");
        if (plate != null)
        {
            FitCanvasBounds(plate as RectTransform, .025f, bandBottom, .62f, bandTop);
            KoreanConceptStyle.Skin(plate.GetComponent<Image>(), "row");
            var chapter=FindFirstObjectByType<ChapterProgression>();
            if(chapter!=null)
            {
                var illustration=SportsDashboardStyle.Part(plate,"Concept chapter destination");
                illustration.sprite=Resources.Load<Sprite>("UI/FullUIHybrid20261029/LoadingDestinations/chapter-"+chapter.chapter);
                illustration.type=Image.Type.Simple;illustration.preserveAspect=true;illustration.color=Color.white;illustration.raycastTarget=false;
                SportsBox(illustration.transform,.035f,.15f,.33f,.74f);
            }
            var stripes = plate.Find("Sports diagonals"); if (stripes != null) stripes.gameObject.SetActive(false);
        }
        if (title != null) FitCanvasBounds(title as RectTransform, .24f, bandBottom + .065f * ratio, .58f, bandTop - .055f * ratio);
        KoreanConceptStyle.Type(sportsChapterNumber, 29, 20);
        KoreanConceptStyle.Type(sportsChapterTitle, 43, 25);
        if (!hudMode)
        {
            FitCanvasBounds(runMode, .24f, bandBottom + .025f * ratio, .59f, bandBottom + .065f * ratio);
            SportsDashboardStyle.Paint(runMode.GetComponent<Image>(), Color.clear, Color.clear, 0);
            KoreanConceptStyle.Type(runModeLabel, 26, 18);
        }
        float menuTop = bandBottom - .015f * ratio;
        FitCanvasBounds(conceptMenu.transform as RectTransform, .88f, menuTop - .075f * ratio, .965f, menuTop);
        FitCanvasBounds(conceptDrawer, .645f, menuTop - .66f * ratio, .985f, menuTop - .085f * ratio);
        var dock = transform.Find("UI/Main/Bottom/HarborDock");
        if (dock != null) KoreanConceptStyle.Skin(dock.GetComponent<Image>(), "dock");
        foreach(string name in new[]{"Skin_Button","Upgrade_Button","Story_Button"})
        {
            var item=transform.Find("UI/Main/Bottom/"+name);if(item==null)continue;
            KoreanConceptStyle.Row(item,"Concept dock caption",.16f,.025f,.84f,.31f);
            KoreanConceptStyle.Skin(item.Find("Concept dock caption").GetComponent<Image>(),"button-paper");
            var caption=item.Find("Label")?.GetComponent<TMP_Text>();
            if(caption!=null) { SportsBox(caption.transform,.18f,.04f,.82f,.30f); KoreanConceptStyle.Type(caption,34,22); }
        }
        conceptDismiss.transform.SetAsLastSibling(); conceptDrawer.SetAsLastSibling(); conceptMenu.transform.SetAsLastSibling();
    }
}
