using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using UnityEngine.UI;
using IndianOceanAssets.ShooterSurvival.Analytics;

namespace IndianOceanAssets.ShooterSurvival
{
    public class CanvasScript : MonoBehaviour
    {
        public enum Platform
        {
            Mobile, PC
        }

        public Platform platform;

        [Space]

        public GameObject buttons;
        public GameObject pauseMenuUI;
        public GameObject settingsMenuUI;
        public Slider sensitivitySlider;
        public Slider volumeSlider;
        public GameObject gameOverUI;
        public GameObject youWinUI;
        public GameObject playerScoreUI;

        public GameObject scoreParent;
        public GameObject pauseButton;
        public GameObject bottom;
        public RectTransform startAreaImg;
        [SerializeField] private TextMeshProUGUI attackDebugText;
        [SerializeField] private PlayerStatusHud playerStatusHud;
        [SerializeField] private TextMeshProUGUI damagePopupPrefab;

        private PlayerScript playerScript;
        public static bool isGameOver = false;
        private TextMeshProUGUI playerScoreText;
        private Animator scorePopAnimator;
        private int previousScore = 0;
        private FTUE_script ftue_Script;
        private float activeRunSeconds;
        private int runStartingCoins;
        private string rewardRoundId;
        private bool progressRewardGranted;
        private bool progressRewardInFlight;
        private bool pendingVictory;
        private float nextVictoryRetry;
        private int progressRewardCoins;
        private static bool reloadInputSuppressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetReloadInput() => reloadInputSuppressed = false;

        private IEnumerator ReleaseReloadInput()
        {
            int generation = AcquireInputRelease();
            reloadInputHolders++;
            try
            {
                // A fast second click must not activate a different button in the new lobby.
                yield return new WaitForSecondsRealtime(.3f);
                while (generation == inputReleaseGeneration && (Input.GetMouseButton(0) || Input.touchCount > 0))
                    yield return null;
            }
            finally
            {
                if (generation == inputReleaseGeneration && reloadInputHolders > 0 && --reloadInputHolders == 0)
                    reloadInputSuppressed = false;
                ReleaseInput(generation);
            }
            if (generation != inputReleaseGeneration) yield break;
            playerScript?.ResetStartGesture();
        }

        private CanvasGroup inputReleaseGroup;
        private bool inputReleaseWasInteractable;
        private int inputReleaseHolders;
        private int inputReleaseGeneration;
        private int reloadInputHolders;

        private int AcquireInputRelease()
        {
            if (inputReleaseHolders == 0 || inputReleaseGroup == null)
            {
                // A removed target cancels only reload work already accepted by this canvas.
                if (reloadInputHolders > 0) reloadInputSuppressed = false;
                reloadInputHolders = 0;
                inputReleaseGeneration++;
                inputReleaseHolders = 0;
                inputReleaseGroup = GetComponent<CanvasGroup>();
                if (inputReleaseGroup == null) inputReleaseGroup = gameObject.AddComponent<CanvasGroup>();
                inputReleaseWasInteractable = inputReleaseGroup.interactable;
            }
            inputReleaseHolders++;
            inputReleaseGroup.interactable = false;
            return inputReleaseGeneration;
        }

        private void ReleaseInput(int generation)
        {
            if (generation != inputReleaseGeneration || inputReleaseHolders == 0) return;
            if (--inputReleaseHolders == 0) RestoreReleasedInput();
        }

        private void RestoreReleasedInput()
        {
            if (inputReleaseGroup != null) inputReleaseGroup.interactable = inputReleaseWasInteractable;
            // Retain a newly created neutral group: deferred Destroy could remove it during another return.
            inputReleaseGroup = null;
            inputReleaseHolders = 0;
        }

        private void OnDisable()
        {
            // Disabled objects can stop coroutines before their finally block executes.
            if (reloadInputHolders > 0) reloadInputSuppressed = false;
            reloadInputHolders = 0;
            inputReleaseGeneration++;
            RestoreReleasedInput();
        }



        private void Start()
        {
            // The lobby also owns a flush observer after gameplay scenes are replaced.
            if(GetComponent<AccountProgressPause>()==null)gameObject.AddComponent<AccountProgressPause>();
            // Apply settings to UI sliders and player

            if (platform == Platform.PC)
                GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            else
            {
                var scaler=GetComponent<CanvasScaler>();
                scaler.referenceResolution = new Vector2(1080, 1920);
                scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            }

            playerScript = FindFirstObjectByType<PlayerScript>();
            UpgradeStatManager.S?.SyncFromPurchasedLevels();
            playerScript?.ConfigureCanvasScript(this);
            CoastalPracticeTutorial.Install(this);
            playerScoreText = playerScoreUI.GetComponent<TextMeshProUGUI>();
            MaterText.Set(playerScoreText, "0");
            DamagePopupFX.Prewarm(damagePopupPrefab);
            scorePopAnimator = playerScoreUI.GetComponent<Animator>();
            FullUIHudPresentation.CounterAndPause(playerScoreText, pauseButton);
            attackDebugText ??= FindAttackDebugText();
            ResolvePlayerStatusHud();
            FullUIHudTopBar.Attach(this, playerStatusHud, playerScoreText);

            if (playerStatusHud != null && playerScript != null)
            {
                playerStatusHud.SetHealth(playerScript.currentHealth, playerScript.MaxHealth);
                playerStatusHud.SetAttack(playerScript.currentDamage);
            }

            TimeManager.timeFactor = 0;
            TimeManager.isGameRunning = false;
            isGameOver = false;
            SetAttackDebugVisible(false);

            LoadAndApplySettings();

            if (TimeManager.Instance.isForwardMarchScene == false) ftue_Script = FindFirstObjectByType<FTUE_script>();
            if (reloadInputSuppressed) StartCoroutine(ReleaseReloadInput());
            speedToggle = GameSpeedToggle.Create(this);
            weaponModeToggle = WeaponModeToggle.Create(this, playerScript);
            HoldoutDirectionPad.Create(this, playerScript);
            BossHealthHud.Create(this, playerScript);
            ChapterProgressHud.Create(this);
            DifficultyHud.Create(this);
            rowGate = EnemyRowGate.Ensure(this);
            OptionalReplayUI.Create(this);
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.SceneReady();
            ModeUpgradeCards.Ensure(this);
            MaxHealthDamageUpgradeCard.Ensure(this);
            CriticalUpgradeCards.Ensure(this);
            CampaignRunContinuation.SceneReady(this);
            AccountLobbyUI.Create(this);
            LobbyNoticeUI.Create(this);
            EndlessRun.SceneReady(this);
            ControllerMenuNavigation.Install(this);
        }

        private GameSpeedToggle speedToggle;
        private WeaponModeToggle weaponModeToggle;
        private EnemyRowGate rowGate;

        private void Update()
        {
            // X1/X2 only applies to live gameplay; lobby, menus and transitions run at normal speed.
            GameSpeed.SetRunning(TimeManager.isGameRunning && !isGameOver);
            // While the overlay replaces this scene asynchronously, the old scene must not
            // re-detect the dead player and run the defeat sequence (sound/analytics) again.
            // Both controls belong to the same visible gameplay context. A stale running flag must never expose them over the lobby.
            bool showRunControls = TimeManager.isGameRunning && !isGameOver && TimeManager.timeFactor > 0f &&
                pauseButton != null && pauseButton.activeInHierarchy && !LoadingOverlay.IsLoading && !OpeningStoryUI.IsBlockingGameplay &&
                (startAreaImg == null || !startAreaImg.gameObject.activeInHierarchy) &&
                (pauseMenuUI == null || !pauseMenuUI.activeInHierarchy) && (settingsMenuUI == null || !settingsMenuUI.activeInHierarchy);
            // Use elapsed real play time, independent of X1/X2. Menus, boss title
            // holds and OS background time do not consume either timer.
            if (showRunControls && Time.timeScale > 0f && !interruptedWhileAway && playerScript != null)
                playerScript.WeaponMode.AdvanceSwitchClock(Time.unscaledDeltaTime);
            if (weaponModeToggle != null && weaponModeToggle.gameObject.activeSelf != showRunControls) weaponModeToggle.gameObject.SetActive(showRunControls);
            if (speedToggle != null && speedToggle.gameObject.activeSelf != showRunControls) speedToggle.gameObject.SetActive(showRunControls);
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.ObserveContext(Time.unscaledDeltaTime,
                TimeManager.isGameRunning && !isGameOver && TimeManager.timeFactor > 0f && Time.timeScale > 0f &&
                !LoadingOverlay.IsLoading && !OpeningStoryUI.IsBlockingGameplay &&
                (pauseMenuUI == null || !pauseMenuUI.activeInHierarchy) &&
                (settingsMenuUI == null || !settingsMenuUI.activeInHierarchy));
            AccountProgressRuntime.ObserveContext(Time.unscaledDeltaTime,
                TimeManager.isGameRunning && !isGameOver && TimeManager.timeFactor > 0f && Time.timeScale > 0f &&
                !LoadingOverlay.IsLoading && !OpeningStoryUI.IsBlockingGameplay &&
                (pauseMenuUI == null || !pauseMenuUI.activeInHierarchy) &&
                (settingsMenuUI == null || !settingsMenuUI.activeInHierarchy));
            if (LoadingOverlay.IsLoading) return;
            if(pendingVictory&&Time.unscaledTime>=nextVictoryRetry)
            {
                nextVictoryRetry=Time.unscaledTime+1;
                YouWin();
            }
            if (TimeManager.isGameRunning) activeRunSeconds += Time.deltaTime * Mathf.Max(0f, TimeManager.timeFactor);
            if (playerScript.currentHealth == 0 && !isGameOver && !ReplayPracticeSession.HandleDeath())
                StartCoroutine(GameOverSequence(3f));

            UpdateScore();
        }

        public void PlayerPressedStartButton()
        {
            if(pendingVictory || LoadingOverlay.ReleasingSceneAssets)return;
            if (AccountLobbyUI.Blocking || LobbyNoticeUI.Blocking || DeviceCheatSession.BlocksRunStart || CampaignRunContinuation.BlocksStart) return;
            if (OptionalReplayUI.For(gameObject.scene)?.BlocksCampaignInput == true) return;
            if (reloadInputSuppressed) return;
            if (Account.PlayAccountService.Instance?.BlocksGameplay == true) return;
            if (settingsMenuUI != null && settingsMenuUI.activeInHierarchy || pauseMenuUI != null && pauseMenuUI.activeInHierarchy) return;
            if (OpeningStoryUI.IsBlockingGameplay || (Ads.RewardedAdsService.Instance?.BlockingConsentForm == true || Ads.RewardedAdsService.Instance?.Showing == true) || FindFirstObjectByType<CosmeticShopUI>() != null || TimeManager.isGameRunning || isGameOver) return;
            CampaignRunContinuation.BeginRun(this);
            activeRunSeconds = 0f;
            rowGate?.ResetGate();
            rewardRoundId = System.Guid.NewGuid().ToString("N");
            progressRewardGranted = false; progressRewardCoins = 0;
            gameOverUI?.GetComponent<DefeatPresentation>()?.InvalidateOffer();
            runStartingCoins = MoneyScript.S != null ? MoneyScript.S.Coin : 0;
            EquipmentRunEffects.Apply(CosmeticService.Current, UpgradeStatManager.S);
            Debug.Log("??뽰삂!?");

            bool usesSceneFallback = GameManager.S == null;
            if (GameManager.S != null)
                GameManager.S.OnTapToPlay();
            else
            {
                NoryangjinTurnSpot.ResetAllForNewRun();
                EnemyEventController.ResetAllForNewRun();
                EnemyEventActivationSpot.ResetAllForNewRun();
                TimeManager.timeFactor = 1;
                TimeManager.isGameRunning = true;
            }

            SetTapPromptVisible(false);
            // Horizontal-start input bypasses the legacy Start button's UI events.
            if (pauseButton != null) pauseButton.SetActive(true);

            if (ftue_Script != null && !EndlessRun.Active) StartCoroutine(ftue_Script.ShowDisplay(0, 3));

            if (playerScript != null)
            {
                playerScript.ResetState();
                playerScript.LogWeaponDamageDebug("GameStart");
                SetAttackDebugVisible(true);
                UpdateAttackDebugText(playerScript.currentDamage);

                if (usesSceneFallback)
                {
                    NoryangjinUpgradeExtraHelpSpawner extraHelpSpawner =
                        FindFirstObjectByType<NoryangjinUpgradeExtraHelpSpawner>();
                    extraHelpSpawner?.ApplyUpgradeExtraHelps(playerScript);
                }
            }

            GameplayAnalytics.BeginRun(playerScript);
            FindFirstObjectByType<ChapterProgression>()?.BeginRun();
            var replayChapter = FindFirstObjectByType<ChapterProgression>();
            if (playerScript != null)
            {
                ReplayRunRecords.Ensure(playerScript).Begin(playerScript, replayChapter != null ? replayChapter.chapter : 1);
                playerScript.GetComponent<HelperSupportRoles>()?.BeginRun();
            }
            OptionalReplayUI.For(gameObject.scene)?.BeginRun();
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.BeginRun(playerScript, rewardRoundId, replayChapter != null ? replayChapter.chapter : 1);
            AccountProgressRuntime.BeginRun(playerScript, rewardRoundId, replayChapter != null ? replayChapter.chapter : 1);
            ProfilePlayRuntime.Started(playerScript,rewardRoundId);
            var activeChapter = FindFirstObjectByType<ChapterProgression>();
            if (activeChapter != null && !ReplayFeaturePolicy.SuppressCampaignWrites) { PlayerPrefs.SetInt("chapter_last_played", Mathf.Clamp(activeChapter.chapter, 1, 5)); PlayerPrefs.Save(); }
        }

        // Essential proposal 5: leaving the app mid-run opens the settings/pause panel instead of
        // letting the run continue or restart. On return the panel stays open (the player closes it
        // to resume) and touches that were held while switching back are ignored.
        private bool interruptedWhileAway;
        readonly ApplicationInterruptionState applicationInterruption = new ApplicationInterruptionState();
        private void OnApplicationPause(bool paused) => HandleInterruption(applicationInterruption.SetPaused(paused));
        private void OnApplicationFocus(bool focused) => HandleInterruption(applicationInterruption.SetFocused(focused));

        private void HandleInterruption(bool away)
        {
            if (Application.isEditor) return; // editor focus changes are not app switches
            if (away)
            {
                if (interruptedWhileAway) return;
                interruptedWhileAway = true;
                if (ShouldPauseForInterruption(TimeManager.isGameRunning, isGameOver,
                        settingsMenuUI != null && settingsMenuUI.activeInHierarchy,
                        pauseMenuUI != null && pauseMenuUI.activeInHierarchy))
                    PauseGame();
                CampaignRunContinuation.Suspend(this);
                return;
            }
            if (!interruptedWhileAway) return;
            interruptedWhileAway = false;
            if (isActiveAndEnabled) StartCoroutine(ReleaseInputAfterReturn());
        }

        public static bool ShouldPauseForInterruption(bool running, bool gameOver, bool settingsOpen, bool pauseOpen)
            => running && !gameOver && !settingsOpen && !pauseOpen;

        private IEnumerator ReleaseInputAfterReturn()
        {
            int generation = AcquireInputRelease();
            try
            {
                yield return new WaitForSecondsRealtime(.25f);
                while (generation == inputReleaseGeneration && (Input.GetMouseButton(0) || Input.touchCount > 0))
                    yield return null;
            }
            finally { ReleaseInput(generation); }
            if (generation == inputReleaseGeneration) playerScript?.ResetStartGesture();
        }

        public bool IsStartAreaActive()
        {
            if (settingsMenuUI != null && settingsMenuUI.activeInHierarchy || pauseMenuUI != null && pauseMenuUI.activeInHierarchy) return false;
            return startAreaImg != null && startAreaImg.gameObject.activeInHierarchy;
        }

        public bool IsPointerOverStartArea(Vector2 screenPosition)
        {
            if (!IsStartAreaActive())
                return false;

            return RectTransformUtility.RectangleContainsScreenPoint(startAreaImg, screenPosition, null);
        }

        public void SetTapPromptVisible(bool visible)
        {
            if (startAreaImg != null)
                startAreaImg.gameObject.SetActive(visible);

            if (buttons == null)
                return;

            buttons.SetActive(visible);
        }

        public void ChangeGameMode()
        {
            if (ReplayFeaturePolicy.SuppressCampaignWrites || OptionalReplayUI.For(gameObject.scene)?.BlocksCampaignInput == true) return;
            GameplayAnalytics.EndRun(
                GameplayAnalytics.OutcomeAbandoned,
                playerScript);
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.CancelRun();
            AccountProgressRuntime.CancelRun();

            if (TimeManager.Instance.isForwardMarchScene)
                SceneManager.LoadScene("Forward March Mode");
            else
                SceneManager.LoadScene("Base Defend Mode");
        }

        public void ResetSettings()
        {
            SettingsManager.Instance.ResetSettings();
            LoadAndApplySettings();
        }

        // Kept for old serialized UI events; sensitivity is no longer user-adjustable.
        public void ChangeSensitivity()
        {
            if (playerScript != null) playerScript.moveSensitivity = SettingsManager.DefaultMoveSensitivity;
        }

        public void ChangeVolume()
        {
            // Old serialized slider events no longer change the binary sound setting.
            SettingsManager.Instance.ApplyAudioSettings();
        }

        private void LoadAndApplySettings()
        {
            // Update sliders and apply values to game
            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(SettingsManager.Instance.soundVolume);

            playerScript.moveSensitivity = SettingsManager.DefaultMoveSensitivity;
            SettingsManager.Instance.ApplyAudioSettings();
        }

        private IEnumerator GameOverSequence(float delay)
        {
            if (EndlessRun.HandleDeath()) yield break;
            GameOver();
            // Let the shark's death/fall read before covering it with results.
            yield return new WaitForSecondsRealtime(.9f);
            if (gameOverUI != null) gameOverUI.SetActive(true);

            var presentation = gameOverUI != null ? gameOverUI.GetComponent<DefeatPresentation>() : null;
            if (presentation != null) yield return new WaitUntil(() => presentation.ContinueRequested);
            else yield return new WaitForSecondsRealtime(delay);

            if (gameOverUI != null) gameOverUI.SetActive(false);
            isGameOver = false;

            if (GameManager.S != null)
                GameManager.S.ResetAfterGameOver();
            else
                LoadingOverlay.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void GameOver()
        {
            if (EndlessRun.HandleDeath()) return;
            CampaignRunContinuation.EndRun();
            string replayRecords = playerScript != null ? playerScript.GetComponent<ReplayRunRecords>()?.Finish(false) : "";
            GameAudioService.Play(GameSound.Defeat);
            GrantProgressReward();
            GameplayAnalytics.EndRun(
                GameplayAnalytics.OutcomeDeath,
                playerScript);
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.CompleteRun(playerScript, rewardRoundId, false, false);
            AccountProgressRuntime.CompleteRun(playerScript, rewardRoundId, false, false);
            scoreParent.SetActive(false);
            pauseButton.SetActive(false);
            SetAttackDebugVisible(false);
            isGameOver = true;
            gameOverUI.GetComponent<DefeatPresentation>()?.SetDamageCause(playerScript);
            gameOverUI.GetComponent<DefeatPresentation>()?.SetResult(activeRunSeconds, Mathf.Max(0, (MoneyScript.S != null ? MoneyScript.S.Coin : 0) - runStartingCoins), rewardRoundId, progressRewardCoins, replayRecords);
            gameOverUI.SetActive(false);
            TimeManager.timeFactor = 0;
            TimeManager.isGameRunning = false;
        }

        public void YouWin()
        {
            if (isGameOver || playerScript != null && playerScript.currentHealth <= 0f) return;
            if (EndlessRun.HandleWin()) return;
            if (ReplayPracticeSession.HandleWin()) return;
            GrantProgressReward();
            var clear=FindFirstObjectByType<ChapterProgression>();
            if(clear!=null&&!clear.CompleteChapter())
            {
                pendingVictory=true;nextVictoryRetry=Time.unscaledTime+1;
                if(pauseButton!=null)pauseButton.SetActive(false);
                TimeManager.isGameRunning=false;TimeManager.timeFactor=0;
                if(clear.clearRewardText!=null)MaterText.Set(clear.clearRewardText,"진행을 저장하는 중입니다...");
                return;
            }
            pendingVictory=false;
            CampaignRunContinuation.EndRun();
            GameAudioService.Play(GameSound.Victory);

            GameplayAnalytics.EndRun(
                GameplayAnalytics.OutcomeWin,
                playerScript);
            scoreParent.SetActive(false);
            pauseButton.SetActive(false);
            SetAttackDebugVisible(false);

            isGameOver = true;
            TimeManager.isGameRunning = false;
            TimeManager.timeFactor = 0;

            var progression = FindFirstObjectByType<ChapterProgression>();
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.CompleteRun(playerScript, rewardRoundId, true, progression != null && progression.Completed);
            AccountProgressRuntime.CompleteRun(playerScript, rewardRoundId, true, progression != null && progression.Completed);
            // Intermediate exits lead directly into the next place; save the victory
            // pose for the final offering instead of dancing in a road entrance.
            if (playerScript != null && (progression == null || string.IsNullOrEmpty(progression.EffectiveNextScene))) playerScript.PlayWinDance();
            if (playerScript != null) playerScript.GetComponent<ReplayRunRecords>()?.Finish(true);
            void ContinueAfterRecord()
            {
                if (this == null) return;
                if (progression == null || !progression.TryAdvanceAutomatically())
                {
                    if (playerScript != null) playerScript.PlayWinDance();
                    StartCoroutine(ShowWinScreenAfterDelay());
                }
            }
            // Keep personal records, but do not interrupt the chapter movie with a second result modal.
            ContinueAfterRecord();
        }

        private IEnumerator ShowWinScreenAfterDelay()
        {
            yield return new WaitForSecondsRealtime(2);
            var progression = FindFirstObjectByType<ChapterProgression>();
            if (progression != null) yield return progression.PresentEnding();
            ShowWinScreen();
            yield return ChapterReviewRequest.AfterClear(progression != null && progression.Completed);
        }

        public void RecordReadyPracticeStart()=>ProfilePlayRuntime.Started(playerScript,rewardRoundId,true);

        public void ResumeAccountProgress()
        {
            var progression = GetComponent<ChapterProgression>();
            AccountProgressRuntime.BeginRun(playerScript, rewardRoundId, progression != null ? progression.chapter : 1);
        }

        public bool CommitCampaignClear(CampaignStage stage,out int jewels)
        {
            jewels = 0;
            if (!CampaignClearRewards.TryResolve(stage, gameObject.scene.name, out int first, out int repeat)) return false;
            return AccountProgressRuntime.CompleteCampaignRun(playerScript, rewardRoundId, stage, first, repeat, out jewels);
        }

        private void GrantProgressReward()
        {
            if (ReplayFeaturePolicy.SuppressCampaignWrites) return;
            if (progressRewardGranted || progressRewardInFlight || string.IsNullOrEmpty(rewardRoundId) || MoneyScript.S == null) return;
            if (!EnvironmentVariableTables.TryGetFloat("progressCoinPerCheckpoint_" + ChapterSceneKey.Resolve(gameObject.scene.name), out var rate)) return;
            float interval = EnvironmentVariableTables.TryGetFloat("progressRewardInterval", out var configuredInterval) ? configuredInterval : 15;
            int maximum = EnvironmentVariableTables.TryGetFloat("progressRewardMaximum", out var configuredMaximum) ? Mathf.Clamp(Mathf.FloorToInt(configuredMaximum), 0, 1000) : 20;
            int earned = RunProgressReward.Calculate(activeRunSeconds, interval, Mathf.Clamp(Mathf.FloorToInt(rate), 0, 10000), maximum);
            int pending = Mathf.Min(earned, int.MaxValue - MoneyScript.S.Coin);
            progressRewardInFlight = true;
            try
            {
                if (pending > 0 && !MoneyScript.S.TryGetCoin(pending)) return;
                progressRewardCoins = pending;
                progressRewardGranted = true;
            }
            finally { progressRewardInFlight = false; }
        }

        private void ShowWinScreen()
        {
            FullUIVictoryPresentation.Victory(this);
            youWinUI.SetActive(true);
        }

        private void UpdateScore()
        {
            int currentScore = playerScript.playerScore;

            if (currentScore != previousScore)
            {
                MaterText.Set(playerScoreText, currentScore.ToString());
                if (scorePopAnimator != null && scorePopAnimator.runtimeAnimatorController != null && scorePopAnimator.isActiveAndEnabled)
                    scorePopAnimator.SetTrigger("ScoreInc");
                previousScore = currentScore;
            }
        }

        public void ResumeGame()
        {
            if (ReplayFeaturePolicy.Practice || OptionalReplayUI.For(gameObject.scene)?.BlocksCampaignInput == true) return;
            if (isGameOver || !CampaignRunContinuation.PrepareResume()) return;
            GameAudioService.Play(GameSound.Resume);
            pauseMenuUI.SetActive(false);
            settingsMenuUI.SetActive(false);
            TimeManager.timeFactor = 1;
            TimeManager.isGameRunning = true;
            playerScript?.SetSharkLocomotion(!playerScript.IsStationaryCombat);
            SetAttackDebugVisible(true);
            scoreParent.SetActive(!HasPlayerStatusHud);
            pauseButton.SetActive(true);
        }

        // Only explicit in-run Back / the settings lobby action use confirmation.
        // PauseGame remains the interruption/controller-loss owner.
        public void RequestLobbyReturn() => HarborLobbyReturnPrompt.Request(this);

        public void PauseGame()
        {
            if (ReplayFeaturePolicy.Practice)
            {
                TimeManager.isGameRunning = false; TimeManager.timeFactor = 0;
                OptionalReplayUI.For(gameObject.scene)?.ShowPracticeExit(); return;
            }
            if (OptionalReplayUI.For(gameObject.scene)?.BlocksCampaignInput == true) return;
            var harbor = settingsMenuUI != null ? settingsMenuUI.GetComponent<HarborSettingsPanel>() : null;
            if (harbor != null && !isGameOver) { harbor.Open(true); return; }
            if (!isGameOver)
            {
                GameAudioService.Play(GameSound.Pause);
                scoreParent.SetActive(false);
                pauseButton.SetActive(false);
                settingsMenuUI.SetActive(false);
                pauseMenuUI.SetActive(true);
                TimeManager.timeFactor = 0;
                TimeManager.isGameRunning = false;
            }
        }

        public void UpdateAttackDebugText(float currentDamage)
        {
            PlayerStatusHud hud = ResolvePlayerStatusHud();
            if (hud != null && hud.IsConfigured)
            {
                hud.SetAttack(currentDamage);
                return;
            }

            attackDebugText ??= FindAttackDebugText();
            if (attackDebugText == null)
                return;

            MaterText.SetFormat(attackDebugText, "ATT : {0}", string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0}", System.Math.Round(currentDamage, System.MidpointRounding.AwayFromZero)));
        }

        public void UpdatePlayerHealthStatus(float currentHealth, float maxHealth)
        {
            PlayerStatusHud hud = ResolvePlayerStatusHud();
            if (hud != null && hud.IsConfigured)
                hud.SetHealth(currentHealth, maxHealth);
        }

        public void ConfigurePlayerStatusHud(PlayerStatusHud hud, PlayerScript player = null)
        {
            playerStatusHud = hud;
            if (player != null)
            {
                playerScript = player;
                player.ConfigureCanvasScript(this);
            }

            SetAttackDebugVisible(false);
        }

        public bool HasPlayerStatusHud => ResolvePlayerStatusHud()?.IsConfigured == true;

        private void SetAttackDebugVisible(bool visible)
        {
            attackDebugText ??= FindAttackDebugText();
            PlayerStatusHud hud = ResolvePlayerStatusHud();

            if (hud != null && hud.IsConfigured)
            {
                hud.gameObject.SetActive(visible);
                playerScript?.SetPlayerChildCanvasVisible(false);
                if (attackDebugText != null)
                    attackDebugText.gameObject.SetActive(false);
                return;
            }

            if (attackDebugText != null)
                attackDebugText.gameObject.SetActive(visible);
        }

        private PlayerStatusHud ResolvePlayerStatusHud()
        {
            if (playerStatusHud == null)
                playerStatusHud = GetComponentInChildren<PlayerStatusHud>(true);

            return playerStatusHud;
        }

        private TextMeshProUGUI FindAttackDebugText()
        {
            var texts = GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var text in texts)
            {
                if (text != null && text.gameObject.name == "ATT")
                    return text;
            }

            return null;
        }

        public TextMeshProUGUI DamagePopupPrefab => damagePopupPrefab;

        public void LoadGame()
        {
            if (EndlessRun.Active) { EndlessRun.ReturnToLobby(); return; }
            if (ReplayFeaturePolicy.Practice) { ReplayPracticeSession.Return(); return; }
            if (OptionalReplayUI.For(gameObject.scene)?.BlocksCampaignInput == true) return;
            if (reloadInputSuppressed) return;
            CampaignRunContinuation.EndRun();
            reloadInputSuppressed = true;
            GameplayAnalytics.EndRun(
                GameplayAnalytics.OutcomeAbandoned,
                playerScript);
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.CancelRun();
            AccountProgressRuntime.CancelRun();

            Scene activeScene = SceneManager.GetActiveScene();
            TimeManager.timeFactor = 0;
            TimeManager.isGameRunning = false;
            isGameOver = false;
            LoadingOverlay.LoadScene(activeScene.name);
        }

        public void QuitGame()
        {
            CampaignRunContinuation.EndRun();
            GameplayAnalytics.EndRun(
                GameplayAnalytics.OutcomeAbandoned,
                playerScript);
            IndianOceanAssets.ShooterSurvival.LevelUp.LevelUpRuntime.CancelRun();
            AccountProgressRuntime.CancelRun();
            GameplayAnalytics.Flush();
            Application.Quit();
        }

        public void SettingsMenu()
        {
            if (ReplayFeaturePolicy.Practice)
            {
                TimeManager.isGameRunning = false; TimeManager.timeFactor = 0;
                OptionalReplayUI.For(gameObject.scene)?.ShowPracticeExit(); return;
            }
            if (OptionalReplayUI.For(gameObject.scene)?.BlocksCampaignInput == true) return;
            var harbor = settingsMenuUI != null ? settingsMenuUI.GetComponent<HarborSettingsPanel>() : null;
            if (harbor != null) { harbor.Open(TimeManager.isGameRunning); return; }
            settingsMenuUI.SetActive(true);
            pauseMenuUI.SetActive(false);
        }
    }
}

