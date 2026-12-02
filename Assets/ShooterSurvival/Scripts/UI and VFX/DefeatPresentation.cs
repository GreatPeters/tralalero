using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IndianOceanAssets.ShooterSurvival.Ads;

public sealed class DefeatPresentation : MonoBehaviour
{
    public TMP_Text resultText;
    public Button rewardedButton, continueButton;
    public Button closeButton;
    public TMP_Text rewardedText, adStatusText;
    public TMP_Text causeText, adviceText, buildText;
    // Retain rendered values only, so a locale change cannot reset an ad offer or reward.
    private bool hasDamage, hasResult, highwayContact, highwayWildlife;
    private IndianOceanAssets.ShooterSurvival.PlayerDamageCause lastCause;
    private float lastDamage, lastAttack, lastMaxHealth, resultSeconds;
    private int resultCoins, resultProgressCoins;
    private string resultReplayRecords;
    // Read-only presentation data; the original result/reward owner remains authoritative.
    internal bool HasDisplayResult => hasResult;
    internal bool HasDisplayDamage => hasDamage;
    internal float DisplaySeconds => resultSeconds;
    internal int DisplayCoins => resultCoins;
    internal float DisplayAttack => lastAttack;
    internal float DisplayMaxHealth => lastMaxHealth;
    internal string DisplayResultNotes
    {
        get
        {
            string notes = resultProgressCoins > 0 ? Copy("ui2.defeat.progress", "진행 보상 {0} 포함", resultProgressCoins.ToString("N0")) : "";
            if (!string.IsNullOrEmpty(resultReplayRecords))
                notes += (notes.Length == 0 ? "" : "\n") + MaterText.Localize(resultReplayRecords);
            return notes;
        }
    }
    private static string Copy(string id, string fallback, params object[] values)
        => MaterText.Get(id, string.Format(System.Globalization.CultureInfo.CurrentCulture, fallback, values), values);

    public void SetDamageCause(IndianOceanAssets.ShooterSurvival.PlayerScript player)
    {
        if (player == null) return;
        hasDamage = true;
        lastCause = player.LastDamageCause;
        lastDamage = player.LastDamageAmount;
        lastAttack = player.ResolvedAttackDamage;
        lastMaxHealth = player.MaxHealth;
        highwayContact = lastCause == IndianOceanAssets.ShooterSurvival.PlayerDamageCause.EnemyContact && player.gameObject.scene.name == "HighWay";
        highwayWildlife = lastCause == IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Wildlife && player.gameObject.scene.name == "HighWay";
        RefreshDamageCopy();
    }
    private void RefreshCopy()
    {
        MaterText.SetUserText(transform.Find("Panel/Title")?.GetComponent<TMP_Text>(), Copy("ui2.defeat.title", "다시 도전할까요?"));
        MaterText.SetUserText(continueButton != null ? continueButton.GetComponentInChildren<TMP_Text>(true) : null, Copy("event.retry", "다시 도전"));
        RefreshDamageCopy();
        RefreshResultCopy();
        RefreshAdCopy();
    }
    private void RefreshDamageCopy()
    {
        if (!hasDamage) return;
        string causeKey = lastCause switch
        {
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.None or IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Other => "HealthLoss",
            _ => lastCause.ToString()
        };
        string label = Copy("ui2.defeat.cause." + causeKey, IndianOceanAssets.ShooterSurvival.PlayerDamageCauseText.Label(lastCause));
        MaterText.SetUserText(causeText, Copy("ui2.defeat.last_damage", "마지막 피해  {0}\n<color=#B73034>-{1} HP</color>", label, lastDamage.ToString("0")));
        string adviceKey = lastCause switch
        {
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.EnemyContact => highwayContact ? "HighwayContact" : "EnemyContact",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Crate or IndianOceanAssets.ShooterSurvival.PlayerDamageCause.GuardShot or IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Cannon or IndianOceanAssets.ShooterSurvival.PlayerDamageCause.EnemyProjectile => "Projectile",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Traffic or IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Roadblock => "Traffic",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Hole or IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Pole => "Path",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.TollGate => "TollGate",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Paddle => "Paddle",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Wildlife => highwayWildlife ? "HighwayWildlife" : "Wildlife",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.WaterJet => "WaterJet",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Wave => "Wave",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.WetFloor => "WetFloor",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.FallingObject => "FallingObject",
            IndianOceanAssets.ShooterSurvival.PlayerDamageCause.Seagull => "Seagull",
            _ => "Default"
        };
        string fallback = highwayContact ? "전투 통로에서는 한쪽 적을 먼저 처치하세요.\n접촉 시 남은 적 체력만큼 피해를 받습니다."
            : highwayWildlife ? "고라니가 뛰어든 쪽 바깥 차로를 피하세요" : IndianOceanAssets.ShooterSurvival.PlayerDamageCauseText.Advice(lastCause);
        MaterText.SetUserText(adviceText, Copy("ui2.defeat.advice." + adviceKey, fallback));
        MaterText.SetUserText(buildText, Copy("ui2.defeat.build", "이번 판  공격력 {0} · 최대 체력 {1}", lastAttack.ToString("0"), lastMaxHealth.ToString("0")));
        FullUIDefeatPresentation.RefreshStatistics(this);
    }
    private void RefreshResultCopy()
    {
        if (!hasResult) return;
        string summary = Copy("ui2.defeat.summary", "생존 {0}초\n획득 코인 {1}", resultSeconds.ToString("0"), resultCoins.ToString("N0"));
        if (resultProgressCoins > 0) summary += "\n" + Copy("ui2.defeat.progress", "진행 보상 {0} 포함", resultProgressCoins.ToString("N0"));
        if (!string.IsNullOrEmpty(resultReplayRecords)) summary += "\n" + MaterText.Localize(resultReplayRecords);
        MaterText.SetUserText(resultText, summary);
        FullUIDefeatPresentation.RefreshStatistics(this);
    }
    private void RefreshAdCopy()
    {
        MaterText.SetUserText(rewardedText, AlreadyRewarded || offer.Claimed
            ? Copy("ui2.defeat.reward_received", "보상 받음")
            : Copy("ui2.defeat.watch_ad", "광고 보고 +{0} 코인", offer.Coins.ToString("N0")));
        if (adStatusText != null)
        {
            if (offer.Claimed || AlreadyRewarded) MaterText.SetUserText(adStatusText, Copy("ui2.defeat.coins_added", "코인이 추가되었습니다"));
            else if (ads != null) MaterText.Set(adStatusText, ads.Status);
            else MaterText.SetUserText(adStatusText, Copy("ads_loading_status", "광고 준비 중"));
        }
    }
    private readonly RewardedCoinOffer offer = new();
    private RewardedAdsService ads;
    private const string LastRewardKey = "ads_last_reward_round";
    public bool ContinueRequested { get; private set; }
    private void OnEnable()
    {
        CasualPopupPresentation.Defeat(this);
        MaterText.Changed += RefreshCopy;
        RefreshCopy();
        if (ReplayFeaturePolicy.SuppressCampaignWrites) return;
        ContinueRequested = false;
        ads = RewardedAdsService.Instance;
        if (ads != null) { ads.Changed += RefreshAd; ads.Prepare(); }
        RefreshAd();
    }
    private void OnDisable() { MaterText.Changed -= RefreshCopy; if (ads != null) ads.Changed -= RefreshAd; }
    public void SetResult(float seconds, int coins, string roundId = null, int progressCoins = 0, string replayRecords = null)
    {
        hasResult = true; resultSeconds = seconds; resultCoins = coins;
        resultProgressCoins = progressCoins; resultReplayRecords = replayRecords;
        RefreshResultCopy();
        if (resultText != null)
        {
            resultText.enableAutoSizing = true;
            resultText.fontSizeMin = 20;
            resultText.fontSizeMax = Mathf.Max(20, resultText.fontSize);
        }
        var settings = RewardedAdsService.Instance?.Settings;
        offer.Reset(roundId, coins, settings != null ? settings.minimumBonusCoins : 20,
            settings != null ? settings.maximumBonusCoins : 500);
        RefreshAd();
    }
    public void WatchRewardedVideo()
    {
        if (ReplayFeaturePolicy.SuppressCampaignWrites) return;
        if (!isActiveAndEnabled || IndianOceanAssets.ShooterSurvival.TimeManager.isGameRunning) return;
        if (ads == null || !ads.Ready || AlreadyRewarded || !offer.TryBegin(out int attempt)) { ads?.Prepare(); RefreshAd(); return; }
        string roundId = offer.RoundId;var rewardWallet=AccountLocalStore.Ledger;if(rewardWallet==null)return;
        if (!ads.Show(() => {
            // Some providers deliver earned after closed, possibly after Continue reloads the scene.
            if (!ReferenceEquals(rewardWallet,AccountLocalStore.Ledger) || ReplayFeaturePolicy.SuppressNetwork || ReplayFeaturePolicy.SuppressCampaignWrites || MoneyScript.S == null || PlayerPrefs.GetString(LastRewardKey, "") == roundId || !offer.TryClaim(attempt,amount=>AccountLocalStore.Change(x=>x.CommitRewardedCoins(roundId,amount)), out int bonus)) return;
            PlayerPrefs.SetString(LastRewardKey, roundId);
            PlayerPrefs.Save();
            if (this != null) RefreshAd();
        }, () => { if (this != null) { offer.Finish(attempt); RefreshAd(); } })) offer.Finish(attempt);
        RefreshAd();
    }
    private bool AlreadyRewarded => !string.IsNullOrEmpty(offer.RoundId) && (PlayerPrefs.GetString(LastRewardKey, "") == offer.RoundId || AccountLocalStore.Ledger?.Current.deviceRewardedCoinRound==offer.RoundId);
    private void RefreshAd()
    {
        if (rewardedButton != null) rewardedButton.interactable = !ReplayFeaturePolicy.SuppressCampaignWrites && offer.Eligible && !AlreadyRewarded && !offer.Showing && ads != null && ads.Ready;
        if (continueButton != null) continueButton.interactable = !offer.Showing;
        if (closeButton != null) closeButton.interactable = !offer.Showing;
        RefreshAdCopy();
    }
    public void InvalidateOffer() => offer.Invalidate();
    public void ReturnToAltar() { if (!offer.Showing) ContinueRequested = true; }
}
