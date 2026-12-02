using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using IndianOceanAssets.ShooterSurvival.Analytics;

namespace IndianOceanAssets.ShooterSurvival
{
    // One local suspended campaign run. The permanent save is never rewound.
    public sealed class CampaignRunContinuation : MonoBehaviour
    {
        static CampaignRunContinuation instance;
        static RunSceneState.Document pending;
        static readonly HashSet<string> Chapters = new(StringComparer.Ordinal)
        { "Noryangjin_MapTool_Mode_SR18_Revamp", "HighWay", "RestStop", "Jamsil", "ShoeTower" };
        RunSceneState world;
        CanvasScript owner;
        string runId, forcedSpawnId;
        bool runOpen, busy, allowRestoreStart, unsupportedSpawn;
        float pausedScaled = float.NaN, pausedUnscaled;
        public static bool Restoring { get; private set; }
        public static bool HasPending => pending != null;
        public static bool BlocksStart => !EndlessRun.Active && HasPending && !(instance != null && instance.allowRestoreStart);
#if UNITY_EDITOR
        public static bool ValidationIsolation { get; set; }
        public static string ValidationPath { get; set; }
#else
        public static bool ValidationIsolation => false;
#endif
        static string FilePath
        {
            get
            {
#if UNITY_EDITOR
                if (ValidationIsolation) return ValidationPath ?? throw new InvalidOperationException("Validation checkpoint path was not set.");
#endif
                return Path.Combine(Application.persistentDataPath, "suspended-campaign-v1.json");
            }
        }
        internal static string OwnerFingerprint() => Account.GameProgressSnapshot.Hash(
            PlayerPrefs.GetString("play_account_owner", "") + "|" +
            Account.GameProgressStore.Capture(PlayerPrefs.GetString("play_account_owner", "")).Fingerprint);
        static string BuildIdentity => Application.isEditor ? "checkpoint-validation-v1" : Application.buildGUID;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            instance = null; pending = null; Restoring = false;
#if UNITY_EDITOR
            ValidationIsolation = UnityEditor.SessionState.GetBool("ContinuationValidation", false);
            ValidationPath = UnityEditor.SessionState.GetString("ContinuationValidationPath", "");
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadPending()
        {
            if (Application.isEditor && !ValidationIsolation) return;
            if (!RunCheckpointStore.TryLoad(FilePath, BuildIdentity, out string json)) return;
            try
            {
                var document = JsonUtility.FromJson<RunSceneState.Document>(json);
                if (document == null || !Chapters.Contains(document.scene) || string.IsNullOrEmpty(document.runId) ||
                    document.parts == null || document.actors == null || document.spawns == null || document.statics == null) return;
                pending = document;
            }
            catch (ArgumentException) { Debug.LogWarning("Suspended run is incomplete; the permanent save is unchanged."); }
        }
        static CampaignRunContinuation Ensure()
        {
            if (instance != null) return instance;
            instance = new GameObject("Suspended campaign run").AddComponent<CampaignRunContinuation>();
            DontDestroyOnLoad(instance.gameObject);
            return instance;
        }
        public static void SceneReady(CanvasScript canvas)
        {
            if (EndlessRun.Active) return;
            if (pending == null || Application.isEditor && !ValidationIsolation) return;
            var host = Ensure();
            if (!host.busy) host.StartCoroutine(host.RestoreRoutine(canvas));
        }
        public static void BeginRun(CanvasScript canvas)
        {
            if (Application.isEditor && !ValidationIsolation) return;
            if (DeviceCheatSession.Isolated || ReplayFeaturePolicy.Kind != ReplayFeaturePolicy.RunKind.Campaign ||
                ReplayFeaturePolicy.ReturningFromPractice || ReplayFeaturePolicy.BonusOpen) return;
            var host = Ensure();
            if (!Restoring) { RunCheckpointStore.Invalidate(FilePath); pending = null; }
            host.owner = canvas;
            host.runId = Restoring ? pending.runId : Guid.NewGuid().ToString("N");
            host.world = new RunSceneState(canvas.gameObject.scene);
            host.runOpen = true; host.unsupportedSpawn = false;
            host.pausedScaled = float.NaN;
        }
        public static void Suspend(CanvasScript canvas)
        {
            if (instance == null || !instance.runOpen || instance.owner != canvas || Restoring ||
                (ReplayFeaturePolicy.SuppressCampaignWrites && !ValidationIsolation) || CanvasScript.isGameOver || LoadingOverlay.IsLoading) return;
            var player = FindFirstObjectByType<PlayerScript>();
            var chapter = canvas.GetComponent<ChapterProgression>();
            if (player == null || player.currentHealth <= 0 || chapter == null || chapter.Completed || chapter.IsAdvancing) return;
            // The existing interruption handler pauses before this call.
            if (TimeManager.isGameRunning) throw new InvalidOperationException("Suspend requires paused gameplay.");
            try
            {
                if (instance.unsupportedSpawn) throw new InvalidOperationException("An unregistered run spawn prevents a complete checkpoint.");
                if (float.IsNaN(instance.pausedScaled)) { instance.pausedScaled = Time.time; instance.pausedUnscaled = Time.unscaledTime; }
                GameplayAnalytics.SaveCheckpoint();
                var state = instance.world.Capture(instance.runId);
                RunCheckpointStore.Save(FilePath, BuildIdentity, JsonUtility.ToJson(state));
                Debug.Log("Campaign suspended: " + state.scene + ", actors=" + state.actors.Count);
            }
            catch (Exception error)
            {
                // Never replace the permanent save or leave an older replayable run.
                RunCheckpointStore.Invalidate(FilePath);
                Debug.LogWarning("Campaign suspension could not be saved: " + error.GetType().Name + ": " + error.Message);
            }
        }
        public static bool PrepareResume()
        {
            if (EndlessRun.Active) return true;
            if (Application.isEditor && !ValidationIsolation) return true;
            if (Restoring || HasPending) return false;
            try
            {
                RunCheckpointStore.Invalidate(FilePath);
                if (instance != null && instance.owner != null && !float.IsNaN(instance.pausedScaled))
                {
                    RunContinuationClocks.Rebase(instance.pausedScaled, instance.pausedUnscaled, instance.owner.gameObject.scene);
                    instance.pausedScaled = float.NaN;
                }
                return true;
            }
            catch (IOException) { Debug.LogWarning("The suspended run could not be invalidated; play remains paused."); return false; }
            catch (UnauthorizedAccessException) { Debug.LogWarning("The suspended run could not be invalidated; play remains paused."); return false; }
        }
        public static void EndRun()
        {
            if (EndlessRun.Active) return;
            if (Application.isEditor && !ValidationIsolation) return;
            if (Restoring) return;
            if (instance != null) { instance.runOpen = false; instance.world = null; instance.owner = null; }
            pending = null;
            RunCheckpointStore.Invalidate(FilePath);
        }
#if UNITY_EDITOR
        public static void ReloadForValidation()
        {
            if (!ValidationIsolation || !Application.isPlaying) throw new InvalidOperationException("Isolated Play Mode validation required.");
            LoadPending();
            if (pending == null) throw new InvalidOperationException("Validation checkpoint was not readable.");
            if (instance != null) { instance.runOpen = false; instance.world = null; instance.owner = null; }
            LoadingOverlay.LoadScene(pending.scene);
        }
#endif
        public static void TrackSpawn(GameObject value, string kind, Component source, int variant = 0, int slot = 0)
        {
            if (instance == null || !instance.runOpen || instance.world == null || DeviceCheatSession.Isolated) return;
            try { instance.world.TrackSpawn(value, kind, source, variant, slot, instance.forcedSpawnId); }
            catch (Exception error)
            {
                instance.unsupportedSpawn = true;
                Debug.LogWarning("Run spawn could not be registered (" + kind + "): " + error.Message);
            }
        }
        internal static void RetireHighwayRevisionRoot(GameObject value, HighwayChapter2Controller source)
        {
            if (instance != null && instance.runOpen && !DeviceCheatSession.Isolated)
                instance.world?.RetireHighwayRevisionRoot(value, source);
        }

        public static void TrackPrefab(GameObject value, Component source, GameObject prefab)
        {
            if (instance == null || !instance.runOpen || instance.world == null || DeviceCheatSession.Isolated) return;
            try
            {
                string reference = RunPrefabReference.Find(source, prefab);
                if (reference == null) throw new InvalidOperationException("Prefab is outside its gameplay owner.");
                instance.world.TrackSpawn(value, "prefab", source, 0, 0, instance.forcedSpawnId, reference);
            }
            catch (Exception error)
            {
                instance.unsupportedSpawn = true;
                Debug.LogWarning("Run prefab could not be registered: " + error.Message);
            }
        }
        IEnumerator RestoreRoutine(CanvasScript canvas)
        {
            busy = true;
            var document = pending;
            // Finish existing account/consent decisions before binding a local run.
            // Their normal callbacks must remain enabled while we wait.
            while (Account.PlayAccountService.Instance?.BlocksGameplay == true ||
                Ads.RewardedAdsService.Instance?.BlockingConsentForm == true || Ads.RewardedAdsService.Instance?.Showing == true)
                yield return null;
            if (document.ownerFingerprint != OwnerFingerprint())
            {
                pending = null; busy = false; RunCheckpointStore.Invalidate(FilePath);
                Debug.LogWarning("Suspended run no longer matches the current permanent save.");
                yield break;
            }
            Restoring = true;
            if (canvas.gameObject.scene.name != document.scene)
            {
                yield return LoadingOverlay.LoadSceneRoutine(document.scene);
                yield return null;
                canvas = FindFirstObjectByType<CanvasScript>();
            }
            yield return null; yield return null;
            Exception failure = null;
            try
            {
                if (canvas == null || canvas.gameObject.scene.name != document.scene) throw new InvalidOperationException("Suspended chapter did not load.");
                OpeningStoryUI.Instance?.Skip();
                allowRestoreStart = true;
                try { canvas.PlayerPressedStartButton(); }
                finally { allowRestoreStart = false; }
                if (world == null || owner != canvas) throw new InvalidOperationException("Suspended run initialization was blocked.");
                TimeManager.isGameRunning = false; TimeManager.timeFactor = 0;
            }
            catch (Exception error) { failure = error; }
            // Newly-created helpers finish their normal Start while gameplay stays paused.
            if (failure == null) yield return null;
            if (failure == null)
            {
                try
                {
                    world.RefreshComponents();
                    RecreateSpawns(document);
                    world.PrepareForRestore(document);
                }
                catch (Exception error) { failure = error; }
            }
            if (failure == null) yield return null;
            if (failure == null)
            {
                try
                {
                    world.RefreshComponents();
                    world.RemoveUnsavedSpawns(document);
                    world.Restore(document);
                    RunContinuationClocks.Rebase(document.scaledTime, document.unscaledTime, canvas.gameObject.scene);
                    var player = FindFirstObjectByType<PlayerScript>();
                    if (player == null || player.currentHealth <= 0 || float.IsNaN(player.currentHealth) || float.IsInfinity(player.currentHealth))
                        throw new InvalidOperationException("Invalid suspended player health.");
                    foreach (var enemy in FindObjectsByType<EnemyScript_space>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (enemy.gameObject.scene == canvas.gameObject.scene) enemy.ResumeAfterContinuation();
                    HighwayChapter2Controller.For(player)?.RebindNormalBonusPads();
                    HighwayChapter2Controller.For(player)?.RestoreTrafficMembership();
                    player.ResetStartGesture(); player.UpdateHealth(); player.WeaponMode.NotifyRestored();
                    GameSpeed.SetUserScale(document.userSpeed); GameSpeed.SetSectionScale(document.sectionSpeed);
                    GameSpeed.SetEventScale(document.eventSpeed);
                    GameplayAnalytics.ResumeSuspendedRun(player);
                    foreach (var wave in FindObjectsByType<NoryangjinWaveEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (wave.gameObject.scene == canvas.gameObject.scene) wave.ResumeAfterContinuation();
                    pausedScaled = Time.time; pausedUnscaled = Time.unscaledTime;
                    pending = null; Restoring = false;
                    canvas.ResumeAccountProgress();
                    canvas.PauseGame();
                    Debug.Log("Campaign restored paused: " + document.scene);
                }
                catch (Exception error) { failure = error; }
            }
            if (failure != null)
            {
                Debug.LogWarning("Campaign restore failed safely: " + failure.GetType().Name + ": " + failure.Message);
                runOpen = false; world = null; pending = null;
                RunCheckpointStore.Invalidate(FilePath);
                TimeManager.isGameRunning = false; TimeManager.timeFactor = 0;
                // A partially restored world must never become playable or award currency.
                yield return LoadingOverlay.LoadSceneRoutine(document.scene);
                Restoring = false;
            }
            busy = false;
        }
        void RecreateSpawns(RunSceneState.Document document)
        {
            var rushOwners = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spawn in document.spawns.Where(x => x.kind == "rush"))
                if (rushOwners.Add(spawn.owner))
                {
                    var source = world.Resolve(spawn.owner) as NoryangjinRushEvent;
                    if (source == null) throw new InvalidOperationException("Missing suspended crowd source.");
                    source.RecreateForContinuation();
                }
            foreach (var spawn in document.spawns.Where(x => x.kind != "rush"))
            {
                if (world.Resolve(spawn.id) is GameObject existing && existing != null) continue;
                forcedSpawnId = spawn.id;
                try
                {
                    switch (spawn.kind)
                    {
                        case "highway-revision":
                            var highway = world.Resolve(spawn.owner) as HighwayChapter2Controller;
                            if (highway == null || highway.Revision == null)
                                throw new InvalidOperationException("Missing suspended highway revision.");
                            highway.Revision.RegisterCheckpointRoot();
                            break;
                        case "coin": CoinPickup.Spawn(spawn.position - Vector3.up * 1.1f, spawn.variant); break;
                        case "altar":
                            var enemy = world.Resolve(spawn.owner) as EnemyScript_space;
                            if (enemy == null) throw new InvalidOperationException("Missing suspended reward owner.");
                            enemy.RecreateAltarForContinuation(); break;
                        case "helper":
                            var player = world.Resolve(spawn.owner) as PlayerScript;
                            var spawner = FindFirstObjectByType<NoryangjinUpgradeExtraHelpSpawner>();
                            if (player == null || spawner == null || spawner.SpawnBonus((HelpType)spawn.variant, player) == null)
                                throw new InvalidOperationException("Missing suspended helper source.");
                            break;
                        case "log":
                            var truck = world.Resolve(spawn.owner) as LogTruckSpill;
                            if (truck == null) throw new InvalidOperationException("Missing suspended log truck.");
                            truck.RecreateLogForContinuation(spawn.variant); break;
                        case "cone":
                            var coneOwner = world.Resolve(spawn.owner) as RestStopEnemyBehavior;
                            if (coneOwner == null) throw new InvalidOperationException("Missing suspended cone owner.");
                            coneOwner.RecreateConeForContinuation(spawn.position, spawn.variant); break;
                        case "prefab":
                            var source = world.Resolve(spawn.owner) as Component;
                            var template = RunPrefabReference.Resolve(source, spawn.prefab);
                            if (template == null) throw new InvalidOperationException("Missing suspended prefab source.");
                            var clone = Instantiate(template, spawn.position, Quaternion.identity);
                            TrackPrefab(clone, source, template);
                            break;
                        default: throw new InvalidOperationException("Unsupported suspended spawn.");
                    }
                }
                finally { forcedSpawnId = null; }
                if (world.Resolve(spawn.id) == null) throw new InvalidOperationException("Suspended spawn did not initialize.");
            }
        }
    }
}
