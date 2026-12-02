using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Presentation only. No mailbox, settlement, reward or save authority is implied.
public sealed partial class AccountLobbyUI
{
    bool weeklyInformationOpen;
    static Sprite ServiceInfoArt(string key) => Resources.Load<Sprite>("UI/ServiceInfoReferenceV7/" + key);

    RectTransform ServiceInfoPage(Transform parent, string name, float width, float height)
    {
        var page = Rect(parent, name, 0, 0, 1, 1);
        page.anchorMin = page.anchorMax = page.pivot = new Vector2(.5f, .5f);
        page.sizeDelta = new Vector2(width, height);
        page.anchoredPosition = Vector2.zero;
        FitServiceInfoPage(page);
        return page;
    }

    static void FitServiceInfoPage(RectTransform page)
    {
        if (page == null || page.parent is not RectTransform parent) return;
        float scale = Mathf.Min(parent.rect.width / page.rect.width, parent.rect.height / page.rect.height);
        var size = new Vector3(scale, scale, 1);
        if (page.localScale != size) page.localScale = size;
    }

    void ResizeServiceInformation()
    {
        if (modal == null) return;
        if (screen == "mail_info") FitServiceInfoPage(modal.Find("Service info page") as RectTransform);
        if (weeklyInformationOpen) FitServiceInfoPage(modal.Find("Weekly information/Page") as RectTransform);
    }

    Image ServiceInfoPart(Transform parent, string name, string key, float x, float y, float w, float h)
    {
        var image = PRPart(parent, name, null, x, y, w, h, 1);
        image.sprite = ServiceInfoArt(key); image.color = Color.white;
        image.type = Image.Type.Simple; image.raycastTarget = false;
        return image;
    }

    void ServiceInfoCard(Transform parent, string name, float y, float height)
    {
        var card = KRPart(parent, name, "k-row", 41, y, 866, height, 1);
        card.type = Image.Type.Sliced; card.pixelsPerUnitMultiplier = 1;
    }

    void ShowMailboxInformation()
    {
        if (!KoreanConceptStyle.Active || ServiceInfoArt("mail-frame") == null) return;
        Open("mail_info", "메일함");
        modal.Find("Frame").gameObject.SetActive(false);
        var page = ServiceInfoPage(modal, "Service info page", 1026, 1532);
        ServiceInfoPart(page, "Mailbox frame", "mail-frame", 15, 228, 995, 1174);
        KRText(page, "Title", "메일함", 490, 328, 255, 103, 88, 1);
        var card = KRPart(page, "Unavailable paper", "k-row", 57, 510, 913, 650, 1);
        card.type = Image.Type.Sliced; card.pixelsPerUnitMultiplier = 1;
        KRPart(page, "Service badge", "k-note", 350, 576, 326, 64, 1);
        KRText(page, "Service state", "연결 대기", 380, 580, 266, 52, 35, 1);
        KRText(page, "Empty heading", "메일 서비스\n준비 중", 135, 694, 756, 178, 74, 1);
        KRText(page, "Empty explanation", "아직 메일을 불러올 수 없습니다.", 135, 932, 756, 70, 40, 1);
        KRText(page, "Empty detail", "서비스 연결 전에는 우편을 확인할 수 없습니다.", 120, 1040, 786, 58, 29, 1);
        var pending = Button(page, "Unavailable action", "준비 중", 0, 0, 1, 1, () => { });
        PRButton(pending, null); pending.GetComponent<Image>().sprite = ServiceInfoArt("mail-button");
        pending.GetComponent<Image>().color = new Color(.65f, .65f, .65f, 1);
        DailyPixels(pending.transform, 276, 1205, 477, 139, 1);
        pending.interactable = false; KRLabel(pending.transform, "Label", 55, 25, 367, 88, 68, 1);
        // The X illustration is already in the separated frame; the hit target is native.
        var close = Button(page, "Close mail", "", 0, 0, 1, 1, Close);
        PRButton(close, null); close.GetComponent<Image>().color = Color.clear;
        DailyPixels(close.transform, 872, 313, 96, 95, 1);
        page.Find("Profile reference Mailbox frame").SetAsFirstSibling();
        card.transform.SetSiblingIndex(1);
        page.Find("Profile reference Ranking Service badge").SetSiblingIndex(2);
    }

    void ShowWeeklyRewardInformation()
    {
        if (!KoreanConceptStyle.Active || screen != "event" || modal == null || ServiceInfoArt("weekly-header") == null) return;
        weeklyInformationOpen = true;
        var existing = modal.Find("Weekly information");
        if (existing != null && existing.gameObject.activeSelf) { existing.SetAsLastSibling(); return; }
        var overlay = Rect(modal, "Weekly information", 0, 0, 1, 1);
        var blocker = overlay.gameObject.AddComponent<Image>(); blocker.color = new Color(0, 0, 0, .88f); blocker.raycastTarget = true;
        var page = ServiceInfoPage(overlay, "Page", 948, 1659);
        KRPart(page, "Background", "k-background", 0, 0, 948, 1659, 1);
        ServiceInfoPart(page, "Weekly header", "weekly-header", 128, 0, 692, 202);
        KRText(page, "Title", "주간 랭킹 보상", 294, 68, 482, 105, 76, 1);
        KRPart(page, "Status paper", "k-note", 201, 216, 546, 77, 1);
        KRText(page, "Status", "주간 정산 안내", 225, 227, 498, 55, 43, 1);
        KRText(page, "Service heading", "월요일 02:00–03:00 (KST) · 정산 중 점수 무효", 70, 322, 808, 58, 34, 1, true);
        KRText(page, "Service schedule", "03:00 이후 참여자 로비 접속 시 결과 · 보상", 70, 382, 808, 52, 32, 1, true);
        // One sufficiently tall paper preserves the art borders and clip ornaments.
        ServiceInfoCard(page, "Rewards paper", 435, 810);
        for (int i = 0; i < WeeklyRankingRewardPolicy.TierCount; i++)
        {
            float y = 505 + i * 61;
            string label = i < 3 ? $"{i + 1}위" : i == 3 ? "4위부터 상위 20%" :
                $"상위 {WeeklyRankingRewardPolicy.TierUpperPercent(i - 1)}% 초과 ~ {WeeklyRankingRewardPolicy.TierUpperPercent(i)}%";
            KRText(page, "Reward band " + i, label, 81, y + 7, 570, 48, 34, 1);
            var gem = PRPart(page, "Reward gem " + i, null, 681, y + 10, 44, 42, 1);
            gem.sprite = Resources.Load<Sprite>("UI/PassReferenceV7/v-gem");
            gem.color = Color.white; gem.preserveAspect = true;
            // PRPart defaults to a background layer; reward icons belong above the paper.
            gem.transform.SetAsLastSibling();
            KRText(page, "Reward gems " + i, $"{WeeklyRankingRewardPolicy.TierGems(i):N0}", 739, y + 5, 129, 51, 42, 1);
        }
        KRText(page, "Disclosure", "참여자 대상 · 1~3위 보상 우선 적용\n주간 정산 서비스 연결 대기\n현재 랭킹은 전체 기간 기록입니다.", 80, 1265, 788, 144, 36, 1, true);
        var close = Button(page, "Close weekly", "", 0, 0, 1, 1, HideWeeklyRewardInformation);
        KRButton(close, "k-close"); DailyPixels(close.transform, 831, 40, 103, 99, 1);
        var confirm = Button(page, "Confirm information", "확인", 0, 0, 1, 1, HideWeeklyRewardInformation);
        KRButton(confirm, "k-start"); DailyPixels(confirm.transform, 63, 1481, 821, 108, 1);
        KRLabel(confirm.transform, "Label", 80, 4, 661, 96, 83, 1);
        page.Find("Profile reference Ranking Background").SetAsFirstSibling();
    }

    void HideWeeklyRewardInformation()
    {
        weeklyInformationOpen = false;
        var overlay = modal != null ? modal.Find("Weekly information") : null;
        if (overlay == null) return;
        overlay.gameObject.SetActive(false); Destroy(overlay.gameObject);
    }
}
