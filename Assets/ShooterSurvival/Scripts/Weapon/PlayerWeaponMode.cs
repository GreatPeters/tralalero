using System;
using UnityEngine;

namespace IndianOceanAssets.ShooterSurvival
{
    public enum WeaponFireMode { LongRange, RapidFire }

    // Per-player, run-only choice. No shared static mode or saved progression.
    public sealed class PlayerWeaponMode
    {
        private readonly WeaponModeTuning tuning;
        public const float BaseCooldownSeconds = 5f;
        public const float BaseBoostSeconds = 1f;
        public const float BaseBoostPercent = 20f;
        private float cooldownRemaining, cooldownTotal, boostRemaining, activeBoostPercent;

        public float CooldownRemaining => cooldownRemaining;
        public float CooldownFraction => cooldownTotal > 0 ? cooldownRemaining / cooldownTotal : 0f;
        public float BoostRemaining => boostRemaining;
        public float ActiveBoostPercent => boostRemaining > 0f ? activeBoostPercent : 0f;
        public static float CooldownReduction(UpgradeStatManager stats) =>
            Mathf.Clamp(stats != null ? stats.GetPercentStat(UpgradeStatManager.UpgradeType.WEAPON_SWITCH_COOLDOWN) : 0, 0, 50);
        public static float CooldownSeconds(float reductionPercent) => BaseCooldownSeconds * (1f - reductionPercent / 100f);
        public static float BoostDuration(UpgradeStatManager stats) => BaseBoostSeconds +
            Mathf.Clamp(stats != null ? stats.GetFlatStat(UpgradeStatManager.UpgradeType.WEAPON_SWITCH_DURATION) : 0, 0, 2f);
        public static float BoostPower(UpgradeStatManager stats) => BaseBoostPercent +
            Mathf.Clamp(stats != null ? stats.GetPercentStat(UpgradeStatManager.UpgradeType.WEAPON_SWITCH_POWER) : 0, 0, 80);

        public void AdvanceSwitchClock(float delta)
        {
            if (!(delta > 0) || float.IsInfinity(delta)) return;
            cooldownRemaining = Mathf.Max(0, cooldownRemaining - delta);
            boostRemaining = Mathf.Max(0, boostRemaining - delta);
        }
        public WeaponFireMode Mode { get; private set; } = WeaponFireMode.LongRange;
        public event Action Changed;

        public PlayerWeaponMode(WeaponModeTuning tuning = null)
        {
            this.tuning = tuning != null ? tuning : Resources.Load<WeaponModeTuning>("GameData/WeaponModeTuning");
        }

        public float FireRateMultiplier => (tuning != null
            ? tuning.FireRateMultiplier(Mode)
            : Mode == WeaponFireMode.RapidFire ? WeaponModeTuning.DefaultRapidFireRateMultiplier : 1f)
            * (Mode == WeaponFireMode.RapidFire ? PermanentScale(UpgradeStatManager.UpgradeType.RAPID_FIRE_RATE) : 1f);
        public float RangeMultiplier => (tuning != null
            ? tuning.RangeMultiplier(Mode)
            : Mode == WeaponFireMode.RapidFire ? WeaponModeTuning.DefaultRapidRangeMultiplier : 1f)
            * (Mode == WeaponFireMode.LongRange ? PermanentScale(UpgradeStatManager.UpgradeType.LONG_RANGE) : 1f);

        public float RapidRangeMultiplier => tuning != null
            ? tuning.RangeMultiplier(WeaponFireMode.RapidFire) : WeaponModeTuning.DefaultRapidRangeMultiplier;

        // The table stores the accumulated percentage, not a multiplicative chain.
        // The mode is read for each shot, so switching cannot leak the other upgrade.
        private static float PermanentScale(UpgradeStatManager.UpgradeType type)
            => 1f + Mathf.Clamp(UpgradeStatManager.S != null ? UpgradeStatManager.S.GetPercentStat(type) : 0f, 0f, UpgradeTables.WeaponModeUpgradeBonusCap) / 100f;

        internal void NotifyRestored() => Changed?.Invoke();

        // Keep the existing void entry point for input/QA callers. Only successful
        // manual changes start a timer; restoring a checkpoint doesn't count as a swap.
        public void Toggle() => TryToggle();

        public bool TryToggle()
        {
            if (cooldownRemaining > 0f) return false;
            var stats = UpgradeStatManager.S;
            cooldownRemaining = cooldownTotal = CooldownSeconds(CooldownReduction(stats));
            boostRemaining = BoostDuration(stats);
            activeBoostPercent = BoostPower(stats);
            Mode = Mode == WeaponFireMode.LongRange ? WeaponFireMode.RapidFire : WeaponFireMode.LongRange;
            Changed?.Invoke();
            return true;
        }

        public void Reset()
        {
            cooldownRemaining = cooldownTotal = boostRemaining = activeBoostPercent = 0f;
            if (Mode == WeaponFireMode.LongRange) return;
            Mode = WeaponFireMode.LongRange;
            Changed?.Invoke();
        }
    }

    // Normalized progress preserves the part of a firing interval already earned
    // when the mode or a wall bonus changes. It does not grant a shot on a toggle.
    public sealed class WeaponFireCooldown
    {
        private float progress = 1f;
        public float Progress => progress;
        public void Reset() => progress = 1f;

        public bool Advance(float deltaSeconds, float shotsPerSecond)
        {
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds < 0f ||
                float.IsNaN(shotsPerSecond) || float.IsInfinity(shotsPerSecond) || shotsPerSecond <= 0f)
                return false;
            progress += deltaSeconds * shotsPerSecond;
            if (progress < 1f) return false;
            // Preserve the fractional remainder without queuing a burst after a hitch.
            progress = Mathf.Repeat(progress, 1f);
            return true;
        }
    }
}
