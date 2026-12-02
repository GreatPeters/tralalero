using System.Collections.Generic;
using UnityEngine;

public static class UpgradeTables
{
    public const int RapidFireUpgradeId = 11;
    public const int LongRangeUpgradeId = 12;
    public const int WeaponModeUpgradeMaxLevel = 50;
    public const int WeaponModeUpgradePercentPerLevel = 2;
    public const float WeaponModeUpgradeBonusCap = WeaponModeUpgradeMaxLevel * WeaponModeUpgradePercentPerLevel;
    public const int MaxHealthDamageUpgradeId = 13;
    public const float MaxShatterPercent = 3.9f;
    public const int CriticalChanceUpgradeId = 14;
    public const int CriticalDamageUpgradeId = 15;
    public const int RoutePreparationUpgradeId = 16;

    public const int SwitchCooldownUpgradeId = 17;
    public const int SwitchDurationUpgradeId = 18;
    public const int SwitchPowerUpgradeId = 19;
    public const string SwitchCooldownText = "upgrade.switch_cooldown";
    public const string SwitchDurationText = "upgrade.switch_duration";
    public const string SwitchPowerText = "upgrade.switch_power";

    // Keep the old workbook/save ID reserved; it is no longer a purchasable stat.
    public const int RetiredAttackSpeedUpgradeId = 3;
    public const int RetiredMissileDurationUpgradeId = 4;
    public const int RetiredLateralUpgradeId = 10;

    // IDs and enum values remain reserved for local/account save compatibility.
    public static bool IsRetiredUpgradeId(int id) =>
        id == RetiredAttackSpeedUpgradeId || id == RetiredMissileDurationUpgradeId ||
        id == RetiredLateralUpgradeId || id == RoutePreparationUpgradeId;

    public static bool IsModeReplacedUpgradeType(UpgradeStatManager.UpgradeType type) =>
        type == UpgradeStatManager.UpgradeType.ATT_SPEED ||
        type == UpgradeStatManager.MissileDurationUpgradeType;
    private const string FileName = GameDataWorkbook.FileName;
    private const string SheetName = "\uC5C5\uADF8\uB808\uC774\uB4DC";

    private static Dictionary<int, Dictionary<int, UpgradeRow>> _map;

    public static IEnumerable<int> Ids
    {
        get { EnsureInit(); return _map.Keys; }
    }

    public static int MaxLevel(int id)
    {
        EnsureInit();
        if (!_map.TryGetValue(id, out var levels)) return 0;
        int maximum = 0;
        foreach (int level in levels.Keys) if (level > maximum) maximum = level;
        return maximum;
    }

    private static void EnsureInit()
    {
        if (_map != null) return;

        var rows = TableCache.Load(FileName, SheetName, new UpgradeRowParser(),
            dbg: new ExcelSheetLoader.DebugOptions
            {
                logSheetNames = false,
                logHeaderRow = true,
                logFirstDataRows = true,
                firstDataRowsCount = 3
            });

        _map = new Dictionary<int, Dictionary<int, UpgradeRow>>();

        foreach (var r in rows)
        {
            if (IsRetiredUpgradeId(r.id) || IsModeReplacedUpgradeType(r.type) ||
                r.type == UpgradeStatManager.UpgradeType.LATERAL_SPEED) continue;
            if (!_map.TryGetValue(r.id, out var lvMap))
                _map[r.id] = lvMap = new Dictionary<int, UpgradeRow>();

            lvMap[r.level] = PermanentUpgradeBalance.FromAuthored(r);
        }

        AddWeaponSwitchRows(SwitchCooldownUpgradeId, 50, UpgradeStatManager.UpgradeType.WEAPON_SWITCH_COOLDOWN, 1f,
            ValueType.Percent, SwitchCooldownText, "전환 대기시간", "원거리와 연사를 더 자주 바꿀 수 있어요.", 3000, 250, 20);
        AddWeaponSwitchRows(SwitchDurationUpgradeId, 40, UpgradeStatManager.UpgradeType.WEAPON_SWITCH_DURATION, .05f,
            ValueType.Value, SwitchDurationText, "전환 후 강화 시간", "모드 전환 후 공격력이 더 오래 올라요.", 3500, 300, 22);
        AddWeaponSwitchRows(SwitchPowerUpgradeId, 80, UpgradeStatManager.UpgradeType.WEAPON_SWITCH_POWER, 1f,
            ValueType.Percent, SwitchPowerText, "전환 후 추가 공격력", "모드 전환 직후 공격력이 더 크게 올라요.", 4000, 350, 25);

        Debug.Log($"[UpgradeTables] Ready. workbook rows={rows.Count}");
    }

    private static void AddWeaponSwitchRows(int id, int cap, UpgradeStatManager.UpgradeType type, float step,
        ValueType valueType, string textKey, string title, string note, int initial, int linear, int quadratic)
    {
        if (_map.ContainsKey(id)) throw new System.InvalidOperationException("Duplicate upgrade ID " + id);
        var levels = _map[id] = new Dictionary<int, UpgradeRow>(cap);
        string nameId = textKey + ".name", effectId = textKey + ".effect";
        for (int level = 1; level <= cap; level++)
        {
            int n = level - 1;
            int basePrice = initial + linear * n + quadratic * n * n;
            levels.Add(level, new UpgradeRow { id = id, level = level, type = type, amount = step * level,
                valueType = valueType, priceType = PriceType.Coin, price = Mathf.RoundToInt(basePrice * .70f),
                item = title, nameTextId = nameId, note = note, effectTextId = effectId });
        }
    }

    public static UpgradeRow Get(int id, int level)
    {
        EnsureInit();
        return _map[id][level];
    }

    public static bool TryGet(int id, int level, out UpgradeRow row)
    {
        EnsureInit();
        row = default;

        if (!_map.TryGetValue(id, out var lvMap)) return false;
        return lvMap.TryGetValue(level, out row);
    }

    public static void Reload()
    {
        _map = null;
        TableCache.Clear(FileName, SheetName);
        EnsureInit();
    }
}
