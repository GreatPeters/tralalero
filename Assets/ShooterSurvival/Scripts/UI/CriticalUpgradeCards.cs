using System.Linq;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;

// Existing permanent purchase bindings and approved stats motifs; no new save owner.
public static class CriticalUpgradeCards
{
    public static bool IsCriticalUpgrade(int id) =>
        id == UpgradeTables.CriticalChanceUpgradeId || id == UpgradeTables.CriticalDamageUpgradeId;

    public static Sprite Icon(int id)
    {
        return Resources.Load<Sprite>("UI/CriticalUpgrades20261117/" +
            (id == UpgradeTables.CriticalChanceUpgradeId ? "critical-chance" : "critical-damage"));
    }

    public static void Ensure(CanvasScript canvas)
    {
        var window = canvas != null ? canvas.transform.Find("UI/Upgrade2") : null;
        if (window == null) return;
        var cards = window.GetComponentsInChildren<UpgradeUI>(true);
        var template = cards.FirstOrDefault(c => c.UpgradeId == 1);
        if (template == null) throw new System.InvalidOperationException("Permanent attack card template is missing.");
        foreach (int id in new[] { UpgradeTables.CriticalChanceUpgradeId, UpgradeTables.CriticalDamageUpgradeId })
        {
            if (cards.Any(c => c.UpgradeId == id)) continue;
            bool chance = id == UpgradeTables.CriticalChanceUpgradeId;
            string title = chance ? "치명타 확률" : "치명타 피해";
            var card = Object.Instantiate(template, template.transform.parent, false);
            card.name = "CriticalUpgrade" + id;
            card.ConfigurePermanentUpgrade(id, title, Icon(id),
                chance ? "upgrade.critical_chance.name" : "upgrade.critical_damage.name");
            var effect = card.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Effect");
            if (effect != null) MaterText.Set(effect, title);
            card.gameObject.SetActive(true);
        }
        // This is the last bootstrap pass, after all the permanent cards exist.
        foreach (int id in new[] { UpgradeTables.SwitchCooldownUpgradeId, UpgradeTables.SwitchDurationUpgradeId,
            UpgradeTables.SwitchPowerUpgradeId, UpgradeTables.MaxHealthDamageUpgradeId })
            cards.FirstOrDefault(c => c.UpgradeId == id)?.transform.SetAsLastSibling();
        template.transform.parent.GetComponent<EquipmentCardGrid>()?.RefreshLayout();
    }
}
