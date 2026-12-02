using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CosmeticShopUI : MonoBehaviour
{
    static readonly HashSet<CosmeticShopUI> openShops = new();
    internal static bool IsOpen => openShops.Count != 0;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOpenShops() => openShops.Clear();

    public CosmeticVisualCatalog visuals;
    public CosmeticPreview preview;
    public Transform itemsRoot;
    public GameObject itemTemplate;
    public Button skinTab, shoesTab, hatTab, actionButton;
    public TMP_Text detailText, statusText, actionText;
    public TMP_Text selectionName, coinBalance, jewelBalance;
    public Image actionCurrencyIcon;
    public Sprite jewelIcon;
    public bool lightCards;
    public bool referencePresentation;
    public Sprite[] fittedCardIcons = System.Array.Empty<Sprite>();
    public Sprite activeTabSprite, inactiveTabSprite;
    public CoastalMessagePanel messagePanel;
    private readonly Dictionary<string, GameObject> cards = new();
    private CosmeticSlot? builtSlot;
    private CosmeticInventory builtInventory;
    private CosmeticSlot slot;
    private string selected;
    private bool dirty;
    private MoneyScript wallet;
    private float entrance;
    private CanvasGroup fade;
    private TMP_Text fittedSelectionName;

    internal IReadOnlyDictionary<string,GameObject> DisplayCards => cards;
    internal string DisplaySelectedId => selected;
    internal CosmeticSlot DisplaySlot => slot;

    private void Awake()
    {
        skinTab.onClick.AddListener(() => SelectSlot(CosmeticSlot.Skin));
        shoesTab.onClick.AddListener(() => SelectSlot(CosmeticSlot.Shoes));
        hatTab.onClick.AddListener(() => SelectSlot(CosmeticSlot.Hat));
        actionButton.onClick.AddListener(PurchaseOrEquip);
    }
    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        openShops.Add(this);
        CasualPopupPresentation.Cosmetics(this);
        selected=null;
        if(statusText!=null)MaterText.Set(statusText, "");
        var layer = GetComponent<Canvas>();
        if (layer != null) { layer.overrideSorting = true; layer.sortingOrder = 110; }
        CosmeticService.Changed += MarkDirty; wallet = MoneyScript.S;
        MaterText.Changed += MarkDirty;
        if (wallet != null) wallet.onChanged += MarkDirty;
        dirty = true;
        entrance = 0f; fade = GetComponent<CanvasGroup>();
    }
    private void OnDisable()
    {
        openShops.Remove(this);
        CosmeticService.Changed -= MarkDirty;
        MaterText.Changed -= MarkDirty;
        if (wallet != null) wallet.onChanged -= MarkDirty;
    }
    private void LateUpdate()
    {
        entrance += Time.unscaledDeltaTime;
        if (fade != null) fade.alpha = Mathf.Clamp01(entrance / .18f);
        if (dirty) { dirty = false; Refresh(); }
    }
    private void MarkDirty() => dirty = true;
    public void SelectSlot(CosmeticSlot value) { if(slot==value)return; GameAudioService.Play(GameSound.Tab); slot = value; selected = null; MaterText.Set(statusText, ""); dirty = true; }
    public void SelectItem(string id) { selected = id; MaterText.Set(statusText, ""); dirty = true; }
    public void Open()
    {
        if (IndianOceanAssets.ShooterSurvival.TimeManager.isGameRunning) return;
        gameObject.SetActive(true);
        GameAudioService.Play(GameSound.Open);
    }
    public void Close()
    {
        gameObject.SetActive(false);
        GameAudioService.Play(GameSound.Close);
        var player = FindFirstObjectByType<IndianOceanAssets.ShooterSurvival.PlayerScript>();
        if (player != null) player.ResetStartGesture();
    }
    public void PurchaseOrEquip()
    {
        var inventory = CosmeticService.Current;
        if (inventory == null || selected == null) return;
        var result = inventory.PurchaseOrEquip(selected);
        GameAudioService.Play(result == CosmeticPurchaseResult.Purchased ? GameSound.Upgrade : result == CosmeticPurchaseResult.Equipped ? GameSound.Equip : GameSound.Denied);
        MaterText.Set(statusText, result switch {
            CosmeticPurchaseResult.Purchased => "구매하고 착용했습니다.",
            CosmeticPurchaseResult.Equipped => "착용했습니다.",
            CosmeticPurchaseResult.InsufficientFunds => "보석이 부족합니다.",
            _ => "잠시 후 다시 시도해 주세요." });
        if(result==CosmeticPurchaseResult.InsufficientFunds && messagePanel!=null)
        {
            int price=inventory.Find(selected).price;
            int balance=MoneyScript.S!=null?MoneyScript.S.Jewel:0;
            messagePanel.Show("보석이 부족해요",$"보유 보석  {balance:N0}\n필요 보석  {price:N0}\n부족한 보석  {Mathf.Max(0,price-balance):N0}");
        }
        dirty = true;
    }
    public void Refresh()
    {
        var theme = GameUITheme.Current;
        var inventory = CosmeticService.Current;
        if (inventory == null) { MaterText.Set(detailText, "상점 데이터를 읽을 수 없습니다."); actionButton.interactable = false; return; }
        if (referencePresentation && selectionName != fittedSelectionName)
        {
            FitLocalizedSingleLine(selectionName, 18f);
            fittedSelectionName = selectionName;
        }
        if (coinBalance != null) MaterText.Set(coinBalance, (MoneyScript.S != null ? MoneyScript.S.Coin : 0).ToString("N0"));
        if (jewelBalance != null) MaterText.Set(jewelBalance, (MoneyScript.S != null ? MoneyScript.S.Jewel : 0).ToString("N0"));
        if (inventory.Find(selected)?.slot != slot) selected = inventory.Equipped(slot).id;
        bool rebuild = builtSlot != slot || cards.Count == 0 || !ReferenceEquals(builtInventory,inventory);
        if (rebuild)
        {
            foreach (var card in cards.Values) { card.SetActive(false); Destroy(card); }
            cards.Clear(); builtSlot = slot;
            if(builtInventory!=null&&!ReferenceEquals(builtInventory,inventory))preview.Dispose();
            builtInventory=inventory;
        }
        foreach (var row in inventory.Items.Where(r => r.slot == slot).OrderBy(r => r.price).ThenBy(r => r.id))
        {
            if (!cards.TryGetValue(row.id, out var go))
            {
                go = Instantiate(itemTemplate, itemsRoot, false); go.name = row.id; go.SetActive(true); cards.Add(row.id, go);
                if (referencePresentation)
                {
                    FitLocalizedSingleLine(go.transform.Find("Name")?.GetComponent<TMP_Text>(), 32f);
                    FitLocalizedSingleLine(go.transform.Find("Effect")?.GetComponent<TMP_Text>(), 18f);
                    FitLocalizedSingleLine(go.transform.Find("State")?.GetComponent<TMP_Text>(), 18f);
                }
                string id = row.id; go.GetComponent<Button>().onClick.AddListener(() => SelectItem(id));
            }
            MaterText.Set(go.transform.Find("Name").GetComponent<TMP_Text>(), DisplayName(row));
            bool equipped = inventory.Equipped(slot).id == row.id;
            MaterText.Set(go.transform.Find("State").GetComponent<TMP_Text>(), equipped ? "장착 중" : inventory.Owns(row.id) ? "보유 중" : $"{row.price:N0}");
            var priceIcon = go.transform.Find("CurrencyIcon")?.GetComponent<Image>();
            if (priceIcon != null) { priceIcon.sprite = jewelIcon; priceIcon.gameObject.SetActive(!inventory.Owns(row.id)); }
            var effectLabel = go.transform.Find("Effect")?.GetComponent<TMP_Text>();
            if (effectLabel != null) { if (KoreanConceptStyle.Active) MaterText.SetUserText(effectLabel, "장착 시) " + EquipmentRunEffects.Describe(row)); else MaterText.Set(effectLabel, EquipmentRunEffects.Describe(row)); }
            var image = go.transform.Find("Icon").GetComponent<Image>();
            var entry = visuals.Find(row.visualKey);
            image.sprite = referencePresentation ? fittedCardIcons.FirstOrDefault(icon=>icon!=null&&icon.name=="ShopIcon_"+row.visualKey)??entry?.icon : entry?.icon;
            image.color = entry?.icon != null ? Color.white : entry?.swatch ?? Color.white;
            go.GetComponent<Image>().color = referencePresentation ? Color.white : theme != null
                ? row.id == selected ? Color.Lerp(theme.card,theme.accent,.06f) : theme.card
                : lightCards
                ? row.id == selected ? new Color(.80f,.93f,.92f) : new Color(.94f,.94f,.90f)
                : row.id == selected ? new Color(.14f, .28f, .34f) : new Color(.065f, .13f, .18f);
            if (!FullUIHybridArt.Apply(go.GetComponent<Image>(), row.id == selected ? "item-selected" : "item-card"))
                CasualPopupArt.Apply(go.GetComponent<Image>(),"content-card");
            var marker = go.transform.Find("Selected");
            if (marker != null) marker.gameObject.SetActive(row.id == selected);
            if(referencePresentation)
            {
                var band=go.transform.Find("PriceBand")?.GetComponent<Image>();
                if(band!=null)band.color=equipped?new Color(.57f,.89f,.90f):new Color(.83f,.79f,.69f,.7f);
                var check=go.transform.Find("EquippedCheck");if(check!=null)check.gameObject.SetActive(equipped);
                var state=go.transform.Find("State").GetComponent<TMP_Text>();
                state.rectTransform.anchorMin=new Vector2(inventory.Owns(row.id)?.08f:.35f,.065f);
                state.rectTransform.anchorMax=new Vector2(inventory.Owns(row.id)?.92f:.79f,.185f);
            }
        }
        if(rebuild)
        {
            itemsRoot.GetComponent<EquipmentCardGrid>()?.RefreshLayout();
            var scroll=itemsRoot.GetComponentInParent<ScrollRect>();
            if(scroll!=null) { scroll.StopMovement(); scroll.verticalNormalizedPosition=1; }
        }
        var item = inventory.Find(selected);
        if (selectionName != null) MaterText.Set(selectionName, referencePresentation
            ? inventory.Equipped(slot).id == selected ? "현재 착용 중" : "미리보기" : DisplayName(item));
        string detailColor = theme != null ? ColorUtility.ToHtmlStringRGB(theme.ink) : "9DE8FF";
        MaterText.Set(detailText, DisplayDescription(item) + "\n<color=#" + detailColor + ">" + EquipmentRunEffects.Describe(item) + "</color>");
        bool wearing = inventory.Equipped(slot).id == selected;
        bool owned=inventory.Owns(selected);
        bool affordable=MoneyScript.S!=null && MoneyScript.S.Jewel>=item.price;
        MaterText.Set(actionText, wearing ? "장착 중" : owned ? "장착" : $"구매   {item.price:N0}");
        if (actionCurrencyIcon != null) { actionCurrencyIcon.sprite = jewelIcon; actionCurrencyIcon.gameObject.SetActive(!inventory.Owns(selected)); }
        actionButton.interactable = !wearing && (owned || affordable || messagePanel!=null);
        var disabledFill=actionButton.transform.Find("DisabledFill");
        if(disabledFill!=null)disabledFill.gameObject.SetActive(wearing);
        if(lightCards)
        {
            bool available=!wearing;
            if(actionButton.targetGraphic is Image actionImage&&activeTabSprite!=null&&inactiveTabSprite!=null)
                actionImage.sprite=available?activeTabSprite:inactiveTabSprite;
            actionButton.targetGraphic.color = theme != null
                ? Color.white
                : available ? new Color(.87f,.69f,.38f) : new Color(.065f,.13f,.18f);
            actionText.color = theme != null ? available ? theme.buttonInk : theme.muted
                : available ? new Color(.025f,.065f,.10f) : new Color(.72f,.80f,.84f);
            var colors=actionButton.colors;colors.disabledColor=Color.white;actionButton.colors=colors;
        }
        string skin = inventory.Equipped(CosmeticSlot.Skin).visualKey;
        string shoes = inventory.Equipped(CosmeticSlot.Shoes).visualKey;
        string hat = inventory.Equipped(CosmeticSlot.Hat).visualKey;
        if (slot == CosmeticSlot.Skin) skin = item.visualKey;
        if (slot == CosmeticSlot.Shoes) shoes = item.visualKey;
        if (slot == CosmeticSlot.Hat) hat = item.visualKey;
        preview.Show(skin, shoes, hat);
        if (!FullUIHybridArt.Bind(actionButton,true)) CasualPopupArt.Bind(actionButton,true);
        if(disabledFill!=null)disabledFill.gameObject.SetActive(false);
        SetTabColor(skinTab, slot == CosmeticSlot.Skin); SetTabColor(shoesTab, slot == CosmeticSlot.Shoes); SetTabColor(hatTab, slot == CosmeticSlot.Hat);
        FullUICommercePresentation.CosmeticSelection(this, item, owned, wearing, cards, selected);
    }
    private static bool UsesKoreanNoHatCopy(CosmeticItem item) => item.slot == CosmeticSlot.Hat && item.visualKey == "hat_none" && MaterText.Language.StartsWith("ko", System.StringComparison.OrdinalIgnoreCase);
    internal static string DisplayName(CosmeticItem item) => UsesKoreanNoHatCopy(item) ? "모자 미착용" : item.name;
    internal static string DisplayDescription(CosmeticItem item) => UsesKoreanNoHatCopy(item) ? "모자 없이 기본 모습으로 표시됩니다." : item.description;

    // Configure once per existing status field / newly created card. Reading the
    // authored size here preserves its maximum across locale changes and refreshes.
    private static void FitLocalizedSingleLine(TMP_Text label, float minimum)
    {
        if (label == null) return;
        float maximum = Mathf.Max(1f, label.fontSize);
        label.fontSizeMax = maximum;
        label.fontSizeMin = Mathf.Min(minimum, maximum);
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.maxVisibleLines = 1;
        label.overflowMode = TextOverflowModes.Truncate;
    }

    private void SetTabColor(Button tab, bool selected)
    {
        if (!FullUIHybridArt.Tab(tab, selected)) CasualPopupArt.Tab(tab,selected);
    }
}
