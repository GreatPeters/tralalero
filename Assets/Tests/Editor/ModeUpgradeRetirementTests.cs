#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IndianOceanAssets.ShooterSurvival;
using IndianOceanAssets.ShooterSurvival.Account;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class ModeUpgradeRetirementTests
{
    private readonly List<GameObject> objects = new();
    private readonly Dictionary<string, (bool exists, float floatValue, int intValue, bool integer)> saved = new();
    private UpgradeStatManager previous;
    private UpgradeStatManager stats;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        previous = UpgradeStatManager.S;
        foreach (string type in Enum.GetNames(typeof(UpgradeStatManager.UpgradeType)))
        {
            Remember("upgrade_stat_" + type, false);
            Remember("upgrade_stat_type_" + type, true);
        }
        for (int id = 1; id <= 12; id++) Remember("upgrade_lv_" + id, true);
        Remember("coin", true);
        Remember("jewel", true);
        stats = Make("Isolated retired upgrade stats").AddComponent<UpgradeStatManager>();
        UpgradeStatManager.S = stats;
    }

    private void Remember(string key, bool integer) =>
        saved[key] = (PlayerPrefs.HasKey(key), integer ? 0f : PlayerPrefs.GetFloat(key), integer ? PlayerPrefs.GetInt(key) : 0, integer);

    private GameObject Make(string name)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        objects.Add(go);
        return go;
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var go in objects) if (go != null) Object.DestroyImmediate(go);
        objects.Clear();
        UpgradeStatManager.S = previous;
        foreach (var pair in saved)
        {
            if (!pair.Value.exists) PlayerPrefs.DeleteKey(pair.Key);
            else if (pair.Value.integer) PlayerPrefs.SetInt(pair.Key, pair.Value.intValue);
            else PlayerPrefs.SetFloat(pair.Key, pair.Value.floatValue);
        }
        saved.Clear();
        PlayerPrefs.Save();
    }

    [Test]
    public void ActiveRowsKeepOriginalIdsAndRetiredRowsHaveNoPurchaseLevels()
    {
        Assert.That(UpgradeTables.Ids, Is.EquivalentTo(new[] { 1, 2, 5, 6, 7, 8, 9, 11, 12, 13, 14, 15, 17, 18, 19 }));
        foreach (int id in new[] { 3, 4, 10 })
        {
            Assert.That(UpgradeTables.MaxLevel(id), Is.Zero);
            for (int level = 0; level <= 31; level++) Assert.That(UpgradeTables.TryGet(id, level, out _), Is.False);
        }
        Assert.That((int)UpgradeStatManager.UpgradeType.ATT_SPEED, Is.EqualTo(2));
        Assert.That((int)UpgradeStatManager.UpgradeType.PROJECTILE_SPEED, Is.EqualTo(3));
        Assert.That((int)UpgradeStatManager.UpgradeType.BOSS_DAMAGE, Is.EqualTo(4));
        Assert.That((int)UpgradeStatManager.UpgradeType.LATERAL_SPEED, Is.EqualTo(9));
    }

    [TestCase(UpgradeStatManager.UpgradeType.ATT_SPEED, 3, ValueType.Percent)]
    [TestCase(UpgradeStatManager.UpgradeType.ATT_SPEED, 3, ValueType.Value)]
    [TestCase(UpgradeStatManager.UpgradeType.PROJECTILE_SPEED, 4, ValueType.Percent)]
    [TestCase(UpgradeStatManager.UpgradeType.PROJECTILE_SPEED, 4, ValueType.Value)]
    public void RetiredSavedContributionIsZeroWithoutRewritingPurchaseOrRawStat(
        UpgradeStatManager.UpgradeType type, int id, ValueType valueType)
    {
        PlayerPrefs.SetInt("upgrade_lv_" + id, 7);
        PlayerPrefs.SetFloat("upgrade_stat_" + type, 123f);
        PlayerPrefs.SetInt("upgrade_stat_type_" + type, (int)valueType);
        int events = 0;
        stats.StatsChanged += () => events++;

        Assert.That(stats.GetStat(type), Is.Zero);
        Assert.That(stats.GetFlatStat(type), Is.Zero);
        Assert.That(stats.GetPercentStat(type), Is.Zero);
        Assert.That(stats.ApplyToBase(type, 4f), Is.EqualTo(4f));
        stats.ApplyUpgrade(type, 0f, ValueType.Value); // A stale UI/script must not erase it.
        stats.ApplyUpgrade(type, 999f, ValueType.Percent);

        Assert.That(events, Is.Zero);
        Assert.That(PlayerPrefs.GetInt("upgrade_lv_" + id), Is.EqualTo(7));
        Assert.That(PlayerPrefs.GetFloat("upgrade_stat_" + type), Is.EqualTo(123f));
        Assert.That(PlayerPrefs.GetInt("upgrade_stat_type_" + type), Is.EqualTo((int)valueType));
    }

    [TestCase(UpgradeStatManager.UpgradeType.ATT_SPEED)]
    [TestCase(UpgradeStatManager.UpgradeType.PROJECTILE_SPEED)]
    public void EquipmentRuntimeBonusesStillContributeAndCanBeRemoved(UpgradeStatManager.UpgradeType type)
    {
        PlayerPrefs.SetFloat("upgrade_stat_" + type, 999f);
        PlayerPrefs.SetInt("upgrade_stat_type_" + type, (int)ValueType.Percent);
        stats.SetRuntimeModifier("equipment_PercentFixture", type, 25f, ValueType.Percent);
        stats.SetRuntimeModifier("equipment_FlatFixture", type, 2f, ValueType.Value);
        Assert.That(stats.GetPercentStat(type), Is.EqualTo(25f));
        Assert.That(stats.GetFlatStat(type), Is.EqualTo(2f));
        Assert.That(stats.ApplyToBase(type, 4f), Is.EqualTo(7f));
        stats.ClearRuntimeModifier("equipment_PercentFixture");
        stats.ClearRuntimeModifier("equipment_FlatFixture");
        Assert.That(stats.ApplyToBase(type, 4f), Is.EqualTo(4f));
        Assert.That(PlayerPrefs.GetFloat("upgrade_stat_" + type), Is.EqualTo(999f));
    }

    [TestCase(3)]
    [TestCase(4)]
    public void RetiredCardsHideAndRejectDirectPurchasesWithoutCurrencyOrOwnershipChanges(int id)
    {
        PlayerPrefs.SetInt("upgrade_lv_" + id, 7);
        PlayerPrefs.SetInt("coin", 12345);
        PlayerPrefs.SetInt("jewel", 678);
        var card = Make("Retained retired card").AddComponent<UpgradeUI>();
        typeof(UpgradeUI).GetField("upgradeId", Private).SetValue(card, id);
        card.gameObject.SetActive(true);
        // Ordinary MonoBehaviours do not receive OnEnable in an EditMode test.
        typeof(UpgradeUI).GetMethod("OnEnable", Private).Invoke(card, null);
        Assert.That(card.gameObject.activeSelf, Is.False);
        Assert.That(card.UpgradeId, Is.EqualTo(id));
        Assert.That(card.TryBuy(), Is.False);
        Assert.That(PlayerPrefs.GetInt("upgrade_lv_" + id), Is.EqualTo(7));
        Assert.That(PlayerPrefs.GetInt("coin"), Is.EqualTo(12345));
        Assert.That(PlayerPrefs.GetInt("jewel"), Is.EqualTo(678));
    }

    [Test]
    public void ReorderingCardsDoesNotChangeSerializedUpgradeIdentity()
    {
        var parent = Make("Reordered upgrade container");
        var card = Make("Boss damage remains ID five").AddComponent<UpgradeUI>();
        card.transform.SetParent(parent.transform, false);
        typeof(UpgradeUI).GetField("upgradeId", Private).SetValue(card, 5);
        typeof(UpgradeUI).GetMethod("OnValidate", Private).Invoke(card, null);
        typeof(UpgradeUI).GetMethod("Awake", Private).Invoke(card, null);
        Assert.That(card.transform.GetSiblingIndex(), Is.Zero);
        Assert.That(card.UpgradeId, Is.EqualTo(5));
    }

    [Test]
    public void LegacySnapshotRetainsBothPurchaseLevelsAndRawStats()
    {
        var keys = GameProgressStore.Keys();
        var entries = new List<ProgressEntry>();
        foreach (var pair in new[] { (id: 3, type: "ATT_SPEED"), (id: 4, type: "PROJECTILE_SPEED") })
        {
            Assert.That(keys["upgrade_lv_" + pair.id], Is.EqualTo("int"));
            entries.Add(new ProgressEntry { key = "upgrade_lv_" + pair.id, kind = "int", value = "7" });
            entries.Add(new ProgressEntry { key = "upgrade_stat_" + pair.type, kind = "float", value = "35" });
            entries.Add(new ProgressEntry { key = "upgrade_stat_type_" + pair.type, kind = "int", value = "1" });
        }
        var original = new GameProgressSnapshot { playerId = "retired-mode-upgrades-fixture", entries = entries.ToArray() };
        Assert.That(GameProgressSnapshot.TryDecode(original.Encode(), original.playerId, keys, out var restored, out var error), Is.True, error);
        Assert.That(restored.Fingerprint, Is.EqualTo(original.Fingerprint));
        Assert.That(restored.Int("upgrade_lv_3"), Is.EqualTo(7));
        Assert.That(restored.Int("upgrade_lv_4"), Is.EqualTo(7));
    }
}
#endif
