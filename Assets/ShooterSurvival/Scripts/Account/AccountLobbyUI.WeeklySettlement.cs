using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class AccountLobbyUI
{
    readonly WeeklySettlementSession weeklySettlement = new(() => Time.realtimeSinceStartupAsDouble);
    RectTransform weeklySettlementStrip;
    TMP_Text weeklyCoveredRules;
    bool weeklyCoveredRulesWasEnabled;
    bool weeklyWasLobby;
    (Rect safe, Vector2 size, float scale, int height, RectTransform body, bool ranking, int generation) weeklyStripLayout;
    string weeklyVisiblePeriod, weeklyVisibleReceipt;

    void TickWeeklySettlement(bool lobby)
    {
        var security = GameSecurityAuthority.Service;
        var authority = GameSecurityAuthority.CanUse(security) ? security as IWeeklySettlementAuthority : null;
        weeklySettlement.Reset(EndlessLeaderboard.Owner, authority);
        if (lobby && !weeklyWasLobby) weeklySettlement.BeginLobbyVisit();
        if (lobby || EndlessRun.Active || screen == "event")
            weeklySettlement.Refresh(Time.realtimeSinceStartupAsDouble, lobby, lobby && !weeklyWasLobby);
        weeklyWasLobby = lobby;
        var snapshot = weeklySettlement.Current;
        UpdateWeeklySettlementStrip(snapshot, EndlessRun.Active || screen == "event");
        if (screen == "weekly_settlement")
        {
            if (!KoreanConceptStyle.Active || snapshot == null || !snapshot.ResultReady ||
                snapshot.period != weeklyVisiblePeriod) { Close(); return; }
            FitServiceInfoPage(modal.Find("Weekly settlement page") as RectTransform);
            if (snapshot.receipt != weeklyVisibleReceipt && snapshot.grantConfirmed) ShowWeeklySettlement(snapshot);
        }
        else if (KoreanConceptStyle.Active && lobby && modal == null && !requiredName && weeklySettlement.CanPresent)
            ShowWeeklySettlement(snapshot);
    }

    void UpdateWeeklySettlementStrip(WeeklySettlementSnapshot state, bool infiniteMode)
    {
        bool visible = KoreanConceptStyle.Active && infiniteMode && state != null && state.Settling &&
            !LoadingOverlay.IsLoading && !OpeningStoryUI.IsBlockingGameplay &&
            !(canvas.settingsMenuUI != null && canvas.settingsMenuUI.activeInHierarchy) &&
            !(canvas.pauseMenuUI != null && canvas.pauseMenuUI.activeInHierarchy) &&
            (modal == null || screen == "event" && !weeklyInformationOpen);
        if (!visible)
        {
            if (weeklyCoveredRules) weeklyCoveredRules.enabled = weeklyCoveredRulesWasEnabled;
            weeklyCoveredRules = null;
            if (weeklySettlementStrip && weeklySettlementStrip.gameObject.activeSelf) weeklySettlementStrip.gameObject.SetActive(false);
            return;
        }
        var layout = (Screen.safeArea, chrome.rect.size, presentationCanvas.scaleFactor, Screen.height, body, screen=="event", viewGeneration);
        if (weeklySettlementStrip && weeklySettlementStrip.gameObject.activeSelf && weeklyStripLayout == layout) return;
        weeklyStripLayout = layout;
        if (weeklyCoveredRules) weeklyCoveredRules.enabled = weeklyCoveredRulesWasEnabled;
        weeklyCoveredRules = null;
        if (weeklySettlementStrip == null)
        {
            weeklySettlementStrip = Rect(transform, "Weekly settlement strip", 0, 0, 1, 1);
            var surface = weeklySettlementStrip.gameObject.AddComponent<Image>();
            surface.sprite = Resources.Load<Sprite>("UI/RankingReferenceV7/k-note");
            surface.type = Image.Type.Sliced; surface.color = new Color(.008f, .07f, .07f, .98f); surface.raycastTarget = false;
            var outline = weeklySettlementStrip.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(.9f, .66f, .12f, 1); outline.effectDistance = new Vector2(1.3f, -1.3f);
            var text = Label(weeklySettlementStrip, "Settlement notice", "월요일 정산 02:00–03:00 (KST)\n이 시간의 무한 모드 점수는 반영되지 않습니다", 27, .025f, .12f, .975f, .88f);
            text.color = HarborSettingsStyle.Cream; text.raycastTarget = false;
        }
        weeklySettlementStrip.gameObject.SetActive(true);
        // In the existing ranking entry view the banner occupies the rules row.
        // Temporarily replace those labels, restoring them when the banner hides.
        if (screen == "event")
        {
            weeklyCoveredRules = body?.Find("ChallengeHeader/Rules")?.GetComponent<TMP_Text>();
            if (weeklyCoveredRules != null) { weeklyCoveredRulesWasEnabled = weeklyCoveredRules.enabled; weeklyCoveredRules.enabled = false; }
        }
        float s = Mathf.Min(chrome.rect.width / 941f, chrome.rect.height / 1100f);
        var rect = weeklySettlementStrip; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
        rect.sizeDelta = new Vector2(828, 110) * s;
        // Safe-area basis, below upper mode controls. No fullscreen blocker or dim.
        var safe = Screen.safeArea;
        float canvasScale = GetComponent<Canvas>().scaleFactor;
        rect.anchoredPosition = new Vector2(0, -(Screen.height-safe.yMax)/canvasScale - 470*s);
        var caption = rect.GetComponentInChildren<TMP_Text>(); caption.fontSize = 27*s;
        caption.enableAutoSizing = false; caption.textWrappingMode = TextWrappingModes.Normal;
        rect.SetAsLastSibling();
    }

    void ShowWeeklySettlement(WeeklySettlementSnapshot state)
    {
        if (!KoreanConceptStyle.Active || state == null || !state.ResultReady || !state.Valid(state.owner)) return;
        Open("weekly_settlement", "주간 랭킹 보상");
        weeklyVisiblePeriod = state.period; weeklyVisibleReceipt = state.receipt;
        modal.Find("Frame").gameObject.SetActive(false);
        modal.Find("Shade").GetComponent<Image>().color = new Color(0, 0, 0, .82f);
        var page = ServiceInfoPage(modal, "Weekly settlement page", 941, 1672);
        var art = PRPart(page, "Settlement art", null, 70, 296, 802, 1259, 1);
        art.sprite = Resources.Load<Sprite>("UI/WeeklySettlementReference/settlement-frame"); art.color = Color.white;
        KRText(page, "Settlement title", "주간 랭킹 보상", 268, 370, 408, 77, 60, 1);
        KRText(page, "Settlement headline", "지난주 도전이 마무리됐어요!", 155, 680, 638, 59, 43, 1);
        var rankTitle = KRText(page, "Final rank label", "최종 순위", 345, 805, 250, 69, 57, 1);
        rankTitle.color = HarborSettingsStyle.Cream;
        KRText(page, "Final rank", state.rank > 0 ? $"{state.rank:N0}위" : "확인 중", 221, 895, 510, 110, 95, 1);
        KRText(page, "Rank detail", "주간 최종 기록", 363, 1011, 240, 42, 28, 1);
        KRText(page, "Granted gems", state.grantConfirmed ? $"보석 {state.gems:N0}개" : "지급 확인 중", 431, 1145, 356, 55, 43, 1);
        var grant = KRText(page, "Grant status", state.grantConfirmed ? "보상 지급 완료" : "연결 후 다시 확인합니다", 431, 1200, 356, 35, 27, 1);
        grant.color = new Color(.03f, .42f, .34f);
        var note = KRText(page, "Settlement notice", state.grantConfirmed ? "월요일 03:00 이후 로비에서 결과 알림\n보상은 자동 지급됩니다" : "보상 지급을 아직 확인하지 못했습니다.\n지급 완료 전에는 확인을 반복할 수 있습니다.", 230, 1290, 480, 76, 28, 1, true);
        note.color = HarborSettingsStyle.Cream;
        var confirm = Button(page, "Confirm settlement", state.grantConfirmed ? "확인" : "다시 확인", 0, 0, 1, 1,
            () => { if (state.grantConfirmed) DismissWeeklySettlement(); else weeklySettlement.Refresh(Time.realtimeSinceStartupAsDouble, true, true); });
        PRButton(confirm, null); confirm.GetComponent<Image>().color = Color.clear;
        DailyPixels(confirm.transform, 167, 1379, 611, 123, 1); KRLabel(confirm.transform, "Label", 55, 9, 501, 101, 72, 1);
        var close = Button(page, "Close settlement", "", 0, 0, 1, 1, DismissWeeklySettlement);
        PRButton(close, null); close.GetComponent<Image>().color = Color.clear;
        DailyPixels(close.transform, 732, 367, 92, 91, 1);
    }
    void DismissWeeklySettlement() { weeklySettlement.Dismiss(); Close(); }
}
