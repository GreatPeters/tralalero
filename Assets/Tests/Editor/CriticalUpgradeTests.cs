#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using IndianOceanAssets.ShooterSurvival;
using IndianOceanAssets.ShooterSurvival.Account;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public sealed class CriticalUpgradeTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    sealed class Memory : IAccountWalletStore
    {
        public AccountWallet value = new() { coins = 99999, gems = 17 };
        public bool fail;
        public AccountWallet Read() => AccountWallet.Copy(value);
        public void Write(AccountWallet next)
        {
            if (fail) throw new IOException("Controlled critical upgrade save failure");
            value = AccountWallet.Copy(next);
        }
    }

    [TestCase(14, UpgradeStatManager.UpgradeType.CRITICAL_CHANCE)]
    [TestCase(15, UpgradeStatManager.UpgradeType.CRITICAL_DAMAGE)]
    public void FiftyLevelsUseOnePercentagePointAndTheExistingCoinCurve(int id, UpgradeStatManager.UpgradeType type)
    {
        Assert.That(UpgradeTables.MaxLevel(id), Is.EqualTo(50));
        Assert.That(UpgradeTables.TryGet(id, 0, out _), Is.False);
        Assert.That(UpgradeTables.TryGet(id, 51, out _), Is.False);
        int total = 0;
        for (int level = 1; level <= 50; level++)
        {
            var row = UpgradeTables.Get(id, level);
            Assert.That(row.type, Is.EqualTo(type));
            Assert.That(row.valueType, Is.EqualTo(ValueType.Percent));
            Assert.That(row.amount, Is.EqualTo(level));
            Assert.That(row.priceType, Is.EqualTo(PriceType.Coin));
            Assert.That(row.price, Is.EqualTo(((54 + 24 * (level - 1)) * 13 + 5) / 10));
            total += row.price;
        }
        Assert.That(total, Is.EqualTo(41730));
        Assert.That(UpgradeTables.Get(1, 49).price, Is.EqualTo(6991));
        Assert.That(UpgradeTables.Get(13, 30).price, Is.EqualTo(1550)); // Authored jewel price.
    }

    [TestCase(14)] [TestCase(15)]
    public void PurchaseReloadsEachLevelAndRejectsStaleOrOverCapRequests(int id)
    {
        var store = new Memory();
        var ledger = new AccountLedger(store, MasterCatalog.Current);
        for (int level = 1; level <= 50; level++)
        {
            int before = ledger.Current.coins;
            Assert.That(ledger.PurchaseUpgrade(id, level - 1), Is.True);
            Assert.That(ledger.Current.coins, Is.EqualTo(before - UpgradeTables.Get(id, level).price));
            int after = ledger.Current.coins;
            Assert.That(ledger.PurchaseUpgrade(id, level - 1), Is.False);
            Assert.That(ledger.Current.coins, Is.EqualTo(after), "Repeated purchase must not spend again");
            ledger = new AccountLedger(store, MasterCatalog.Current);
            Assert.That(ledger.Current.PurchasedLevel("upgrade_lv_" + id), Is.EqualTo(level));
            Assert.That(ledger.Current.gems, Is.EqualTo(17));
        }
        Assert.That(ledger.Current.coins, Is.EqualTo(58269));
        Assert.That(ledger.PurchaseUpgrade(id, 50), Is.False);
        Assert.That(ledger.Current.coins, Is.EqualTo(58269));
        Assert.That(ledger.Current.PurchasedLevel("upgrade_lv_" + id), Is.EqualTo(50));
    }

    [TestCase(14)] [TestCase(15)]
    public void InsufficientCoinsAndFailedSavePreserveBothWalletAndLevel(int id)
    {
        var store = new Memory(); store.value.coins = 69;
        var ledger = new AccountLedger(store, MasterCatalog.Current);
        Assert.That(ledger.PurchaseUpgrade(id, 0), Is.False);
        Assert.That(ledger.Current.coins, Is.EqualTo(69));
        Assert.That(ledger.Current.PurchasedLevel("upgrade_lv_" + id), Is.Zero);
        store.value.coins = 70; store.fail = true;
        ledger = new AccountLedger(store, MasterCatalog.Current);
        Assert.That(ledger.PurchaseUpgrade(id, 0), Is.False);
        Assert.That(ledger.Current.coins, Is.EqualTo(70));
        Assert.That(ledger.Current.PurchasedLevel("upgrade_lv_" + id), Is.Zero);
        Assert.That(store.value.coins, Is.EqualTo(70));
        Assert.That(store.value.PurchasedLevel("upgrade_lv_" + id), Is.Zero);
        Assert.That(ledger.Current.gems, Is.EqualTo(17));
    }

    [Test]
    public void ExistingWalletAndEnumIdentitiesStayCompatible()
    {
        var old = new AccountWallet { purchaseLevels = new[] { new AccountPurchaseLevel { key = "upgrade_lv_13", level = 17 } } };
        var restored = JsonUtility.FromJson<AccountWallet>(JsonUtility.ToJson(old));
        Assert.That(restored.PurchasedLevel("upgrade_lv_13"), Is.EqualTo(17));
        Assert.That(restored.PurchasedLevel("upgrade_lv_14"), Is.Zero);
        Assert.That(restored.PurchasedLevel("upgrade_lv_15"), Is.Zero);
        Assert.That((int)UpgradeStatManager.UpgradeType.MAX_HEALTH_DAMAGE, Is.EqualTo(12));
        Assert.That((int)UpgradeStatManager.UpgradeType.CRITICAL_CHANCE, Is.EqualTo(13));
        Assert.That((int)UpgradeStatManager.UpgradeType.CRITICAL_DAMAGE, Is.EqualTo(14));
        var keys = GameProgressStore.Keys();
        Assert.That(keys["upgrade_lv_14"], Is.EqualTo("int"));
        Assert.That(keys["upgrade_lv_15"], Is.EqualTo("int"));
        Assert.That(keys["upgrade_stat_CRITICAL_CHANCE"], Is.EqualTo("float"));
        Assert.That(keys["upgrade_stat_CRITICAL_DAMAGE"], Is.EqualTo("float"));
    }

    [TestCase("Noryangjin_MapTool_Mode_SR18_Revamp")] [TestCase("HighWay")]
    [TestCase("RestStop")] [TestCase("Jamsil")] [TestCase("ShoeTower")]
    public void BothRuntimeCardsExistOnceAndDisplayBaseFirstAndMaximumValues(string chapter)
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/ShooterSurvival/Scenes/Tools/" + chapter + ".unity");
        try
        {
            var canvas = scene.GetRootGameObjects().Single(g => g.name == "Canvas").GetComponent<CanvasScript>();
            ModeUpgradeCards.Ensure(canvas); MaxHealthDamageUpgradeCard.Ensure(canvas);
            var window = canvas.transform.Find("UI/Upgrade2");
            var priorOrder = window.GetComponentsInChildren<UpgradeUI>(true)
                .Select(c => c.UpgradeId).Where(id => id != 13 && id != 14 && id != 15).ToArray();
            CriticalUpgradeCards.Ensure(canvas);
            var firstOrder = window.GetComponentsInChildren<UpgradeUI>(true).Select(c => c.UpgradeId).ToArray();
            Assert.That(firstOrder.Skip(firstOrder.Length - 6), Is.EqualTo(new[] { 14, 15, 17, 18, 19, 13 }));
            Assert.That(firstOrder.Where(id => id != 13 && id != 14 && id != 15), Is.EqualTo(priorOrder),
                "All other upgrades retain their relative order");
            CriticalUpgradeCards.Ensure(canvas);
            var cards = window.GetComponentsInChildren<UpgradeUI>(true);
            cards.Single(c => c.UpgradeId == 13).transform.parent.GetComponent<EquipmentCardGrid>()?.RefreshLayout();
            Assert.That(window.GetComponentsInChildren<UpgradeUI>(true).Select(c => c.UpgradeId), Is.EqualTo(firstOrder),
                "Repeated bootstrap and grid refresh preserve the requested order");
            foreach (int id in new[] { 14, 15 })
            {
                var card = cards.Single(c => c.UpgradeId == id);
                Assert.That(card.GetComponentInChildren<Image>(), Is.Not.Null);
                var icon = (Image)typeof(UpgradeUI).GetField("iconImage", Private).GetValue(card);
                Assert.That(icon.sprite, Is.Not.Null);
                Assert.That(icon.sprite, Is.SameAs(CriticalUpgradeCards.Icon(id)));
                var name = (TMP_Text)typeof(UpgradeUI).GetField("nameText", Private).GetValue(card);
                var binding = name.GetComponent<MaterTextBinding>();
                Assert.That(binding, Is.Not.Null);
                Assert.That(new UnityEditor.SerializedObject(binding).FindProperty("textId").stringValue,
                    Is.EqualTo(id == 14 ? "upgrade.critical_chance.name" : "upgrade.critical_damage.name"));
                foreach (int level in new[] { 0, 1, 49, 50 })
                {
                    typeof(UpgradeUI).GetField("level", Private).SetValue(card, level);
                    typeof(UpgradeUI).GetMethod("Refresh", Private).Invoke(card, null);
                    string current = ((TMP_Text)typeof(UpgradeUI).GetField("currentValueText", Private).GetValue(card)).text;
                    string next = ((TMP_Text)typeof(UpgradeUI).GetField("nextValueText", Private).GetValue(card)).text;
                    Assert.That(current, Is.EqualTo(id == 14 ? level + "%" : "+" + (50 + level) + "%"));
                    Assert.That(next, Is.EqualTo(level == 50 ? "MAX" : id == 14 ? (level + 1) + "%" : "+" + (51 + level) + "%"));
                    var buy = (Button)typeof(UpgradeUI).GetField("buyButton", Private).GetValue(card);
                    if (level == 50) Assert.That(buy.interactable, Is.False);
                }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}
#endif
