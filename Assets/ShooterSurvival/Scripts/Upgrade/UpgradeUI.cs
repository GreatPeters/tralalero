using System.Collections.Generic;
using System.Globalization;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class UpgradeUI : MonoBehaviour
{
    private const string MissileDurationDisplayName = "미사일 지속 시간";
    private const string MissileDurationDescription = "미사일 지속 시간이 증가합니다!";

    private enum LayoutMode
    {
        Auto,
        Legacy,
        CardV2
    }

    [Header("Data")]
    [SerializeField] private int upgradeId = 1;
    [SerializeField] private LayoutMode layoutMode = LayoutMode.Auto;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI valueText;
    [SerializeField] private TextMeshProUGUI currentValueText;
    [SerializeField] private TextMeshProUGUI nextValueText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private TextMeshProUGUI priceText;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image priceCurrencyImage;
    [SerializeField] private Sprite coinPriceSprite;
    [SerializeField] private Sprite jewelPriceSprite;
    [SerializeField] private GameObject dimb;
    [SerializeField] private Button buyButton;
    [SerializeField] private TextMeshProUGUI buyLabel;

    [Header("Visual (optional)")]
    [SerializeField] private SpriteDatabase spriteDatabase;
    [SerializeField] private string iconKey;
    [SerializeField] private string displayNameOverride;
    [SerializeField] private Sprite iconOverride;
    [SerializeField] private Color priceNotEnoughColor = new Color(1f, 0.35f, 0.35f);
    [SerializeField] private Color priceLockedColor = new Color(0.7f, 0.7f, 0.7f);

    private int level;
    private bool hasCachedPriceNormalColor;
    private Color cachedPriceNormalColor;

    private string FormatValue(float value, ValueType valueType, UpgradeStatManager.UpgradeType type)
    {
        if (type == UpgradeStatManager.UpgradeType.WEAPON_SWITCH_POWER)
            return "+" + (IndianOceanAssets.ShooterSurvival.PlayerWeaponMode.BaseBoostPercent + value).ToString("0") + "%";
        if (type == UpgradeStatManager.UpgradeType.ROUTE_PREPARATION)
            return (value > 0f ? "-" : "") + value.ToString("0") + "%";
        if (type == UpgradeStatManager.UpgradeType.CRITICAL_CHANCE)
            return Mathf.Clamp(IndianOceanAssets.ShooterSurvival.CriticalStrike.BaseChancePercent + value,
                IndianOceanAssets.ShooterSurvival.CriticalStrike.BaseChancePercent,
                IndianOceanAssets.ShooterSurvival.CriticalStrike.MaxChancePercent).ToString("#,0.##") + "%";
        if (type == UpgradeStatManager.UpgradeType.CRITICAL_DAMAGE)
            value = Mathf.Clamp(IndianOceanAssets.ShooterSurvival.CriticalStrike.BaseBonusDamagePercent + value,
                IndianOceanAssets.ShooterSurvival.CriticalStrike.BaseBonusDamagePercent,
                IndianOceanAssets.ShooterSurvival.CriticalStrike.MaxBonusDamagePercent);
        string number = (value >= 0f ? "+" : "") + value.ToString("#,0.##");
        return valueType == ValueType.Percent ? $"{number}%" : number;
    }

    private void SetUpgradeValue(TMP_Text target, float value, ValueType valueType, UpgradeStatManager.UpgradeType upgradeType)
    {
        if (upgradeType == UpgradeStatManager.UpgradeType.WEAPON_SWITCH_COOLDOWN ||
            upgradeType == UpgradeStatManager.UpgradeType.WEAPON_SWITCH_DURATION)
        {
            float seconds = upgradeType == UpgradeStatManager.UpgradeType.WEAPON_SWITCH_COOLDOWN
                ? PlayerWeaponMode.CooldownSeconds(value) : PlayerWeaponMode.BaseBoostSeconds + value;
            MaterText.SetFormat(target, "{0}초", seconds.ToString("0.##", CultureInfo.InvariantCulture));
            return;
        }
        string display = FormatValue(value, valueType, upgradeType);
        // Numeric-only labels normally skip localization bindings. Preparation needs
        // explicit glyph fallback for the leading ASCII hyphen on the small SDF values.
        if (upgradeType == UpgradeStatManager.UpgradeType.ROUTE_PREPARATION)
            MaterText.SetUserText(target, display);
        else MaterText.Set(target, display);
    }

    private string FormatNameWithLevel(string itemName, int currentLevel)
    {
        if (string.IsNullOrWhiteSpace(itemName))
            return string.Empty;

        return currentLevel > 0 ? $"{itemName} ({currentLevel})" : itemName;
    }

    private string GetDisplayName(UpgradeRow row)
    {
        if (!string.IsNullOrWhiteSpace(displayNameOverride)) return displayNameOverride;
        return row.type == UpgradeStatManager.MissileDurationUpgradeType
            ? MissileDurationDisplayName
            : row.item;
    }

    private void SetName(UpgradeRow row, bool cardLayout)
    {
        string title = GetDisplayName(row);
        if (!string.IsNullOrEmpty(row.nameTextId))
            MaterText.SetId(nameText, row.nameTextId, title, !cardLayout && level > 0 ? $" ({level})" : "");
        else
            MaterText.Set(nameText, cardLayout ? title : FormatNameWithLevel(title, level));
    }

    internal static void SetDescription(TMP_Text target, UpgradeRow row)
    {
        if (!string.IsNullOrEmpty(row.effectTextId))
            MaterText.SetId(target, row.effectTextId, row.note);
        else
            MaterText.Set(target, GetDescription(row));
    }

    private static string GetDescription(UpgradeRow row)
    {
        if (row.type == UpgradeStatManager.MissileDurationUpgradeType)
            return MissileDurationDescription;
        return string.IsNullOrWhiteSpace(row.note) ? row.item : row.note;
    }

    void Awake()
    {
        AutoBindReferences();

        if (buyButton != null)
            buyButton.onClick.AddListener(Buy);
    }

    void Start()
    {
        AutoBindReferences();
        Load();
        SyncCurrentLevelStat();
        Refresh();
    }

    void OnValidate()
    {
        AutoBindReferences();
    }

    void OnEnable()
    {
        // Retain authored IDs even when retired cards are hidden or reordered.
        if (UpgradeTables.IsRetiredUpgradeId(upgradeId))
        {
            gameObject.SetActive(false);
            return;
        }
        if (MoneyScript.S != null)
            MoneyScript.S.onChanged += Refresh;
    }

    void OnDisable()
    {
        if (MoneyScript.S != null)
            MoneyScript.S.onChanged -= Refresh;
    }

    void OnDestroy()
    {
        if (buyButton != null)
            buyButton.onClick.RemoveListener(Buy);
    }

    void Refresh()
    {
        bool useCardV2Layout = ResolveLayoutMode() == LayoutMode.CardV2;
        UpgradeTables.TryGet(upgradeId, level, out var currentRow);
        CachePriceNormalColor();

        if (!useCardV2Layout && levelText != null)
            MaterText.Set(levelText, "Lv " + level);

        if (!UpgradeTables.TryGet(upgradeId, level + 1, out var next))
        {
            ApplyIcon(currentRow);
            ApplyPriceCurrency(currentRow.priceType);
            ApplyMaxTexts(useCardV2Layout, currentRow);

            if (descriptionText != null)
                MaterText.Set(descriptionText, string.Empty);

            if (priceText != null)
            {
                MaterText.Set(priceText, "-");
                priceText.color = priceLockedColor;
            }

            SetBuyState(canInteract: false, showDim: true);
            return;
        }

        ApplyIcon(next);
        ApplyPriceCurrency(next.priceType);

        float currentValue = 0f;
        if (UpgradeStatManager.S != null)
            currentValue = next.valueType == ValueType.Percent
                ? UpgradeStatManager.S.GetPercentStat(next.type)
                : UpgradeStatManager.S.GetFlatStat(next.type);

        bool unlocked = true;
        if (!unlocked)
        {
            ApplyTexts(currentRow, next, currentValue, useCardV2Layout);

            if (priceText != null)
            {
                MaterText.Set(priceText, next.price.ToString("N0"));
                priceText.color = priceLockedColor;
            }

            SetBuyState(canInteract: false, showDim: true);
            return;
        }

        ApplyTexts(currentRow, next, currentValue, useCardV2Layout);

        if (priceText != null)
            MaterText.Set(priceText, next.price.ToString("N0"));

        bool enoughMoney = HasEnoughMoney(next);

        SetBuyState(canInteract: enoughMoney, showDim: false);

        if (priceText != null)
            priceText.color = enoughMoney ? cachedPriceNormalColor : priceNotEnoughColor;
    }

    void ApplyMaxTexts(bool useCardV2Layout, UpgradeRow currentRow)
    {
        if (nameText != null)
            SetName(currentRow, useCardV2Layout);

        if (useCardV2Layout && levelText != null) MaterText.SetFormat(levelText, "레벨 {0} / {1}", string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0}", level), string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0}", UpgradeTables.MaxLevel(upgradeId)));

        if (!useCardV2Layout)
        {
            if (valueText != null)
                MaterText.Set(valueText, "MAX");
            return;
        }

        float currentValue = currentRow.level > 0 ? currentRow.amount : 0f;
        ValueType currentValueType = currentRow.level > 0 ? currentRow.valueType : ValueType.Value;

        if (currentValueText != null)
            SetUpgradeValue(currentValueText, currentValue, currentValueType, currentRow.type);

        if (nextValueText != null)
            MaterText.Set(nextValueText, "MAX");

        if (valueText != null && currentValueText == null && nextValueText == null)
            MaterText.Set(valueText, "MAX");
    }

    void ApplyTexts(UpgradeRow currentRow, UpgradeRow next, float currentValue, bool useCardV2Layout)
    {
        if (nameText != null)
            SetName(next, useCardV2Layout);

        if (useCardV2Layout)
        {
            float displayCurrent = currentRow.level > 0 ? currentRow.amount : 0f;
            ValueType displayValueType = currentRow.level > 0 ? currentRow.valueType : next.valueType;

            if (currentValueText != null)
                SetUpgradeValue(currentValueText, displayCurrent, displayValueType, next.type);

            if (nextValueText != null)
                SetUpgradeValue(nextValueText, next.amount, next.valueType, next.type);

            if (valueText != null && currentValueText == null && nextValueText == null)
                SetUpgradeValue(valueText, displayCurrent, displayValueType, next.type);

            if (descriptionText != null && descriptionText != buyLabel)
                SetDescription(descriptionText, next);

            if (levelText != null)
                MaterText.SetFormat(levelText, "레벨 {0} / {1}", string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0}", level), string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0}", UpgradeTables.MaxLevel(upgradeId)));

            return;
        }

        if (valueText != null)
            SetUpgradeValue(valueText, currentValue, next.valueType, next.type);
    }

    void SetBuyState(bool canInteract, bool showDim)
    {
        if (buyLabel != null) MaterText.Set(buyLabel, showDim ? "최대 레벨" : "강화");
        if (buyButton != null)
            buyButton.interactable = canInteract;

        if (dimb != null)
            dimb.SetActive(showDim);
    }

    bool HasEnoughMoney(UpgradeRow row)
    {
        if (MoneyScript.S == null)
            return false;

        // Rendering/checking affordability must never purchase an upgrade.
        return row.priceType switch
        {
            PriceType.Coin => MoneyScript.S.Coin >= row.price,
            PriceType.Jewel => MoneyScript.S.Jewel >= row.price,
            _ => true
        };
    }

    public bool InsufficientFunds => !UpgradeTables.IsRetiredUpgradeId(upgradeId) && UpgradeTables.TryGet(upgradeId, level + 1, out var next) && !HasEnoughMoney(next);
    public int UpgradeId => upgradeId;

    internal void ConfigureModeUpgrade(int id, string title, Sprite icon)
    {
        if (!ModeUpgradeCards.IsModeUpgrade(id) || icon == null) throw new System.ArgumentException("Approved mode upgrade data required.");
        ConfigurePermanentUpgrade(id, title, icon);
    }

    internal void ConfigurePermanentUpgrade(int id, string title, Sprite icon = null, string titleId = null)
    {
        if (!UpgradeTables.TryGet(id, 1, out _) || string.IsNullOrWhiteSpace(title))
            throw new System.ArgumentException("Existing permanent upgrade data required.");
        upgradeId = id; displayNameOverride = title;
        if (icon != null) iconOverride = icon;
        if (nameText != null)
        {
            if (!string.IsNullOrEmpty(titleId))
                MaterText.SetId(nameText, titleId, title);
            else
                MaterText.Set(nameText, title);
        }
        if (iconImage != null && icon != null) { iconImage.sprite = icon; iconImage.preserveAspect = true; }
        Load();
    }

    public bool TryBuy()
    {
        if (UpgradeTables.IsRetiredUpgradeId(upgradeId) || (ReplayFeaturePolicy.SuppressCampaignWrites && !DeviceCheatSession.CanUseTestEconomy)) return false;
        Load();
        int previousLevel = level;
        Buy();
        return level > previousLevel;
    }

    bool purchasing;
    void Buy()
    {
        if(purchasing)return;purchasing=true;try{
        if (UpgradeTables.IsRetiredUpgradeId(upgradeId)) return;
        if (ReplayFeaturePolicy.SuppressCampaignWrites && !DeviceCheatSession.CanUseTestEconomy) return;
        if (!UpgradeTables.TryGet(upgradeId, level + 1, out var next))
            return;

        bool unlocked = true;
        if (!unlocked)
            return;

        if (!HasEnoughMoney(next))
        {
            GameAudioService.Play(GameSound.Denied);
            Debug.Log("Not enough currency for upgrade.");
            return;
        }

        if (!Pay(next))
            return;

        level=AccountLocalStore.CanWrite?AccountLocalStore.Ledger.Current.PurchasedLevel("upgrade_lv_"+upgradeId):level+1;
        GameAudioService.Play(GameSound.Upgrade);
        Save();

        if (UpgradeStatManager.S != null)
            UpgradeStatManager.S.ApplyUpgrade(next.type, next.amount, next.valueType);

        var player = FindFirstObjectByType<IndianOceanAssets.ShooterSurvival.PlayerScript>();
        if (player != null)
            player.RefreshUpgradeStats();

        Refresh();
        }finally{purchasing=false;}
    }

    bool Pay(UpgradeRow row)
    {
        if (MoneyScript.S == null)
            return false;

        if(AccountLocalStore.CanWrite)return AccountLocalStore.Change(x=>x.PurchaseUpgrade(upgradeId,level));
        return row.priceType switch
        {
            PriceType.Coin => MoneyScript.S.SpendCoin(row.price),
            PriceType.Jewel => MoneyScript.S.SpendJewel(row.price),
            _ => true
        };
    }

    void Load()
    {
        level = DeviceCheatSession.ReadTestInt("upgrade_lv_" + upgradeId, AccountLocalStore.PurchasedLevel("upgrade_lv_"+upgradeId,PlayerPrefs.GetInt("upgrade_lv_" + upgradeId, 0)));
    }

    void SyncCurrentLevelStat()
    {
        if (UpgradeStatManager.S == null)
            return;

        if (UpgradeTables.TryGet(upgradeId, level, out var currentRow) && currentRow.level > 0)
        {
            UpgradeStatManager.S.ApplyUpgrade(currentRow.type, currentRow.amount, currentRow.valueType);
            return;
        }

        if (UpgradeTables.TryGet(upgradeId, 1, out var firstRow))
            UpgradeStatManager.S.ApplyUpgrade(firstRow.type, 0f, firstRow.valueType);
    }

    void Save()
    {
        if (DeviceCheatSession.TryWriteTestInt("upgrade_lv_" + upgradeId, level)) return;
        if (ReplayFeaturePolicy.SuppressCampaignWrites) return;
        PlayerPrefs.SetInt("upgrade_lv_" + upgradeId, level);
        PlayerPrefs.Save();
    }

    LayoutMode ResolveLayoutMode()
    {
        if (layoutMode != LayoutMode.Auto)
            return layoutMode;

        return HasCardStructure() ? LayoutMode.CardV2 : LayoutMode.Legacy;
    }

    bool HasCardStructure()
    {
        return transform.Find("Up") != null || transform.Find("Down") != null;
    }

    void AutoBindReferences()
    {
        if (buyButton == null)
            buyButton = GetComponent<Button>();

        if (spriteDatabase == null)
            spriteDatabase = FindSpriteDatabaseAsset();

        BindTextsByHint();
        BindIconByHint();

        Transform up = transform.Find("Up");
        Transform down = transform.Find("Down");

        if (up != null)
        {
            var upTexts = GetDirectTexts(up);

            if (nameText == null && upTexts.Count > 0)
                nameText = upTexts[0];

            if (currentValueText == null && upTexts.Count > 1)
                currentValueText = upTexts[1];

            if (nextValueText == null && upTexts.Count > 2)
                nextValueText = upTexts[2];

            if (valueText == null && currentValueText != null)
                valueText = currentValueText;
        }

        if (down != null)
        {
            var downTexts = GetDirectTexts(down);

            if (descriptionText == null && downTexts.Count > 0)
                descriptionText = downTexts[0];

            if (priceText == null && downTexts.Count > 1)
                priceText = downTexts[1];

            if (priceText == null && downTexts.Count > 0)
                priceText = downTexts[0];

            if (dimb == null)
                dimb = FindDimObject(down, downTexts);
        }

        if (priceText != null && dimb == priceText.gameObject)
            dimb = null;
    }

    void BindTextsByHint()
    {
        var texts = GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (var text in texts)
            TryBindText(text);
    }

    void TryBindText(TextMeshProUGUI text)
    {
        string hint = NormalizeHint(text.gameObject.name + " " + text.text);

        if (nameText == null && MatchesAny(hint, "name", "item", "title"))
        {
            nameText = text;
            return;
        }

        if (levelText == null && MatchesAny(hint, "lv", "level"))
        {
            levelText = text;
            return;
        }

        if (currentValueText == null && MatchesAny(hint, "current", "cur", "before", "prev", "now"))
        {
            currentValueText = text;
            if (valueText == null)
                valueText = text;
            return;
        }

        if (nextValueText == null && MatchesAny(hint, "next", "after", "target"))
        {
            nextValueText = text;
            return;
        }

        if (descriptionText == null && MatchesAny(hint, "note", "desc", "description", "info"))
        {
            descriptionText = text;
            return;
        }

        if (priceText == null && MatchesAny(hint, "price", "cost", "coinvalue", "coinvalue", "coin_value", "costtext"))
        {
            priceText = text;
            return;
        }

        if (valueText == null && MatchesAny(hint, "value", "stat"))
            valueText = text;
    }

    void BindIconByHint()
    {
        if (iconImage != null && priceCurrencyImage != null)
            return;

        var images = GetComponentsInChildren<Image>(true);
        foreach (var image in images)
        {
            if (image == null || image == GetComponent<Image>())
                continue;

            string hint = NormalizeHint(image.gameObject.name);
            if (priceCurrencyImage == null &&
                MatchesAny(hint, "coin", "currency", "priceicon"))
            {
                priceCurrencyImage = image;
                continue;
            }

            if (iconImage == null &&
                MatchesAny(hint, "icon", "thumb", "sprite"))
            {
                iconImage = image;
            }
        }
    }

    static string NormalizeHint(string raw)
    {
        return (raw ?? string.Empty).Trim().ToLowerInvariant().Replace(" ", "").Replace("_", "");
    }

    static bool MatchesAny(string source, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (source.Contains(key))
                return true;
        }

        return false;
    }

    void ApplyIcon(UpgradeRow currentRow)
    {
        if (iconImage != null && iconOverride != null) { iconImage.sprite = iconOverride; return; }
        if (iconImage == null || spriteDatabase == null)
            return;

        string[] keys = BuildIconKeyCandidates(currentRow);
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            if (string.IsNullOrWhiteSpace(key))
                continue;

            if (!spriteDatabase.TryGetSprite(key, out var sprite))
                continue;

            iconImage.sprite = sprite;
            return;
        }
    }

    void ApplyPriceCurrency(PriceType priceType)
    {
        if (priceCurrencyImage == null)
            return;

        Sprite sprite = priceType == PriceType.Jewel
            ? jewelPriceSprite
            : coinPriceSprite;
        if (sprite != null)
            priceCurrencyImage.sprite = sprite;
    }

    void CachePriceNormalColor()
    {
        if (hasCachedPriceNormalColor || priceText == null)
            return;

        cachedPriceNormalColor = priceText.color;
        hasCachedPriceNormalColor = true;
    }

    string[] BuildIconKeyCandidates(UpgradeRow currentRow)
    {
        string rowItem = currentRow.item ?? string.Empty;
        string typeKey = currentRow.type.ToString();

        return new[]
        {
            iconKey,
            typeKey,
            NormalizeKey(typeKey),
            upgradeId.ToString(),
            "upgrade_" + upgradeId,
            NormalizeKey(rowItem),
            rowItem,
            NormalizeKey(gameObject.name),
            gameObject.name
        };
    }

    static string NormalizeKey(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToLowerInvariant().Replace(" ", "").Replace("_", "");
    }

    static SpriteDatabase FindSpriteDatabaseAsset()
    {
#if UNITY_EDITOR
        string[] guids = AssetDatabase.FindAssets("t:SpriteDatabase");
        if (guids.Length == 0)
            return null;

        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        return AssetDatabase.LoadAssetAtPath<SpriteDatabase>(path);
#else
        return null;
#endif
    }

    static List<TextMeshProUGUI> GetDirectTexts(Transform parent)
    {
        var results = new List<TextMeshProUGUI>();

        for (int i = 0; i < parent.childCount; i++)
        {
            var text = parent.GetChild(i).GetComponent<TextMeshProUGUI>();
            if (text != null)
                results.Add(text);
        }

        return results;
    }

    static GameObject FindDimObject(Transform root, List<TextMeshProUGUI> texts)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (child.GetComponent<TextMeshProUGUI>() != null)
                continue;

            string lowerName = child.name.ToLowerInvariant();

            if (lowerName.Contains("dim") || lowerName.Contains("lock") || lowerName.Contains("max"))
                return child.gameObject;
        }

        return null;
    }
}
