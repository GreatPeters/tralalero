using System;
using System.Linq;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;

// Shop-only exports hide the source switch-glyph layer; the shared HUD artwork stays unchanged.
public static class ModeUpgradeCards
{
    public const string SwitchCooldownIcon = "UI/WeaponSwitchUpgrades/SwitchCooldown";
    public const string SwitchDurationIcon = "UI/WeaponSwitchUpgrades/SwitchBoostDuration";
    public const string SwitchPowerIcon = "UI/WeaponSwitchUpgrades/SwitchAttackBonus";
    public static bool IsModeUpgrade(int id) => id == UpgradeTables.RapidFireUpgradeId || id == UpgradeTables.LongRangeUpgradeId;
    public static string Title(int id) => id == UpgradeTables.RapidFireUpgradeId ? "연사 강화" : "장거리 강화";
    public static string Effect(int id) => id == UpgradeTables.RapidFireUpgradeId ? "연사 모드 공속" : "장거리 모드 사거리";
    public static Sprite Icon(int id) => id switch
    {
        UpgradeTables.RapidFireUpgradeId => Resources.Load<Sprite>("UI/ShopWeaponMode/ShopModeRapidFire"),
        UpgradeTables.LongRangeUpgradeId => Resources.Load<Sprite>("UI/ShopWeaponMode/ShopModeLongRange"),
        UpgradeTables.SwitchCooldownUpgradeId => Resources.Load<Sprite>(SwitchCooldownIcon),
        UpgradeTables.SwitchDurationUpgradeId => Resources.Load<Sprite>(SwitchDurationIcon),
        UpgradeTables.SwitchPowerUpgradeId => Resources.Load<Sprite>(SwitchPowerIcon),
        _ => null
    };

    public static void Ensure(CanvasScript canvas)
    {
        if (canvas == null) return;
        var window = canvas.transform.Find("UI/Upgrade2");
        if (window == null) return;
        var cards = window.GetComponentsInChildren<UpgradeUI>(true);
        var template = Array.Find(cards, c => c.UpgradeId == 1);
        if (template == null) throw new InvalidOperationException("Permanent upgrade card template is missing.");
        foreach (int id in new[] { UpgradeTables.RapidFireUpgradeId, UpgradeTables.LongRangeUpgradeId,
            UpgradeTables.SwitchCooldownUpgradeId, UpgradeTables.SwitchDurationUpgradeId, UpgradeTables.SwitchPowerUpgradeId })
        {
            if (cards.Any(c => c.UpgradeId == id)) continue;
            var clone = UnityEngine.Object.Instantiate(template, template.transform.parent, false);
            clone.name = "ModeUpgrade" + id;
            var effect = clone.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Effect");
            if (IsModeUpgrade(id))
            {
                clone.ConfigureModeUpgrade(id, Title(id), Icon(id));
                MaterText.Set(effect, Effect(id));
            }
            else
            {
                var row = UpgradeTables.Get(id, 1);
                clone.ConfigurePermanentUpgrade(id, row.item, Icon(id), row.nameTextId);
                UpgradeUI.SetDescription(effect, row);
            }
            clone.gameObject.SetActive(true);
        }
        template.transform.parent.GetComponent<EquipmentCardGrid>()?.RefreshLayout();
    }
}
