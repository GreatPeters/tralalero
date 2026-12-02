using IndianOceanAssets.ShooterSurvival;
using IndianOceanAssets.ShooterSurvival.Account;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public sealed class WeaponSwitchUpgradeTests
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [TestCase("SwitchCooldown")]
    [TestCase("SwitchBoostDuration")]
    [TestCase("SwitchAttackBonus")]
    public void SwitchIconUsesTheAndroidSpriteBudget(string icon)
    {
        var sprite = Resources.Load<Sprite>("UI/WeaponSwitchUpgrades/" + icon);
        Assert.That(sprite, Is.Not.Null);
        var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));
        var android = importer.GetPlatformTextureSettings("Android");
        Assert.That(importer.mipmapEnabled, Is.False);
        Assert.That(android.overridden, Is.True);
        Assert.That(android.maxTextureSize, Is.EqualTo(256));
        Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_6x6));
        Assert.That(android.compressionQuality, Is.EqualTo(50));
    }

    [TestCase("ko-KR", "{0}초")]
    [TestCase("en-US", "{0}s")]
    [TestCase("ja", "{0}秒")]
    [TestCase("es", "{0} s")]
    public void WorkshopAndStatsKeepSwitchIdentitiesAcrossRefreshes(string language, string seconds)
    {
        var original = LocalizationSettings.SelectedLocale;
        var scene = EditorSceneManager.OpenPreviewScene("Assets/ShooterSurvival/Scenes/Tools/HighWay.unity");
        try
        {
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.Locales.Single(l => l.Identifier.Code == language);
            var canvas = scene.GetRootGameObjects().Single(go => go.name == "Canvas").GetComponent<CanvasScript>();
            ModeUpgradeCards.Ensure(canvas);
            ModeUpgradeCards.Ensure(canvas);
            var cards = canvas.transform.Find("UI/Upgrade2").GetComponentsInChildren<UpgradeUI>(true);
            var page = new GameObject("Stats detail test", typeof(RectTransform));
            page.transform.SetParent(canvas.transform, false);
            var stats = page.AddComponent<AccountLobbyUI>();
            typeof(AccountLobbyUI).GetField("statsPage", Private).SetValue(stats, page.GetComponent<RectTransform>());
            typeof(AccountLobbyUI).GetMethod("AddStatsDetails", Private).Invoke(stats, null);

            void CheckLabel(TMP_Text label, string id)
            {
                var binding = label.GetComponent<MaterTextBinding>();
                Assert.That(binding, Is.Not.Null, id);
                Assert.That(binding.enabled, Is.True, id);
                Assert.That(new SerializedObject(binding).FindProperty("textId").stringValue, Is.EqualTo(id));
                string expected = MaterText.Get(id);
                Assert.That(expected, Is.Not.Empty, id);
                Assert.That(label.text, Is.EqualTo(expected), id);
            }
            var ids = new[] { "upgrade.switch_cooldown", "upgrade.switch_duration", "upgrade.switch_power" };
            var icons = new[] { "SwitchCooldown", "SwitchBoostDuration", "SwitchAttackBonus" };
            string[] initial = { string.Format(seconds, 5), string.Format(seconds, 1), "+20%" };
            string[] first = { string.Format(seconds, "4.95"), string.Format(seconds, "1.05"), "+21%" };
            string[] max = { string.Format(seconds, "2.5"), string.Format(seconds, 3), "+100%" };
            for (int i = 0; i < ids.Length; i++)
            {
                var card = cards.Single(c => c.UpgradeId == 17 + i);
                var icon = Resources.Load<Sprite>("UI/WeaponSwitchUpgrades/" + icons[i]);
                Assert.That(icon, Is.Not.Null);
                Assert.That(card.transform.Find("Up/Icon").GetComponent<Image>().sprite, Is.SameAs(icon));
                Assert.That(page.transform.Find("Profile reference Stats Detail illustration " + (8 + i)).GetComponent<Image>().sprite, Is.SameAs(icon));
                CheckLabel(page.transform.Find("Detail label " + (8 + i)).GetComponent<TMP_Text>(), ids[i] + ".short");
                var cap = UpgradeTables.MaxLevel(card.UpgradeId);
                foreach (int level in new[] { 0, 1, cap })
                {
                    typeof(UpgradeUI).GetField("level", Private).SetValue(card, level);
                    typeof(UpgradeUI).GetMethod("Refresh", Private).Invoke(card, null);
                    typeof(FullUICommercePresentation).GetMethod("PermanentCard", BindingFlags.Static | BindingFlags.NonPublic)
                        .Invoke(null, new object[] { card });
                    CheckLabel(card.transform.Find("Up/Name").GetComponent<TMP_Text>(), ids[i] + ".name");
                    CheckLabel(card.transform.Find("Up/Effect").GetComponent<TMP_Text>(), ids[i] + ".effect");
                    var current = (TMP_Text)typeof(UpgradeUI).GetField("currentValueText", Private).GetValue(card);
                    var next = (TMP_Text)typeof(UpgradeUI).GetField("nextValueText", Private).GetValue(card);
                    Assert.That(current.text, Is.EqualTo(level == cap ? max[i] : level == 1 ? first[i] : initial[i]));
                    if (level == 0 || level == cap)
                        Assert.That(next.text, Is.EqualTo(level == cap ? "MAX" : first[i]));
                }
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            LocalizationSettings.SelectedLocale = original;
        }
    }

    [Test]
    public void NormalSwitchLocksBothDirectionsAndExpiresIndependently()
    {
        var previous = UpgradeStatManager.S;
        UpgradeStatManager.S = null;
        try
        {
            var mode = new PlayerWeaponMode();
            Assert.That(mode.TryToggle(), Is.True);
            Assert.That(mode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
            Assert.That(mode.CooldownRemaining, Is.EqualTo(5f));
            Assert.That(mode.ActiveBoostPercent, Is.EqualTo(20f));
            Assert.That(mode.TryToggle(), Is.False);
            mode.AdvanceSwitchClock(0f);
            Assert.That(mode.BoostRemaining, Is.EqualTo(1f));
            mode.AdvanceSwitchClock(1f);
            Assert.That(mode.ActiveBoostPercent, Is.Zero);
            Assert.That(mode.CooldownFraction, Is.EqualTo(.8f).Within(.001f));
            Assert.That(mode.TryToggle(), Is.False);
            mode.AdvanceSwitchClock(4f);
            Assert.That(mode.TryToggle(), Is.True);
            Assert.That(mode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
            mode.Reset();
            Assert.That(mode.ActiveBoostPercent, Is.Zero);
            Assert.That(mode.CooldownRemaining, Is.Zero);
        }
        finally { UpgradeStatManager.S = previous; }
    }

    [Test]
    public void MaxUpgradeCanRefreshButDoesNotStackStillActiveBoost()
    {
        var previous = UpgradeStatManager.S;
        UpgradeStatManager.S = null;
        var go = new GameObject("isolated weapon switch stats");
        try
        {
            var stats = go.AddComponent<UpgradeStatManager>();
            UpgradeStatManager.S = stats;
            stats.SetRuntimeModifier("testCooldown", UpgradeStatManager.UpgradeType.WEAPON_SWITCH_COOLDOWN, 50, ValueType.Percent);
            stats.SetRuntimeModifier("testDuration", UpgradeStatManager.UpgradeType.WEAPON_SWITCH_DURATION, 2f, ValueType.Value);
            stats.SetRuntimeModifier("testPower", UpgradeStatManager.UpgradeType.WEAPON_SWITCH_POWER, 80, ValueType.Percent);
            var mode = new PlayerWeaponMode();
            Assert.That(mode.TryToggle(), Is.True);
            Assert.That(mode.CooldownRemaining, Is.EqualTo(2.5f));
            Assert.That(mode.BoostRemaining, Is.EqualTo(3f));
            mode.AdvanceSwitchClock(2.5f);
            Assert.That(mode.BoostRemaining, Is.EqualTo(.5f));
            Assert.That(mode.TryToggle(), Is.True);
            Assert.That(mode.BoostRemaining, Is.EqualTo(3f));
            Assert.That(mode.ActiveBoostPercent, Is.EqualTo(100f));
        }
        finally
        {
            Object.DestroyImmediate(go);
            UpgradeStatManager.S = previous;
        }
    }

    [TestCase(17, 50, 1f, 50f, 3000, 250, 20)]
    [TestCase(18, 40, .05f, 2f, 3500, 300, 22)]
    [TestCase(19, 80, 1f, 80f, 4000, 350, 25)]
    public void ShopRowsHaveRealCostsAndCompleteCurves(int id, int last, float firstAmount, float lastAmount,
        int originalPrice, int linear, int quadratic)
    {
        Assert.That(UpgradeTables.MaxLevel(id), Is.EqualTo(last));
        Assert.That(UpgradeTables.Get(id, 1).amount, Is.EqualTo(firstAmount).Within(.0001f));
        for (int n = 0; n < last; n++)
            Assert.That(UpgradeTables.Get(id, n + 1).price,
                Is.EqualTo(decimal.Round((originalPrice + linear * n + quadratic * n * n) * .70m)), $"Level {n + 1}");
        Assert.That(UpgradeTables.Get(id, last).amount, Is.EqualTo(lastAmount).Within(.0001f));
        Assert.That(UpgradeTables.Get(id, last).priceType, Is.EqualTo(PriceType.Coin));
        Assert.That(UpgradeTables.TryGet(id, last + 1, out _), Is.False);
    }

    sealed class Memory : IAccountWalletStore
    {
        public AccountWallet Wallet;
        public AccountWallet Read() => AccountWallet.Copy(Wallet);
        public void Write(AccountWallet next) => Wallet = AccountWallet.Copy(next);
    }

    [TestCase(17, 2100)]
    [TestCase(18, 2450)]
    [TestCase(19, 2800)]
    public void NewPermanentUpgradePurchasesPersistAndDeductOnlyCoins(int id, int price)
    {
        var store = new Memory { Wallet = new AccountWallet { coins = 10000, gems = 9 } };
        var ledger = new AccountLedger(store, MasterCatalog.Current);
        Assert.That(ledger.PurchaseUpgrade(id, 0), Is.True);
        var reload = new AccountLedger(store, MasterCatalog.Current);
        Assert.That(reload.Current.PurchasedLevel("upgrade_lv_" + id), Is.EqualTo(1));
        Assert.That(reload.Current.coins, Is.EqualTo(10000 - price));
        Assert.That(reload.Current.gems, Is.EqualTo(9));
    }

    [Test] public void GeneralPercentsAreAdded_NotMultiplied()
    {
        Assert.That(WeaponScript.CombineAttack(100, 30 + 25 + 75, 20), Is.EqualTo(250));
        Assert.That(WeaponScript.CombineAttack(100, 30 + 25 + 75, 0), Is.EqualTo(230));
    }
}
