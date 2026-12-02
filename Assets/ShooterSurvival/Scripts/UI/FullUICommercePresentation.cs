using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Presentation only. Inventory, wallet, purchase callbacks and preview rendering retain their owners.
public static class FullUICommercePresentation
{
    public static void Cosmetics(CosmeticShopUI shop)
    {
        if (shop == null) return;
        CosmeticsReferencePresentation.Before(shop.transform);
        Chrome(shop.transform, "HarborTitleSign", shop);
        CosmeticClose(shop.transform);
        var layout = shop.GetComponent<FullUICommerceLayout>() ?? shop.gameObject.AddComponent<FullUICommerceLayout>();
        layout.Configure(shop);
        if(KoreanConceptStyle.Active) FullUIHybridArt.BindUpgrade(shop.actionButton);
        else FullUIHybridArt.Bind(shop.actionButton, true);
        FullUIHybridArt.Bind(shop.transform.Find("ResetPreview")?.GetComponent<Button>());
    }

    public static void CosmeticSelection(CosmeticShopUI shop, CosmeticItem item, bool owned, bool wearing,
        IReadOnlyDictionary<string, GameObject> cards, string selected)
    {
        Cosmetics(shop);
        float scale = Scale(shop.transform);
        foreach (var pair in cards)
        {
            var card = pair.Value.transform;
            bool chosen = pair.Key == selected;
            bool applied = FullUIHybridArt.Apply(card.GetComponent<Image>(), chosen ? "item-selected" : "item-card");
            var selectionRim=card.Find("Concept selection rim")?.GetComponent<Image>();
            if(KoreanConceptStyle.Active)
            {
                var paper=card.GetComponent<Image>();KoreanConceptStyle.Skin(paper,"row");paper.pixelsPerUnitMultiplier*=1.8f;
                selectionRim=SportsDashboardStyle.Part(card,"Concept selection rim");KoreanConceptStyle.Skin(selectionRim,"gold");selectionRim.fillCenter=false;selectionRim.pixelsPerUnitMultiplier=3;selectionRim.raycastTarget=false;
                Place(selectionRim.transform,.015f,.015f,.985f,.97f);selectionRim.gameObject.SetActive(chosen);selectionRim.transform.SetAsFirstSibling();
            }
            else if(selectionRim!=null)selectionRim.gameObject.SetActive(false);
            var marker = card.Find("Selected");
            if (marker != null) marker.gameObject.SetActive(chosen && !applied);
            Place(card.Find("Icon"), .045f, .45f, .955f, .97f);
            Place(card.Find("Name"), .07f, .30f, .93f, .46f);
            Place(card.Find("Effect"), .07f, .195f, .93f, .305f);
            Place(card.Find("State"), .07f, .025f, .93f, .195f);
            var currency = card.Find("CurrencyIcon");
            if (currency != null && currency.gameObject.activeSelf)
            {
                Place(currency, .18f, .05f, .36f, .17f);
                Place(card.Find("State"), .37f, .025f, .88f, .195f);
            }
            Place(card.Find("PriceBand"), .055f, .02f, .945f, .195f);
            Place(card.Find("EquippedCheck"), .76f, .78f, .96f, .98f);
            Type(card.Find("Name")?.GetComponent<TMP_Text>(), 35 * scale, 22 * scale);
            Type(card.Find("Effect")?.GetComponent<TMP_Text>(), 25 * scale, 19 * scale);
            Type(card.Find("State")?.GetComponent<TMP_Text>(), 33 * scale, 24 * scale);
            Active(card.Find("Effect"),!KoreanConceptStyle.Active);
            if(KoreanConceptStyle.Active)
            {
                Place(card.Find("Icon"),.055f,.36f,.945f,.97f);
                Place(card.Find("Name"),.055f,.205f,.945f,.375f);
                Type(card.Find("Name")?.GetComponent<TMP_Text>(),42*scale,25*scale);
                Type(card.Find("State")?.GetComponent<TMP_Text>(),38*scale,27*scale);
            }
        }
        if (item == null) return;
        var heading = Label(shop.transform, "HybridSelectedItem", shop.detailText);
        string state = MaterText.Localize(wearing ? "장착 중" : owned ? "보유 중" :
            MaterText.Get("ui.hybrid.cosmetic.unowned", "미보유"));
        MaterText.SetUserText(heading, MaterText.Localize(CosmeticShopUI.DisplayName(item)) + " · " + state);
        if (shop.detailText != null) shop.detailText.gameObject.SetActive(true);
        MaterText.SetUserText(shop.detailText, (KoreanConceptStyle.Active ? "장착 시) " : "") + EquipmentRunEffects.Describe(item));
        // The exact item description remains available beneath the effect without replacing its content.
        var description = Label(shop.transform, "HybridItemDescription", shop.detailText);
        MaterText.SetUserText(description, MaterText.Localize(CosmeticShopUI.DisplayDescription(item)));
        MaterText.SetUserText(shop.selectionName, MaterText.Localize(wearing ? "현재 착용 중" : KoreanConceptStyle.Active ? "미리보기 · 미적용" : "미리보기"));
        shop.GetComponent<FullUICommerceLayout>().Fit(true);
    }

    public static void Upgrade(Transform root)
    {
        if (root == null) return;
        UpgradeReferencePresentation.Before(root);
        Chrome(root, "TitleSign");
        if(KoreanConceptStyle.Active)
        {
            var shell=root.Find("FullUICommerceShell"); KoreanConceptStyle.Workshop(shell?.GetComponent<Image>());
            Place(shell,0,0,1,1);
        }
        FullUIOriginalClose.Apply(root.Find("Back")?.GetComponent<Button>()); KoreanConceptStyle.Close(root.Find("Back")?.GetComponent<Button>());
        var layout = root.GetComponent<FullUICommerceLayout>() ?? root.gameObject.AddComponent<FullUICommerceLayout>();
        layout.ConfigureUpgrade();
        foreach (var card in root.GetComponentsInChildren<UpgradeUI>(true)) PermanentCard(card);
        foreach (var card in root.GetComponentsInChildren<ChapterUpgradeCardUI>(true))
            ChapterCard(card, card.priceLabel != null && card.priceLabel.text == "MAX");
    }

    static void Chrome(Transform root, string headerPath, CosmeticShopUI cosmetics = null)
    {
        var shade = root.GetComponent<Image>();
        if (shade != null) { shade.sprite = null; shade.type = Image.Type.Simple; shade.color = new Color(0, 0, 0, .88f); }
        if (FullUIHybridArt.Get("modal-body") != null)
        {
            var shell = root.Find("FullUICommerceShell")?.GetComponent<Image>();
            if (shell == null)
            {
                shell = new GameObject("FullUICommerceShell", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                shell.transform.SetParent(root, false); shell.gameObject.layer = root.gameObject.layer;
                shell.transform.SetAsFirstSibling(); shell.raycastTarget = false;
            }
            if (FullUIHybridArt.Apply(shell, "modal-body"))
            {
                Place(shell.transform, .02f, .02f, .98f, .98f);
                Active(root.Find("CoastalFrame"), false);
                Active(root.Find("Option2Shell"), false);
                if (cosmetics != null)
                {
                    var backdrop = root.GetComponent<FullUICosmeticSceneBackdrop>() ??
                        root.gameObject.AddComponent<FullUICosmeticSceneBackdrop>();
                    backdrop.Configure(cosmetics, shade, shell);
                }
            }
        }
        var title = root.Find("Title")?.GetComponent<TMP_Text>();
        var header = root.Find(headerPath);
        Type(title, (cosmetics == null && !KoreanConceptStyle.Active ? 100 : 72) * Scale(root), (cosmetics == null && !KoreanConceptStyle.Active ? 64 : 48) * Scale(root));
        if (header != null && FullUIHybridArt.Header(header, title)) header.gameObject.SetActive(true);
        Active(root.Find("CoastalAnchor"), false);
        // Keep the original close illustration and existing close callback.
    }

    static void CosmeticClose(Transform root)
    {
        var button = root.Find("Back")?.GetComponent<Button>();
        var image = button != null ? button.GetComponent<Image>() : null;
        if (button == null || image == null) return;
        if (CasualPopupArt.Get("button-close") == null)
        {
            FullUIHybridArt.Report("cosmetic-close-art", "Missing existing circular close art; retain the current close presentation.", button);
            return;
        }
        if (button.targetGraphic != image || button.transition == Selectable.Transition.SpriteSwap ||
            button.transition == Selectable.Transition.Animation)
        {
            FullUIHybridArt.Report("cosmetic-close-owner", "Cosmetic close needs its existing Image target and non-sprite transition before art handoff.", button);
            return;
        }
        // This exact existing artwork owns Back. Keep its Button and listener untouched.
        var shared = image.GetComponent<FullUIHybridSurface>(); if (shared != null) shared.enabled = false;
        var legacy = image.GetComponent<CasualPopupSurface>(); if (legacy != null) legacy.enabled = true;
        CasualPopupArt.Close(button);
        var colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = colors.disabledColor = Color.white;
        colors.pressedColor = new Color(.86f, .94f, 1f); button.colors = colors;
    }

    static void PermanentCard(UpgradeUI card)
    {
        var root = card.transform;
        FullUIHybridArt.Apply(card.GetComponent<Image>(), "mission-row");
        Place(root.Find("Up"), 0, 0, 1, 1);
        var up = root.Find("Up");
        if (up == null) return;
        Place(up.Find("Icon"), .025f, .14f, .225f, .90f);
        var medallion=up.Find("Concept icon medallion");
        if(KoreanConceptStyle.Active)
        {
            var disk=SportsDashboardStyle.Part(up,"Concept icon medallion");
            disk.sprite=Resources.Load<Sprite>("UI/ArtCraft20261015/Disc");disk.type=Image.Type.Simple;disk.preserveAspect=true;disk.color=new Color(1,.88f,.65f);disk.raycastTarget=false;
            Place(disk.transform,.025f,.10f,.23f,.84f);disk.transform.SetAsFirstSibling();
            Place(up.Find("Icon"),.047f,.20f,.207f,.77f);
        }
        else if(medallion!=null)medallion.gameObject.SetActive(false);
        Place(up.Find("Name"), .265f, KoreanConceptStyle.Active ? .66f : .72f, .705f, KoreanConceptStyle.Active ? .92f : .96f);
        Place(up.Find("Level"), .25f, KoreanConceptStyle.Active ? .49f : .55f, .71f, KoreanConceptStyle.Active ? .68f : .72f);
        Place(up.Find("EffectLine"), .25f, KoreanConceptStyle.Active ? .10f : .055f, .71f, KoreanConceptStyle.Active ? .28f : .25f);
        if(KoreanConceptStyle.Active) KoreanConceptStyle.TicketDivider(up,"Concept icon separator",.235f,.16f,.73f);
        var effect = up.Find("EffectLine/Effect") ?? up.Find("Effect");
        if (effect != null)
        {
            // The authored effect caption is a separate row; current/arrow/next retain their layout group.
            if (effect.parent != up) effect.SetParent(up, false);
            Place(effect, .25f, KoreanConceptStyle.Active ? .29f : .26f, .71f, KoreanConceptStyle.Active ? .49f : .55f);
            // U01 keeps an explanation beneath the item name. Use the existing
            // catalog note, not a second copy of the item's short stat caption.
            // Mode cards have their own authored mode caption and keep it.
            if (!ModeUpgradeCards.IsModeUpgrade(card.UpgradeId) &&
                UpgradeTables.TryGet(card.UpgradeId, 1, out var authored) &&
                !string.IsNullOrWhiteSpace(authored.note))
                UpgradeUI.SetDescription(effect.GetComponent<TMP_Text>(), authored);
        }
        var owner = root.GetComponentInParent<HarborUpgradeTabs>();
        float scale = owner != null ? Scale(owner.transform) : 1;
        Type(up.Find("Name")?.GetComponent<TMP_Text>(), 44 * scale, 28 * scale, TextAlignmentOptions.MidlineLeft);
        Type(up.Find("Level")?.GetComponent<TMP_Text>(), 30 * scale, 24 * scale, TextAlignmentOptions.MidlineLeft);
        Type(effect?.GetComponent<TMP_Text>(), 28 * scale, 18 * scale, TextAlignmentOptions.MidlineLeft, true);
        var line = up.Find("EffectLine");
        if (line != null) foreach (var text in line.GetComponentsInChildren<TMP_Text>(true)) Type(text, 37 * scale, 25 * scale);
        var buy = root.Find("Down")?.GetComponent<Button>();
        if (buy != null)
        {
            Place(buy.transform, .735f, .12f, .975f, .88f);
            FullUIHybridArt.BindUpgrade(buy);
            KoreanConceptStyle.PricePlate(buy, true);
            var price = buy.transform.Find("Price");
            Place(price, .29f, .07f, .95f, .43f);
            Place(buy.transform.Find("Currency"), .07f, .10f, .28f, .40f);
            foreach (var text in buy.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.transform != price)
                {
                    Place(text.transform, .07f, .46f, .93f, .94f);
                    Type(text, 36 * scale, 21 * scale, TextAlignmentOptions.Center, true);
                    text.margin = new Vector4(4, 3, 4, 3) * scale;
                }
                else Type(text, 39 * scale, 25 * scale);
            }
            var state = card.GetComponent<FullUIPermanentUpgradeState>() ?? card.gameObject.AddComponent<FullUIPermanentUpgradeState>();
            state.Configure(buy, line != null ? line.Find("NextValue")?.GetComponent<TMP_Text>() : up.Find("NextValue")?.GetComponent<TMP_Text>());
        }
        UpgradeReferencePresentation.Permanent(card);
    }

    public static void ChapterCard(ChapterUpgradeCardUI card, bool complete)
    {
        if (card == null) return;
        FullUIHybridArt.Apply(card.GetComponent<Image>(), "mission-row");
        if (complete) FullUIHybridArt.BindState(card.buyButton, "button-max");
        else FullUIHybridArt.BindUpgrade(card.buyButton);
        KoreanConceptStyle.PricePlate(card.buyButton, !complete);
        var root = card.transform;
        Place(card.chapterArtwork != null ? card.chapterArtwork.transform : root.Find("ChapterArt"), .025f, .09f, .28f, .91f);
        Place(card.chapterLabel != null ? card.chapterLabel.transform : null, .305f, .80f, .72f, .96f);
        Place(card.title != null ? card.title.transform : null, .305f, .59f, .72f, .81f);
        Place(card.rankLabel != null ? card.rankLabel.transform : null, .305f, .43f, .48f, .60f);
        for (int i = 0; card.rankPips != null && i < card.rankPips.Length; i++)
            Place(card.rankPips[i].transform, .50f + i * .042f, .46f, .534f + i * .042f, .59f);
        Place(card.effects != null ? card.effects.transform : null, .305f, .06f, .72f, .43f);
        Place(card.lockedText != null ? card.lockedText.transform : null, .305f, .05f, .96f, .43f);
        Place(card.lockMarker != null ? card.lockMarker.transform : null, .10f, .31f, .215f, .68f);
        Place(card.buyButton != null ? card.buyButton.transform : null, .75f, .19f, .975f, .81f);
        Place(card.actionLabel != null ? card.actionLabel.transform : null, .055f, .52f, .945f, .93f);
        Place(card.priceLabel != null ? card.priceLabel.transform : null, .27f, .08f, .96f, .48f);
        Place(card.coinIcon != null ? card.coinIcon.transform : null, .07f, .12f, .29f, .44f);
        var owner = root.GetComponentInParent<HarborUpgradeTabs>();
        float scale = owner != null ? Scale(owner.transform) : 1;
        Type(card.title, 42 * scale, 27 * scale, TextAlignmentOptions.MidlineLeft);
        Type(card.chapterLabel, 25 * scale, 20 * scale, TextAlignmentOptions.MidlineLeft);
        Type(card.rankLabel, 29 * scale, 21 * scale, TextAlignmentOptions.MidlineLeft);
        Type(card.effects, 29 * scale, 21 * scale, TextAlignmentOptions.MidlineLeft, true);
        Type(card.lockedText, 30 * scale, 22 * scale, TextAlignmentOptions.MidlineLeft, true);
        Type(card.actionLabel, 35 * scale, 24 * scale);
        Type(card.priceLabel, 36 * scale, 23 * scale);
        if (card.priceLabel != null) card.priceLabel.gameObject.SetActive(!complete);
        if (complete && card.actionLabel != null)
        {
            MaterText.SetUserText(card.actionLabel, "MAX");
            Place(card.actionLabel.transform, .055f, .15f, .945f, .85f);
            Type(card.actionLabel, 53 * scale, 33 * scale);
        }
        else if (card.priceLabel != null && card.buyButton != null && card.buyButton.gameObject.activeSelf && !card.buyButton.interactable)
            MaterText.SetUserText(card.actionLabel, KoreanConceptStyle.Active ? "재화 부족" : MaterText.Get("ui.hybrid.upgrade.coins_insufficient", "코인 부족"));
        UpgradeReferencePresentation.Chapter(card,complete);
        card.ApplyPriceAffordability(!complete && card.InsufficientFunds);
        InsufficientCurrencyFeedback.Attach(card.buyButton,card.actionLabel,null,card);
    }

    internal static float Scale(Transform root) => root is RectTransform r ? Mathf.Max(.25f, r.rect.width / 1080f) : 1;
    internal static void Active(Transform target, bool active) { if (target != null) target.gameObject.SetActive(active); }
    internal static void Place(Transform target, float x0, float y0, float x1, float y1)
    {
        if (target is not RectTransform rect) return;
        rect.anchorMin = new Vector2(x0, y0); rect.anchorMax = new Vector2(x1, y1);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    internal static TMP_Text Label(Transform parent, string name, TMP_Text source)
    {
        var existing = parent.Find(name)?.GetComponent<TMP_Text>();
        if (existing != null) return existing;
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        label.transform.SetParent(parent, false);
        label.gameObject.layer = parent.gameObject.layer;
        if (source != null) { label.font = source.font; label.fontSharedMaterial = source.fontSharedMaterial; }
        label.raycastTarget = false;
        return label;
    }
    internal static void Type(TMP_Text text, float maximum, float minimum,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool wrap = false)
    {
        if (text == null) return;
        var button = text.GetComponentInParent<Button>();
        if (button == null || button.GetComponent<FullUIHybridSurface>() == null) FullUIHybridArt.Ink(text);
        text.fontSize = text.fontSizeMax = maximum; text.fontSizeMin = minimum; text.enableAutoSizing = true;
        text.alignment = alignment; text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis; text.raycastTarget = false;
    }
}
