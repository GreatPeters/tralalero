using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// B compact-information presentation only. Existing ledger/store callbacks remain authoritative.
public sealed partial class AccountLobbyUI
{
    sealed class PassRewardCell
    {
        public int level;
        public bool premium;
        public Image surface;
        public Button button;
        public TMP_Text state;
        public int lastState = -1;
        public Image coin, gem, marker;
        public TMP_Text coins, gems;
        public float rowHeight;
    }

    readonly List<PassRewardCell> passCells = new();
    readonly List<Image> passLevelBadges = new();
    readonly List<float> passRowStarts = new(), passRowHeights = new();
    readonly List<float> passSessionRowUnits = new();
    ScrollRect passScroll;
    TMP_Text passCurrentLevel, passFreeCount, passPremiumCount;
    PassBShapeGraphic passXpFill;
    Button passPurchase;
    RectTransform passInformation;
    Vector2 passLayoutSize;
    float passRowHeight, passNextRefresh, passUnit;
    int passDisplayedLevel;
    bool passSubmitting;
    (Button page, int level, int free, int premium, bool entitled, bool writable, bool buy, string price, bool available) lastPassState;

    public void ShowPass()
    {
        bool preserve = screen == "pass" && passScroll != null && passScroll.content != null;
        float rowOffset = preserve ? PassRowOffset(passScroll.content.anchoredPosition.y) : 0;
        if (!preserve) passSessionRowUnits.Clear();
        Open("pass", T("pass.title"));
        passCells.Clear(); passLevelBadges.Clear(); passRowStarts.Clear(); passRowHeights.Clear();
        passScroll = null;
        var ledger = AccountLocalStore.Ledger;
        if (ledger == null) { Message("account.save_failed"); return; }

        Canvas.ForceUpdateCanvases();
        ConfigurePassChrome();
        Canvas.ForceUpdateCanvases();
        passLayoutSize = body.rect.size;
        float width = body.rect.width, height = body.rect.height;
        passUnit = width / (PassReferenceActive ? 941f : 872f);
        float u = passUnit;
        int count = ledger.Catalog.pass.Length;
        passDisplayedLevel = ledger.Level;
        int current = Mathf.Min(ledger.Level, count);

        // Header is clean art, width-fitted and cropped only by a native viewport.
        var headerViewport = Rect(body, "PassHeaderArtwork", 0, 1, 0, 1);
        PassPixels(headerViewport, 13 * u, 12 * u, 846 * u, 210 * u);
        headerViewport.gameObject.AddComponent<RectMask2D>();
        var header = PassImage(headerViewport, "Art", "Header", 0, 1, 0, 1);
        PassPixels(header.rectTransform, 0, 0, 846 * u, KoreanConceptStyle.Active ? 210 * u : 846 * u / 3);
        if (KoreanConceptStyle.Active)
        {
            var mascot = PassImage(headerViewport, "Concept pass mascot", "Header", .60f, .08f, .95f, .98f);
            mascot.sprite = Resources.Load<Sprite>("UI/ProfileFacesA20261027/Face-shark");
            mascot.type = Image.Type.Simple; mascot.preserveAspect = true;
        }
        var title = Label(body, "PassTitle", T("pass.title"), 100 * u, 0, 1, 0, 1, TextAlignmentOptions.MidlineLeft);
        PassPixels(title.rectTransform, 45 * u, 20 * u, 390 * u, 108 * u);
        PassBArt.Type(title, 100 * u, PassBArt.Ink, .52f);
        passCurrentLevel = Label(body, "CurrentLevel", "", 42 * u, 0, 1, 0, 1, TextAlignmentOptions.MidlineLeft);
        PassPixels(passCurrentLevel.rectTransform, 52 * u, 115.5f * u, 365 * u, 64 * u);
        PassBArt.Type(passCurrentLevel, 42 * u, PassBArt.Ink);
        var progress = Rect(body, "PassProgress", 0, 1, 0, 1);
        PassPixels(progress, 50 * u, 178 * u, 365 * u, 30 * u);
        passXpFill = progress.gameObject.AddComponent<PassBShapeGraphic>();
        passXpFill.shape = PassBShapeGraphic.Shape.Progress; passXpFill.raycastTarget = false;

        var freeTab = PassImage(body, "FreeTrackHeader", "TabFree", 0, 1, 0, 1);
        PassPixels(freeTab.rectTransform, 13 * u, 226 * u, 405 * u, 86 * u);
        passFreeCount = Label(freeTab.transform, "FreeHeader", T("pass.free"), 58 * u, .03f, .06f, .94f, .96f);
        PassBArt.Type(passFreeCount, 58 * u, KoreanConceptStyle.Active ? KoreanConceptStyle.Cream : PassBArt.Ink);
        var premiumTab = PassImage(body, "PremiumTrackHeader", "TabPremium", 0, 1, 0, 1);
        PassPixels(premiumTab.rectTransform, 455 * u, 226 * u, 404 * u, 86 * u);
        passPremiumCount = Label(premiumTab.transform, "PremiumHeader", T("pass.premium"), 58 * u, .08f, .06f, .97f, .96f);
        PassBArt.Type(passPremiumCount, 58 * u, PassBArt.Ink, .60f);

        if(KoreanConceptStyle.Active)
        {
            PassPixels(headerViewport,13*u,0,846*u,210*u);
            PassPixels(header.rectTransform,0,0,846*u,210*u);
            HarborSettingsStyle.Place(headerViewport.Find("Concept pass mascot"),.025f,.14f,.22f,.76f);
            PassPixels(title.rectTransform,215*u,72*u,450*u,95*u);title.alignment=TextAlignmentOptions.Center;
            PassBArt.Type(title,96*u,PassBArt.Ink,.70f);
            var reward=PassImage(headerViewport,"Concept pass reward","Header",.78f,.18f,.96f,.70f);
            reward.sprite=PassBArt.Reward(false);reward.type=Image.Type.Simple;reward.preserveAspect=true;
            var levelPlate=PassImage(body,"Concept level plate","Footer",0,1,0,1);
            PassPixels(levelPlate.rectTransform,145*u,162*u,580*u,100*u);levelPlate.transform.SetSiblingIndex(passCurrentLevel.transform.GetSiblingIndex());
            PassPixels(passCurrentLevel.rectTransform,205*u,174*u,460*u,45*u);passCurrentLevel.alignment=TextAlignmentOptions.Center;
            PassPixels(progress,185*u,216*u,500*u,28*u);
            PassPixels(freeTab.rectTransform,13*u,270*u,405*u,86*u);
            PassPixels(premiumTab.rectTransform,455*u,270*u,404*u,86*u);
        }
        float viewportTop = (KoreanConceptStyle.Active ? 360 : 312) * u, footerHeight = (KoreanConceptStyle.Active ? 110 : 76) * u;
        var track = Rect(body, "TrackBackground", 0, 0, 1, 1);
        track.offsetMin = new Vector2(13 * u, footerHeight);
        track.offsetMax = new Vector2(-13 * u, -viewportTop);
        track.gameObject.AddComponent<RectMask2D>();
        PassImage(track, "Free", "TrackFree", 0, 0, .474f, 1);
        PassImage(track, "Premium", "TrackPremium", .526f, 0, 1, 1);
        PassImage(track, "Rail", "Rail", .474f, 0, .526f, 1);
        Canvas.ForceUpdateCanvases();
        if (!KoreanConceptStyle.Active) { AddPassPattern(track, "TrackFreePatternEdge", false); AddPassPattern(track, "TrackPremiumPatternEdge", true); }

        float total = 0;
        while (passSessionRowUnits.Count < count) passSessionRowUnits.Add(0);
        if (passSessionRowUnits.Count > count) passSessionRowUnits.RemoveRange(count, passSessionRowUnits.Count - count);
        for (int i = 0; i < count; i++)
        {
            // Either track may still have an unclaimed ready card at any reached level.
            // Keep a per-open minimum so claiming never pulls later rows up under the pointer.
            passSessionRowUnits[i] = Mathf.Max(passSessionRowUnits[i], PassRequiredRowUnits(ledger, i));
            float rowHeight = passSessionRowUnits[i] * u;
            passRowStarts.Add(total); passRowHeights.Add(rowHeight); total += rowHeight;
        }
        passRowHeight = 200 * u;
        var content = Scroll(body, "PassList", footerHeight / height, 1 - viewportTop / height, count, passRowHeight);
        passScroll = content.GetComponentInParent<ScrollRect>();
        passScroll.GetComponent<RectTransform>().offsetMin = new Vector2(13 * u, 0);
        passScroll.GetComponent<RectTransform>().offsetMax = new Vector2(-13 * u, 0);
        content.sizeDelta = new Vector2(0, total);
        for (int index = 0; index < count; index++)
        {
            var definition = ledger.Catalog.pass[index];
            var row = Rect(content, "Level" + definition.level, 0, 1, 1, 1);
            row.pivot = new Vector2(.5f, 1);
            row.anchoredPosition = new Vector2(0, -passRowStarts[index]);
            row.sizeDelta = new Vector2(0, passRowHeights[index]);
            BuildPassCell(row, definition, false, .038f, .414f);
            BuildPassCell(row, definition, true, .59f, .966f);
            var badge = PassImage(row, "LevelBadge", definition.level < current ? "NodeClaimed" : definition.level == current ? "NodeCurrent" : "NodeLocked", .5f, .5f, .5f, .5f);
            badge.rectTransform.sizeDelta = new Vector2(105 * u, 120 * u);
            var number = Label(badge.transform, "Level", definition.level.ToString(), 64 * u, .08f, .08f, .92f, .94f);
            PassBArt.Type(number, 64 * u, definition.level == current ? PassBArt.Ink : Color.white, .78f, definition.level != current);
            passLevelBadges.Add(badge);
        }

        BuildPassFooter(width, height);
        RefreshPassPresentation();
        Canvas.ForceUpdateCanvases();
        if(KoreanConceptStyle.Active)
            foreach(var image in body.GetComponentsInChildren<Image>(true))
                if(image.sprite!=null && image.type==Image.Type.Sliced)
                    image.pixelsPerUnitMultiplier=KoreanConceptStyle.SurfaceScale(image,image.sprite);
        // At level three the first two completed rows stay visible, as in the approved B layout.
        StylePassReferenceLayout();
        RestorePassRowOffset(preserve ? rowOffset : Mathf.Max(0, current - 3));
        var frame = body.parent;
        frame.Find("PassFrameArt")?.SetAsLastSibling();
        frame.Find("Close")?.SetAsLastSibling();
        passNextRefresh = Time.unscaledTime + .25f;
    }

    void ConfigurePassChrome()
    {
        if(ConfigurePassReferenceChrome())return;
        var frame = (RectTransform)body.parent;
        if(KoreanConceptStyle.Active) HarborSettingsStyle.Place(frame,.02f,.025f,.98f,.985f);
        else HarborSettingsStyle.Place(frame, 34f / 941, 131f / 1672, 906f / 941, 1535f / 1672);
        frame.GetComponent<Image>().color = Color.clear;
        frame.Find("Header").gameObject.SetActive(false);
        if(KoreanConceptStyle.Active)HarborSettingsStyle.Place(body,.045f,.035f,.955f,.96f);
        else HarborSettingsStyle.Place(body, 0, 0, 1, 1);
        Canvas.ForceUpdateCanvases();
        float u = frame.rect.width / 872;
        var contentMask = body.gameObject.AddComponent<PassBShapeGraphic>();
        contentMask.radius = 44 * u; contentMask.color = Color.white; contentMask.raycastTarget = false;
        body.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var backing = Rect(frame, "PassBacking", 0, 0, 1, 1);
        backing.SetAsFirstSibling();
        var shape = backing.gameObject.AddComponent<PassBShapeGraphic>();
        shape.radius = 44 * u; shape.color = PassBArt.Navy; shape.raycastTarget = false;
        var frameArt = PassImage(frame, "PassFrameArt", "Frame", 0, 0, 1, 1);
        PassBArt.Apply(frameArt, "Frame", u);
        var close = frame.Find("Close").GetComponent<Button>();
        PassPixels((RectTransform)close.transform, 776 * u, 8 * u, 88 * u, 88 * u);
        var closeArt = close.GetComponent<Image>();
        closeArt.sprite = Resources.Load<Sprite>("UI/CasualOption2_20261028/button-close");
        closeArt.overrideSprite = null;
        closeArt.type = Image.Type.Simple;
        closeArt.preserveAspect = true;
        closeArt.color = Color.white;
        close.GetComponentInChildren<TMP_Text>().enabled = false;
        close.targetGraphic = closeArt;
        var colors = close.colors; colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.8f, .8f, .8f); close.colors = colors;
        KoreanConceptStyle.Close(close);
    }

    void BuildPassCell(RectTransform row, MasterCatalog.PassReward reward, bool premium, float x0, float x1)
    {
        var surface = PassImage(row, premium ? "PremiumReward" : "FreeReward", "CardLocked", x0, .5f, x1, .5f);
        surface.rectTransform.sizeDelta = new Vector2(0, row.rect.height - 10 * passUnit);
        var cell = new PassRewardCell { level = reward.level, premium = premium, surface = surface, rowHeight = row.rect.height };
        int coins = premium ? reward.premiumCoin : reward.freeCoin;
        int gems = premium ? reward.premiumGem : reward.freeGem;
        cell.coin = Icon(surface.transform, "Coin", "CoinShopIcon", 0, 0, 1, 1);
        cell.coin.sprite = PassBArt.Reward(false) ?? cell.coin.sprite;
        cell.coins = Label(surface.transform, "CoinAmount", "x" + coins.ToString("N0"), 42 * passUnit, 0, 0, 1, 1);
        PassBArt.Type(cell.coins, 42 * passUnit, Color.white, .65f, true);
        if (gems > 0)
        {
            cell.gem = Icon(surface.transform, "Gem", "GemShopIcon", 0, 0, 1, 1);
            cell.gem.sprite = PassBArt.Reward(true) ?? cell.gem.sprite;
            cell.gems = Label(surface.transform, "GemAmount", "x" + gems.ToString("N0"), 38 * passUnit, 0, 0, 1, 1);
            PassBArt.Type(cell.gems, 38 * passUnit, Color.white, .68f, true);
        }
        cell.marker = PassImage(surface.transform, "StateIcon", "Lock", .7f, .3f, .95f, .9f);
        cell.button = Button(surface.transform, "Claim", "", .02f, .03f, .98f, .35f, () => ClaimPassCell(cell));
        cell.button.GetComponent<Image>().sprite = null;
        cell.button.GetComponent<Image>().color = Color.clear;
        cell.button.targetGraphic = surface;
        cell.state = cell.button.GetComponentInChildren<TMP_Text>();
        PassBArt.Type(cell.state, 45 * passUnit, PassBArt.Ink, .62f);
        var colors = cell.button.colors;
        colors.normalColor = colors.selectedColor = colors.highlightedColor = colors.disabledColor = Color.white;
        colors.pressedColor = new Color(.84f, .92f, 1); cell.button.colors = colors;
        passCells.Add(cell);
    }

    void LayoutPassCell(PassRewardCell cell, int state)
    {
        bool ready = state == 1, claimed = state == 2, mixed = cell.gem != null;
        string key = ready ? cell.premium ? "CardReadyPremium" : "CardReadyFree" : claimed ? "CardClaimed" : "CardLocked";
        PassBArt.Apply(cell.surface, key, passUnit);
        float width = cell.surface.rectTransform.rect.width;
        float height = ready && !KoreanConceptStyle.Active ? width * 275f / (cell.premium ? 408 : 407) : cell.rowHeight - 10 * passUnit;
        cell.surface.rectTransform.sizeDelta = new Vector2(0, height);
        cell.marker.gameObject.SetActive(!ready);
        if (!ready) PassBArt.Apply(cell.marker, claimed ? "Check" : "Lock", passUnit);
        cell.coin.color = claimed ? new Color(.61f, .72f, .68f) : state == 0 ? new Color(.78f, .83f, .88f) : Color.white;
        if (cell.gem != null) cell.gem.color = cell.coin.color;
        float amountSize = (mixed ? 36 : 42) * passUnit;
        cell.coins.fontSize = cell.coins.fontSizeMax = amountSize;
        cell.coins.fontSizeMin = amountSize * .70f;
        if (ready)
        {
            HarborSettingsStyle.Place(cell.coin.transform, mixed ? .03f : .17f, .44f, mixed ? .53f : .83f, 1);
            HarborSettingsStyle.Place(cell.coins.transform, mixed ? .025f : .10f, .34f, mixed ? .54f : .90f, .56f);
            if (mixed)
            {
                HarborSettingsStyle.Place(cell.gem.transform, .51f, .45f, .96f, .98f);
                HarborSettingsStyle.Place(cell.gems.transform, .53f, .34f, .96f, .56f);
            }
            HarborSettingsStyle.Place(cell.button.transform, .02f, .03f, .98f, .35f);
        }
        else
        {
            HarborSettingsStyle.Place(cell.coin.transform, mixed ? -.01f : .02f, .22f, mixed ? .43f : .67f, .97f);
            HarborSettingsStyle.Place(cell.coins.transform, .015f, claimed ? .015f : .18f, mixed ? .45f : .67f, claimed ? .35f : .42f);
            if (mixed)
            {
                HarborSettingsStyle.Place(cell.gem.transform, .38f, .26f, .73f, .93f);
                HarborSettingsStyle.Place(cell.gems.transform, .39f, claimed ? .015f : .18f, .75f, claimed ? .35f : .42f);
            }
            HarborSettingsStyle.Place(cell.marker.transform, mixed ? .78f : .70f, claimed ? .36f : .38f, .96f, .86f);
            HarborSettingsStyle.Place(cell.button.transform, claimed ? .62f : .04f, .015f, .97f, claimed ? .30f : .20f);
            if (claimed && mixed)
            {
                // Both real rewards remain visible; the localized state gets its own line.
                HarborSettingsStyle.Place(cell.coin.transform, -.01f, .46f, .43f, .99f);
                HarborSettingsStyle.Place(cell.gem.transform, .38f, .46f, .73f, .97f);
                HarborSettingsStyle.Place(cell.coins.transform, .015f, .20f, .45f, .60f);
                HarborSettingsStyle.Place(cell.gems.transform, .39f, .20f, .75f, .60f);
                // The Japanese fallback has taller line metrics at the same readable size.
                // Keep Korean/Latin placement unchanged and reserve the required Japanese line box.
                bool tallState = MaterText.Language.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
                HarborSettingsStyle.Place(cell.button.transform, .04f, .005f, .97f, tallState ? .32f : .195f);
            }
        }
        cell.state.fontSize = cell.state.fontSizeMax = (ready ? 45 : 29) * passUnit;
        cell.state.fontSizeMin = (ready ? 28 : 20) * passUnit;
        cell.state.color = ready ? PassBArt.Ink : claimed ? new Color(.58f, 1, .10f) : new Color(.79f, .84f, .87f);
        if (KoreanConceptStyle.Active)
        {
            PassBArt.Type(cell.coins, amountSize, KoreanConceptStyle.Ink, .70f);
            if (cell.gems != null) PassBArt.Type(cell.gems, 36 * passUnit, KoreanConceptStyle.Ink, .70f);
            cell.state.color = KoreanConceptStyle.Ink;
            cell.state.fontSize = cell.state.fontSizeMax = (ready ? 34 : 26) * passUnit;
            cell.state.fontSizeMin = 20 * passUnit;
            HarborSettingsStyle.Place(cell.coin.transform, .06f, .48f, mixed ? .49f : .65f, .93f);
            HarborSettingsStyle.Place(cell.coins.transform, .06f, .29f, mixed ? .49f : .66f, .49f);
            if (mixed)
            {
                HarborSettingsStyle.Place(cell.gem.transform, .49f, .50f, .80f, .91f);
                HarborSettingsStyle.Place(cell.gems.transform, .49f, .29f, .82f, .49f);
            }
            HarborSettingsStyle.Place(cell.marker.transform, .79f, .48f, .95f, .88f);
            HarborSettingsStyle.Place(cell.button.transform, .04f, .055f, .96f, .32f);
            var buttonFace = cell.button.GetComponent<Image>();
            if (ready) { KoreanConceptStyle.Skin(buttonFace, "gold"); buttonFace.pixelsPerUnitMultiplier = KoreanConceptStyle.SurfaceScale(buttonFace,buttonFace.sprite); }
            else { buttonFace.sprite = null; buttonFace.color = Color.clear; }
            cell.surface.color = claimed ? new Color(.71f, .81f, .74f) : state == 0 ? new Color(.43f, .45f, .45f) : Color.white;
        }
        StylePassReferenceCell(cell,state);
    }

    void BuildPassFooter(float width, float height)
    {
        float u = passUnit;
        var footer = PassImage(body, "PassFooter", "Footer", 0, 0, 1, 0);
        footer.rectTransform.pivot = new Vector2(.5f, 0);
        footer.rectTransform.sizeDelta = new Vector2(-28 * u, (KoreanConceptStyle.Active ? 100 : 69) * u);
        footer.rectTransform.anchoredPosition = new Vector2(0, 7 * u);
        var information = Button(footer.transform, "PassInformation", T("account.level", "1 \u2013 " + AccountLocalStore.Ledger.Catalog.pass.Length), .03f, .36f, .49f, .97f,
            () => { if (passInformation != null) SetPassPolicyVisible(!passInformation.gameObject.activeSelf); });
        information.GetComponent<Image>().sprite = null; information.GetComponent<Image>().color = Color.clear;
        var informationLabel = information.GetComponentInChildren<TMP_Text>();
        HarborSettingsStyle.Place(informationLabel.transform, .025f, .06f, .81f, .94f);
        PassBArt.Type(informationLabel, 28 * u, KoreanConceptStyle.Active ? KoreanConceptStyle.Ink : Color.white, .68f);
        var informationArrow = Rect(information.transform, "Chevron", .83f, .22f, .94f, .78f).gameObject.AddComponent<PassBShapeGraphic>();
        informationArrow.shape = PassBShapeGraphic.Shape.Chevron;
        informationArrow.color = KoreanConceptStyle.Active ? KoreanConceptStyle.Ink : Color.white; informationArrow.raycastTarget = false;
        passPurchase = Button(footer.transform, "Premium", "", .52f, .36f, .965f, .97f, () =>
        {
            var current = AccountLocalStore.Ledger;
            if (current == null || screen != "pass") return;
            var product = current.Catalog.products.Single(p => p.id == current.Catalog.pass[0].product);
            Buy(product, RefreshPassPresentation);
        }, true);
        PassBArt.Apply(passPurchase.GetComponent<Image>(), "ClaimButton", u);
        PassBArt.Type(passPurchase.GetComponentInChildren<TMP_Text>(), 25 * u, PassBArt.Ink, .66f);
        status.transform.SetParent(footer.transform, false);
        HarborSettingsStyle.Place(status.transform, .04f, .015f, .96f, .33f);
        PassBArt.Type(status, 18 * u, new Color(.8f, .9f, 1), .75f);

        passInformation = Rect(body, "PassPolicy", .035f, 0, .965f, 0);
        passInformation.pivot = new Vector2(.5f, 0);
        passInformation.anchoredPosition = new Vector2(0, 82 * u);
        passInformation.sizeDelta = new Vector2(0, 155 * u);
        if(KoreanConceptStyle.Active)
        {
            var paper=passInformation.gameObject.AddComponent<Image>();
            KoreanConceptStyle.Skin(paper,"paper-rounded");paper.raycastTarget=true;
        }
        else
        {
            var background = passInformation.gameObject.AddComponent<PassBShapeGraphic>();
            background.radius = 20 * u; background.color = new Color(.005f, .07f, .15f, .98f); background.raycastTarget = true;
        }
        var note = Label(passInformation, "Note", T("pass.note"), 26 * u, .035f, .10f, .965f, .91f, TextAlignmentOptions.MidlineLeft);
        PassBArt.Type(note, 26 * u, Color.white, .72f);
        note.textWrappingMode = TextWrappingModes.Normal;
        if(KoreanConceptStyle.Active)
        {
            passInformation.anchoredPosition=new Vector2(0,12*u);passInformation.sizeDelta=new Vector2(0,220*u);
            PassBArt.Type(note,34*u,KoreanConceptStyle.Ink,.80f);
            note.textWrappingMode=TextWrappingModes.Normal;
            HarborSettingsStyle.Place(note.transform,.07f,.14f,.93f,.86f);
        }
        passInformation.gameObject.SetActive(false);
    }

    void SetPassPolicyVisible(bool visible)
    {
        passInformation.gameObject.SetActive(visible);
        if(StylePassReferencePolicy(visible))return;
        if(!KoreanConceptStyle.Active || passScroll==null)return;
        float extra=visible ? 240*passUnit : 0;
        var footer=body.Find("PassFooter") as RectTransform;
        footer.anchoredPosition=new Vector2(0,7*passUnit+extra);
        var viewport=passScroll.GetComponent<RectTransform>();
        var minimum=viewport.anchorMin;minimum.y=(110*passUnit+extra)/body.rect.height;viewport.anchorMin=minimum;
        var track=body.Find("TrackBackground") as RectTransform;
        var inset=track.offsetMin;inset.y=110*passUnit+extra;track.offsetMin=inset;
        var arrow=footer.Find("PassInformation/Chevron");if(arrow!=null)arrow.localRotation=Quaternion.Euler(0,0,visible?180:0);
        passScroll.StopMovement();Canvas.ForceUpdateCanvases();
        RestorePassRowOffset(PassRowOffset(passScroll.content.anchoredPosition.y));
    }

    void ClaimPassCell(PassRewardCell cell)
    {
        if (passSubmitting || screen != "pass" || !AccountLocalStore.CanWrite) return;
        passSubmitting = true;
        try
        {
            // Existing transaction handles duplicate taps, entitlement, caps, write failure and rollback.
            Change(ledger => ledger.ClaimPass(cell.level, cell.premium));
            RefreshPassPresentation();
        }
        finally { passSubmitting = false; }
    }

    void RefreshPassPresentation()
    {
        if (screen != "pass" || passScroll == null) return;
        var ledger = AccountLocalStore.Ledger;
        if (ledger == null) return;
        var progress = ledger.Current.progress;
        var product = ledger.Catalog.products.Single(p => p.id == ledger.Catalog.pass[0].product);
        var offer = StorePurchaseBridge.Offer(product);
        bool entitled = ledger.CanUsePremium;
        bool buy = !entitled && StorePurchaseBridge.CanPurchase(product);
        var snapshot = (passPurchase, ledger.Level, progress.freePassMask, progress.premiumPassMask, entitled,
            AccountLocalStore.CanWrite, buy, offer?.localizedPrice, offer != null);
        if (lastPassState == snapshot) return;
        lastPassState = snapshot;
        // Entitlement/catalog changes can reveal ready cards without a level change.
        // Grow and rebuild with the same fractional row anchor before changing cell artwork.
        if (PassRowsNeedGrowth(ledger)) { ShowPass(); return; }
        int count = ledger.Catalog.pass.Length;
        int reached = Mathf.Min(ledger.Level, count);
        User(passCurrentLevel, T("account.level", reached + " / " + count));
        passXpFill.Fraction = count > 0 ? reached / (float)count : 0;
        User(passPurchase.GetComponentInChildren<TMP_Text>(), entitled ? T("pass.active") :
            offer == null ? T("store.unavailable") : T("pass.buy") + " \u00B7 " + offer.localizedPrice);
        passPurchase.interactable = buy;
        if (KoreanConceptStyle.Active) { KoreanConceptStyle.Skin(passPurchase.GetComponent<Image>(), ledger.CanUsePremium ? "row" : passPurchase.interactable ? "gold" : "muted"); passPurchase.GetComponent<Image>().pixelsPerUnitMultiplier = KoreanConceptStyle.SurfaceScale(passPurchase.GetComponent<Image>(),passPurchase.GetComponent<Image>().sprite); }

        foreach (var cell in passCells)
        {
            int mask = cell.premium ? progress.premiumPassMask : progress.freePassMask;
            bool claimed = (mask & (1 << (cell.level - 1))) != 0;
            bool eligible = ledger.Level >= cell.level && (!cell.premium || ledger.CanUsePremium);
            int state = claimed ? 2 : eligible ? 1 : 0;
            if (state != cell.lastState)
            {
                cell.lastState = state;
                LayoutPassCell(cell, state);
                User(cell.state, T(claimed ? "common.claimed" : eligible ? "common.claim" : "common.locked"));
            }
            cell.button.interactable = !claimed && eligible && AccountLocalStore.CanWrite;
        }
        StylePassReferenceDynamic();
    }

    static int PassClaimCount(int mask, int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++) if ((mask & (1 << i)) != 0) total++;
        return total;
    }

    float PassRequiredRowUnits(AccountLedger ledger, int index)
    {
        if(PassReferenceActive)return PassReferenceRequiredRowUnits(ledger,index);
        if(KoreanConceptStyle.Active) return Mathf.Max(200f, (passLayoutSize.y / Mathf.Max(.001f, passUnit) - 360f - 110f) / 5f);
        int level = ledger.Catalog.pass[index].level;
        int bit = 1 << (level - 1);
        bool freeClaimed = (ledger.Current.progress.freePassMask & bit) != 0;
        bool premiumClaimed = (ledger.Current.progress.premiumPassMask & bit) != 0;
        bool reached = ledger.Level >= level;
        bool anyReady = reached && (!freeClaimed || !premiumClaimed && ledger.CanUsePremium);
        if (anyReady || level == Mathf.Min(ledger.Level, ledger.Catalog.pass.Length)) return 250;
        return freeClaimed && premiumClaimed ? 166 : 216;
    }

    bool PassRowsNeedGrowth(AccountLedger ledger)
    {
        if (passSessionRowUnits.Count != ledger.Catalog.pass.Length) return true;
        for (int i = 0; i < ledger.Catalog.pass.Length; i++)
            if (PassRequiredRowUnits(ledger, i) > passSessionRowUnits[i] + .01f) return true;
        return false;
    }

    float PassRowOffset(float pixels)
    {
        pixels = Mathf.Max(0, pixels);
        for (int i = 0; i < passRowStarts.Count; i++)
            if (pixels < passRowStarts[i] + passRowHeights[i]) return i + (pixels - passRowStarts[i]) / passRowHeights[i];
        return passRowStarts.Count;
    }

    void RestorePassRowOffset(float rows)
    {
        if (passScroll == null || passScroll.content == null || passScroll.viewport == null || passRowStarts.Count == 0) return;
        passScroll.StopMovement();
        int index = Mathf.Clamp(Mathf.FloorToInt(rows), 0, passRowStarts.Count - 1);
        float offset = passRowStarts[index] + Mathf.Clamp01(rows - index) * passRowHeights[index];
        float maximum = Mathf.Max(0, passScroll.content.rect.height - passScroll.viewport.rect.height);
        var position = passScroll.content.anchoredPosition;
        position.y = Mathf.Clamp(offset, 0, maximum);
        passScroll.content.anchoredPosition = position;
    }

    void TickPassPresentation()
    {
        if (screen != "pass" || body == null || passScroll == null) return;
        if ((body.rect.size - passLayoutSize).sqrMagnitude > 1 || AccountLocalStore.Ledger?.Level != passDisplayedLevel)
        {
            ShowPass(); return;
        }
        if (Time.unscaledTime < passNextRefresh) return;
        passNextRefresh = Time.unscaledTime + .25f;
        RefreshPassPresentation();
    }

    Image PassImage(Transform parent, string name, string key, float x0, float y0, float x1, float y1)
    {
        var image = Panel(parent, name, null, x0, y0, x1, y1, Color.white);
        PassBArt.Apply(image, key, Mathf.Max(.001f, passUnit));
        return image;
    }

    static void PassPixels(RectTransform target, float x, float y, float width, float height)
    {
        target.anchorMin = target.anchorMax = new Vector2(0, 1);
        target.pivot = new Vector2(0, 1);
        target.anchoredPosition = new Vector2(x, -y);
        target.sizeDelta = new Vector2(width, height);
    }

    void AddPassPattern(RectTransform track, string key, bool right)
    {
        float tileHeight = 380 * passUnit * .803f;
        float width = (right ? 31 : 35) * passUnit * .803f;
        int index = 0;
        for (float y = 0; y < track.rect.height; y += tileHeight, index++)
        {
            var tile = PassImage(track, key, key, 0, 1, 0, 1);
            PassPixels(tile.rectTransform, right ? track.rect.width - width : 0, y, width, tileHeight);
            // Mirror alternate strips: every join meets the same source edge/color, rather
            // than jumping from the bottom gradient back to the top. Dots keep their aspect.
            if ((index & 1) != 0)
            {
                tile.rectTransform.localScale = new Vector3(1, -1, 1);
                var position = tile.rectTransform.anchoredPosition;
                position.y -= tileHeight;
                tile.rectTransform.anchoredPosition = position;
            }
        }
    }
}
