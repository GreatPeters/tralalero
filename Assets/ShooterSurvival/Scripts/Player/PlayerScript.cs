using UnityEngine.UI;
using UnityEngine;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine.Serialization;
namespace IndianOceanAssets.ShooterSurvival
{
    public class PlayerScript : MonoBehaviour
    {
        [Header("Character Defaults (Excel / Inspector)")]
        [Tooltip("켜면 MasterBalance.xlsx의 캐릭터 기본값이 인스펙터 값을 덮어씁니다. 엑셀에 없는 값은 아래 인스펙터 값을 사용합니다.")]
        [SerializeField] private bool useExcelCharacterDefaults = true;

        [Tooltip("기본 최대 체력. Excel key: playerDefaultHp")]
        [Min(0.01f)]
        [SerializeField] public float originalHealth = 100f;

        [Tooltip("기본 공격력. Excel key: playerDefaultAtt")]
        [Min(0f)]
        [SerializeField] private float defaultAttackDamage = 50f;

        [Tooltip("전진 모드 이동 속도. Excel key: playerSpeed 값1")]
        [Min(0f)]
        [FormerlySerializedAs("fwdMoveSpeed")]
        [FormerlySerializedAs("defaultInitialForwardMoveSpeed")]
        [SerializeField] private float defaultForwardMoveSpeed = 4f;

        [Tooltip("초당 발사 횟수. Excel key: playerDefaultFireRate")]
        [Min(0.01f)]
        [SerializeField] private float defaultFireRate = 1f;

        [Tooltip("한 번에 발사할 미사일 수. Excel key: playerDefaultMissileCount")]
        [Min(1)]
        [SerializeField] private int defaultProjectileCount = 1;

        [Tooltip("미사일 절대 이동 속도(unit/s). playerSpeed와 같은 단위지만 서로 연동되지 않습니다. Excel key: missileSpeed 값1 (기존 misspleSpeed도 지원)")]
        [Min(0.01f)]
        [SerializeField] private float defaultMissileSpeed = 16f;

        [Tooltip("미사일이 발사 후 유지되는 시간(초). Excel key: missileDuration 값1")]
        [Min(0.01f)]
        [SerializeField] private float defaultMissileDuration = 1f;

        [Header("Runtime")]
        [NonSerialized] public int playerScore;
        [NonSerialized] public float currentHealth;
        public PlayerDamageCause LastDamageCause { get; private set; }
        public float LastDamageAmount { get; private set; }
        public bool LastDamageWasFatal { get; private set; }
        [NonSerialized] public float originalDamage;
        [NonSerialized] public float currentDamage;
        [NonSerialized] public float moveSensitivity;               // Runtime value loaded from PlayerPrefs
        [Tooltip("less value more move(standard is 50)")]
        [SerializeField] public float moveSensitivity_Devision;              // Mouse sensitivity for aiming

        [Header("Params")]
        [Tooltip("X movement Range (min to max)")]
        [SerializeField]
        private Vector2 xRange;                                     // Range of x-axis movement (min, max)
        [Tooltip("How smooth should the player move")]
        [UnityEngine.Range(1f, 50f)]
        [SerializeField]
        private float movementSmoothness;                           // Smoothness of player movement
        [Tooltip("Enemy detection range")]
        public float enemyDetectRadius;                             // Radius to detect enemy

        [Header("Player Debugging Options")]
        public bool movement = true;
        public bool animationActive = true;

        [Header("Dependancies")]
        [SerializeField] private Image healthBar;
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private GameObject sharksGO;

        // Local variables
        Animator playerAnimator;
        Vector3 startPos;                           // Start position of input (for mouse or touch)
        private readonly PlayerPointerCapture pointerCapture = new();
        private PlayerWeaponMode weaponMode;
        public PlayerWeaponMode WeaponMode => weaponMode ??= new PlayerWeaponMode();
        WeaponManager weaponManager;                // Reference to WeaponManager
        WeaponScript currentWeaponScript;           // Reference to the script of the current weapon
        private readonly PlayerRenderPose renderMotion = new();
        private float lateralStep;
        private float pendingDrag;
        private Vector3 previewDrag, committedDrag;
        internal Pose RenderPose => renderMotion.Sample(new Pose(transform.position, transform.rotation),
            previewDrag, Time.timeAsDouble);
        internal float RenderStation(float station) => renderMotion.Station(station, Time.timeAsDouble);
        internal void SnapRenderPose() => renderMotion.Snap();
        private float CurrentStation => Chapter45Director.For(this)?.Distance ?? highwayRoute?.Distance ?? 0f;
        private bool isDead = false;
        private float nextFallenPoleHitTime = float.NegativeInfinity;
        private PlayerDamageFeedback damageFeedback;
        private bool hazardBodyFrozen;
        private bool bodyWasKinematic;
        Transform playerMesh;
        [NonSerialized] public Transform nearestEnemy;
        private bool winDancePlayed;

        [NonSerialized] public List<WeaponScript> extraHelpWeaponScript = new();
        [NonSerialized] public int extraHelpCount;
        [NonSerialized] public float lastWallTouchTime = float.NegativeInfinity;
        private bool shootingAllowed;
        private readonly HashSet<UnityEngine.Object> bucketShootBlockers = new();
        public bool canShoot { get => shootingAllowed && bucketShootBlockers.Count == 0; set => shootingAllowed = value; }
        public void SetBucketShootBlock(UnityEngine.Object source, bool blocked)
        {
            if (blocked) bucketShootBlockers.Add(source);
            else bucketShootBlockers.Remove(source);
        }

        [NonSerialized] public Animator sharkAnim;
        [NonSerialized] public float originalMoveSpeed;
        private float currentForwardMoveSpeed;
        private float resolvedDefaultFireRate;
        private int resolvedDefaultProjectileCount;
        private float resolvedDefaultMissileSpeed;
        private float resolvedDefaultMissileDuration;
        private bool characterDefaultsInitialized;

        private float maxHealthWithUpgrades;
        private float runMaxHealthBonus;
        private float healthRegenPerSecond;
        [SerializeField] private CanvasScript canvasScript;
        private Canvas playerChildCanvas;
        private bool startGestureTriggered;
        private bool startGestureArmed;
        private Vector2 startGestureOrigin;
        private const float StartDragThreshold = 8f;        
        private const string SkinBonusSourceKey = "player_skin_bonus";
        private const string PlayerSpeedVariableKey = "playerSpeed";
        private const string PlayerDefaultHpVariableKey = "playerDefaultHp";
        private const string PlayerDefaultAttVariableKey = "playerDefaultAtt";
        private const string MissileSpeedVariableKey = "missileSpeed";
        private const string LegacyMissileSpeedVariableKey = "misspleSpeed";
        private const string MissileDurationVariableKey = "missileDuration";
        private const string PlayerDefaultFireRateVariableKey = "playerDefaultFireRate";
        private const string PlayerDefaultMissileCountVariableKey = "playerDefaultMissileCount";
        private string appliedSkinItem;
        private bool subscribedToStats;
        private float lastReportedCurrentDamage = float.MinValue;
        private GameObject cachedWeaponObject;
        private Rigidbody playerRigidbody;
        private NoryangjinRoadHeightFollower roadHeightFollower;
        private bool isWorldYawTurnActive;
        private UnityEngine.Object activeWorldYawTurnSource;
        private Quaternion worldYawTurnStartRotation;
        private Quaternion worldYawTurnTargetRotation;
        private float worldYawTurnDuration;
        private float worldYawTurnElapsed;
        private Vector3 worldYawTurnLockedPosition;
        private RigidbodyConstraints constraintsBeforeWorldYawTurn;
        private bool worldYawTurnConstraintsCaptured;
        private Vector3 routeLaneOrigin;
        private HighwayRoute highwayRoute;
        private HighwayEncounterLanes encounterLanes;
        private readonly RoutePreparation routePreparation = new();
        // This value is scoped to the current fixed forward movement step.
        internal float PreparationForwardMultiplier { get; private set; } = 1f;
        private UnityEngine.Object stationaryCombatOwner;
        private Vector3 stationaryCombatPosition;
        public bool IsStationaryCombat => stationaryCombatOwner != null;
        public HighwayRoute ProjectileRoute => IsStationaryCombat ? null : highwayRoute;
        public RestStopHoldout HoldoutAim { get; private set; }
        public NoryangjinAuctionHoldout AuctionAim => stationaryCombatOwner != null ? stationaryCombatOwner as NoryangjinAuctionHoldout : null;
        public bool HasStationaryAim => IsStationaryCombat && (HoldoutAim != null || stationaryCombatOwner is NoryangjinAuctionHoldout);
        public bool TryStationaryAim(Vector3 muzzle, out Vector3 direction)
        {
            if (!IsStationaryCombat) { direction = transform.forward; return false; }
            if (HoldoutAim != null) return HoldoutAim.TryAim(muzzle, out direction);
            if (stationaryCombatOwner is NoryangjinAuctionHoldout auction) return auction.TryAim(muzzle, out direction);
            direction = transform.forward;
            return false;
        }

        public void SetStationaryCombat(RestStopHoldout owner, bool active)
        {
            if (active) { stationaryCombatOwner = owner; stationaryCombatPosition = transform.position; HoldoutAim = owner; }
            else if (stationaryCombatOwner == owner) { stationaryCombatOwner = null; HoldoutAim = null; }
            SetSharkLocomotion(!IsStationaryCombat && TimeManager.isGameRunning);
        }

        // Encounter owners supply their own aim and camera framing.
        public void SetStationaryCombat(UnityEngine.Object owner, bool active)
        {
            if (active) { stationaryCombatOwner = owner; stationaryCombatPosition = transform.position; HoldoutAim = null; }
            else if (stationaryCombatOwner == owner) { stationaryCombatOwner = null; HoldoutAim = null; }
            SetSharkLocomotion(!IsStationaryCombat && TimeManager.isGameRunning);
        }

        public void ApplyContinuousRoutePose(Vector3 center, Vector3 forward, float lane)
        {
            if (!Time.inFixedTimeStep) renderMotion.Snap();
            ApplyWorldYawRotation(Quaternion.LookRotation(forward, Vector3.up));
            RebaseRouteFrame(center);
            ApplyPlayerPosition(center + routeRight * lane);
        }
        public float RouteLaneOffset => Vector3.Dot(transform.position - routeLaneOrigin, routeRight);
        private Vector3 routeRight = Vector3.right;
        private bool routeFrameInitialized;
        private float lastHealthTextValue = float.NaN;
        private float lastHealthBarValue = float.NaN;
        private float lastReportedCurrentHealth = float.NaN;
        private float lastReportedMaxHealth = float.NaN;

        public const float DefaultWorldYawTurnDuration = 0.5f;
        public bool IsWorldYawTurnActive => isWorldYawTurnActive;
#if UNITY_EDITOR
        public static event Action<PlayerScript> EditorRunPrepared;
        // Session-only map-tool validation. These members and checks are absent from player builds.
        public bool EditorInvincible { get; set; }
        public int EditorBlockedHits { get; private set; }
        public float EditorBlockedDamage { get; private set; }
        public PlayerDamageCause EditorLastBlockedCause { get; private set; }
        private bool BlockEditorDamage(float amount, PlayerDamageCause cause)
        {
            if (!EditorInvincible) return false;
            EditorBlockedHits++;
            EditorBlockedDamage += amount;
            EditorLastBlockedCause = cause;
            return true;
        }
#endif
        public RunCombatGrowth CombatGrowth { get; } = new();

        public float MaxHealth => maxHealthWithUpgrades > 0f ? maxHealthWithUpgrades : originalHealth;
        public float ResolvedAttackDamage => currentWeaponScript != null ? currentWeaponScript.ResolvedPlayerAttack(true) : currentDamage;
        public float PureMaxHealth
        {
            get
            {
                EnsureCharacterDefaultsInitialized();
                return originalHealth + (UpgradeStatManager.S?.GetFlatStat(UpgradeStatManager.UpgradeType.HP) ?? 0f);
            }
        }
        public void ApplyRunAttackPercent(float percent)
        {
            if (EndlessRun.Active) return;
            if (currentWeaponScript != null && !float.IsNaN(percent) && !float.IsInfinity(percent))
                currentWeaponScript.AddRunAttack(percent, true);
        }
        public bool UseExcelCharacterDefaults => useExcelCharacterDefaults;
        public float ForwardMoveSpeed
        {
            get
            {
                EnsureCharacterDefaultsInitialized();
                return currentForwardMoveSpeed * (HighwayChapter2Controller.For(this)?.SpeedMultiplier ?? 1f) * NoryangjinRevampDirector.ForwardMultiplier(this);
            }
        }
        public float DefaultAttackDamage
        {
            get
            {
                EnsureCharacterDefaultsInitialized();
                return originalDamage;
            }
        }
        public float DefaultFireRate
        {
            get
            {
                EnsureCharacterDefaultsInitialized();
                return resolvedDefaultFireRate;
            }
        }
        public int DefaultProjectileCount
        {
            get
            {
                EnsureCharacterDefaultsInitialized();
                return resolvedDefaultProjectileCount;
            }
        }
        public float DefaultMissileSpeed
        {
            get
            {
                EnsureCharacterDefaultsInitialized();
                return resolvedDefaultMissileSpeed;
            }
        }
        public float DefaultMissileDuration
        {
            get
            {
                EnsureCharacterDefaultsInitialized();
                return resolvedDefaultMissileDuration;
            }
        }

        private void Awake()
        {
            BulletScript.ResetStatBonus();
            if (Application.isPlaying)
                damageFeedback = gameObject.AddComponent<PlayerDamageFeedback>();
            playerRigidbody = GetComponent<Rigidbody>();
            roadHeightFollower = GetComponent<NoryangjinRoadHeightFollower>();
            canShoot = true;
            EnsureCharacterDefaultsInitialized();
            EnsurePlayerChildCanvasVisible();

            // Set player health to the max health at the start
            currentHealth = originalHealth;
            RefreshUpgradeStats();
            RebaseRouteFrame();
        }

        private void OnEnable()
        {
            if (Application.isPlaying) renderMotion.Bind(this);
            SubscribeToStatChanges();
        }

        private void OnDisable()
        {
            ResetPointer();
            renderMotion.Unbind();
            roadHeightFollower?.CancelPitch();
            CancelWorldYawTurn();
            UnsubscribeFromStatChanges();
        }


        private void Start()
        {
            playerAnimator = FindPlayerAnimator();
            if (playerAnimator != null)
                playerAnimator.SetBool("PlayerIsDead", false);

            RefreshSharkAnimator();
            SetSharkLocomotion(false);
            weaponManager = GetComponent<WeaponManager>();
            canvasScript = FindFirstObjectByType<CanvasScript>();
            SubscribeToStatChanges();

            moveSensitivity = SettingsManager.DefaultMoveSensitivity;  // No longer user-adjustable

            playerMesh = transform.GetChild(0);
            RebaseRouteFrame();
            EnsurePlayerChildCanvasVisible();

            extraHelpWeaponScript.Clear();
            RefreshHealthUI(force: true);
            RefreshUpgradeStats();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ResetPointer();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetPointer();
        }

        private void Update()
        {
            CapturePointerStartsAndReleases();
            previewDrag = Vector3.zero;
            if (pendingDrag != 0f && CanApplyLateralInput())
                previewDrag = ResolvePlayerPosition(LateralTarget(pendingDrag, Time.fixedDeltaTime)) - transform.position;
            // Capture press anchors once per render frame, even when no physics tick runs.
            if (Application.isMobilePlatform)
            {
                if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
                    startPos = Input.GetTouch(0).position;
            }
            else if (Input.GetMouseButtonDown(0))
                startPos = Input.mousePosition;

            if (!TimeManager.isGameRunning || TimeManager.timeFactor <= 0f)
                TryStartGameFromHorizontalInput();

            if (!subscribedToStats)
                SubscribeToStatChanges();

            UpdateHealth();
            RefreshCurrentWeapon();

            currentDamage = currentWeaponScript != null ? currentWeaponScript.ResolvedPlayerAttack(true) : 0f;

            PushCurrentDamageToCanvasIfChanged();

            if (!string.Equals(appliedSkinItem, GetActiveSharkItemName(), StringComparison.OrdinalIgnoreCase))
                RefreshSharkAnimator();

            if (TimeManager.isGameRunning &&
                !winDancePlayed &&
                TimeManager.Instance != null &&
                !TimeManager.Instance.isForwardMarchScene)
            {
                RotateTowardEnemy();
            }

            HandleAnimation();
            if (!isDead && !winDancePlayed)
                SetSharkLocomotion(TimeManager.isGameRunning && !IsStationaryCombat && !Chapter45Director.LateralLocked(this));
            ApplyHealthRegen();
        }

        public bool TryGetCurrentShotDirection(out Vector3 direction)
        {
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            RefreshCurrentWeapon();
            if (currentWeaponScript != null && currentWeaponScript.isActiveAndEnabled)
                return currentWeaponScript.TryGetPrimaryShotDirection(out direction);

            // Owner configuration can precede WeaponManager.Start during a helper spawn.
            direction = transform.forward;
            return !HasStationaryAim || TryStationaryAim(transform.position, out direction);
        }

        private void RefreshCurrentWeapon()
        {
            GameObject activeWeapon = weaponManager != null
                ? weaponManager.currentWeapon
                : null;
            if (cachedWeaponObject == activeWeapon)
                return;

            cachedWeaponObject = activeWeapon;
            currentWeaponScript = activeWeapon != null
                ? activeWeapon.GetComponentInChildren<WeaponScript>()
                : null;
        }

        private Animator FindPlayerAnimator()
        {
            foreach (var animator in GetComponentsInChildren<Animator>(true))
            {
                if (sharksGO != null && animator.transform.IsChildOf(sharksGO.transform))
                    continue;

                return animator;
            }

            return null;
        }

        public void RefreshSharkAnimator()
        {
            sharkAnim = null;

            Transform visibleOriginal = transform.Find("Original");
            if (visibleOriginal != null && visibleOriginal.gameObject.activeInHierarchy)
                sharkAnim = visibleOriginal.GetComponentInChildren<Animator>(true);

            if (sharksGO == null)
                return;

            if (sharkAnim == null)
            {
                Transform sharksRoot = sharksGO.transform;
                for (int i = 0; i < sharksRoot.childCount; i++)
                {
                    Transform shark = sharksRoot.GetChild(i);
                    if (!shark.gameObject.activeSelf)
                        continue;

                    sharkAnim = shark.GetComponentInChildren<Animator>(true);
                    break;
                }
            }

            ApplySkinBonusFromActiveShark();
        }

        public void SetSharkLocomotion(bool walking)
        {
            if (sharkAnim == null) return;
            int state = Animator.StringToHash(walking ? "Walk" : "Idle");
            if (!sharkAnim.HasState(0, state)) return;
            sharkAnim.ResetTrigger("Walk");
            if (sharkAnim.GetCurrentAnimatorStateInfo(0).shortNameHash != state)
                sharkAnim.Play(state, 0, 0f);
        }

        public void ResetStartGesture()
        {
            ResetPointer();
            startGestureTriggered = false;
            startGestureArmed = false;
        }

        void OnStatsChanged()
        {
            RefreshUpgradeStats();

            foreach (var weapon in GetComponentsInChildren<WeaponScript>(true))
                weapon.ResetStatBonus();

            PushCurrentDamageToCanvasIfChanged(force: true);
        }

        void SubscribeToStatChanges()
        {
            if (subscribedToStats || UpgradeStatManager.S == null)
                return;

            UpgradeStatManager.S.StatsChanged += OnStatsChanged;
            subscribedToStats = true;
        }

        void UnsubscribeFromStatChanges()
        {
            if (!subscribedToStats || UpgradeStatManager.S == null)
                return;

            UpgradeStatManager.S.StatsChanged -= OnStatsChanged;
            subscribedToStats = false;
        }

        private void FixedUpdate()
        {
            var start = new Pose(transform.position, transform.rotation);
            float station = CurrentStation;
            committedDrag = Vector3.zero;
            StepMovement();
            var end = new Pose(transform.position, transform.rotation);
            lateralStep = Vector3.Dot(end.position - start.position, routeRight);
            renderMotion.Record(start, end, committedDrag, CurrentStation - station,
                Time.fixedTimeAsDouble, Time.fixedDeltaTime);
        }

        private void StepMovement()
        {
            if (!TimeManager.isGameRunning || TimeManager.timeFactor <= 0f)
                return;


            bool isForwardMarchScene = TimeManager.Instance != null && TimeManager.Instance.isForwardMarchScene;
            if (CanvasScript.isGameOver || winDancePlayed || isDead)
            {
                CancelWorldYawTurn();
                currentForwardMoveSpeed = 0;
                movement = false; // Disable horizontal movement
                if (playerAnimator != null)
                    playerAnimator.SetBool("WalkFwd", false); // Stop forward walk animation
                return; // Stop further fixed update logic for movement/input
            }

            if (IsStationaryCombat)
            {
                if (!GameSpeed.ModalPaused) routePreparation.Elapse(Time.fixedUnscaledDeltaTime);
                ApplyPlayerPosition(stationaryCombatPosition);
                if (playerRigidbody != null) { playerRigidbody.linearVelocity = Vector3.zero; playerRigidbody.angularVelocity = Vector3.zero; }
                SetSharkLocomotion(false);
                PlayerInput(); // Refresh drag anchors without accumulating a release jump.
                return;
            }

            if (isWorldYawTurnActive)
            {
                if (!GameSpeed.ModalPaused) routePreparation.Elapse(Time.fixedUnscaledDeltaTime);
                UpdateWorldYawTurn();
                if (playerAnimator != null)
                    playerAnimator.SetBool("WalkFwd", false);

                // Keep the drag anchor current while lateral motion is locked so
                // releasing a turn cannot apply the whole held gesture at once.
                PlayerInput();
                return;
            }

            if (isForwardMarchScene)
            {
                ApplyForwardMovement();
                if (isDead)
                    currentForwardMoveSpeed = 0f;
                if (playerAnimator != null)
                    playerAnimator.SetBool("WalkFwd", !Chapter45Director.LateralLocked(this));
            }

            PlayerInput();
        }

        private void CapturePointerStartsAndReleases()
        {
            bool paused = !TimeManager.isGameRunning || TimeManager.timeFactor <= 0f ||
                Time.timeScale <= 0f || isDead || winDancePlayed || CanvasScript.isGameOver;
            bool drag = !paused && Input.GetAxisRaw("Horizontal") == 0f && AuctionAim == null && CanApplyLateralInput();
            if (!drag) pendingDrag = 0f;
            if (Application.isMobilePlatform)
            {
                bool ownerPresent = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (!pointerCapture.HasPointer || touch.fingerId != pointerCapture.PointerId) continue;
                    ownerPresent = true;
                    if (drag && touch.phase != TouchPhase.Canceled) QueuePointer(touch.fingerId, touch.position);
                    else pointerCapture.Rebase(touch.fingerId, touch.position);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        pointerCapture.Release(touch.fingerId);
                }
                if (!ownerPresent) pointerCapture.Reset();
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began)
                        pointerCapture.Begin(touch.fingerId, touch.position,
                            PlayerPointerCapture.IsOverInteractiveUI(touch.position));
                }
            }
            else
            {
                if (Input.GetMouseButtonDown(0))
                    pointerCapture.Begin(PlayerPointerCapture.MousePointerId, Input.mousePosition,
                        PlayerPointerCapture.IsOverInteractiveUI(Input.mousePosition));
                if (drag && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)))
                    QueuePointer(PlayerPointerCapture.MousePointerId, Input.mousePosition);
                else pointerCapture.Rebase(PlayerPointerCapture.MousePointerId, Input.mousePosition);
                if (!Input.GetMouseButton(0)) pointerCapture.Reset();
            }
        }

        private void ResetPointer()
        {
            pointerCapture.Reset();
            pendingDrag = 0f;
            previewDrag = Vector3.zero;
        }

        private void QueuePointer(int pointerId, Vector2 position)
        {
            if (pointerCapture.TryDelta(pointerId, position, out float deltaX))
                pendingDrag += deltaX;
        }

        private void ApplyPointerInput(int pointerId, Vector2 position, float deltaTime)
        {
            if (pointerCapture.TryDelta(pointerId, position, out float deltaX) && AuctionAim == null)
                ApplyLateralInput(deltaX, deltaTime);
        }

        private void PlayerInput()
        {
            if (currentHealth <= 0) return;
            // Read the configured physical axis on mobile too; held controller input owns this frame.
            float axis = Input.GetAxisRaw("Horizontal");
            if (AuctionAim != null)
            {
                // Directions are absolute choices: holding or repeating a key never
                // accumulates rotation. Releasing it preserves the selected side.
                if (Input.GetAxisRaw("Vertical") > .25f) AuctionAim.SelectDirection(0);
                else if (Mathf.Abs(axis) > .25f) AuctionAim.SelectDirection(axis > 0 ? 1 : 3);
                ResetPointer();
                return;
            }
            if (axis != 0)
            {
                pendingDrag = 0f;
                previewDrag = Vector3.zero;
                if (Application.isMobilePlatform)
                {
                    for (int i = 0; i < Input.touchCount; i++)
                    {
                        var touch = Input.GetTouch(i);
                        pointerCapture.Rebase(touch.fingerId, touch.position);
                    }
                }
                else pointerCapture.Rebase(PlayerPointerCapture.MousePointerId, Input.mousePosition);
                PlayerMove(Mathf.Clamp(axis, -1, 1) * 15f);
                return;
            }
            if (Application.isMobilePlatform)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                        QueuePointer(touch.fingerId, touch.position);
                }
            }
            else
            {
                if (Input.GetMouseButton(0))
                    QueuePointer(PlayerPointerCapture.MousePointerId, Input.mousePosition);
            }
            if (pendingDrag != 0f)
            {
                Vector3 before = transform.position;
                ApplyLateralInput(pendingDrag, Time.fixedDeltaTime);
                committedDrag = transform.position - before;
            }
            pendingDrag = 0f;
            previewDrag = Vector3.zero;
        }

        public const float DefaultLateralSpeedMultiplier = 1.5f;
        public float LateralSpeedMultiplier => DefaultLateralSpeedMultiplier * (SettingsManager.Instance != null ? SettingsManager.Instance.LateralSpeedFactor : 1f);

        public static float LateralResponseFactor(float deltaTime, float smoothness, float timeScale)
            => Mathf.Clamp01(deltaTime * smoothness * timeScale) * DefaultLateralSpeedMultiplier *
                (SettingsManager.Instance != null ? SettingsManager.Instance.LateralSpeedFactor : 1f);

        private void PlayerMove(float deltaX)
            => ApplyLateralInput(deltaX, Time.fixedDeltaTime);

        private void ApplyLateralInput(float deltaX, float deltaTime)
        {
            if (!CanApplyLateralInput()) return;
            Vector3 target = LateralTarget(deltaX, deltaTime);
            float step = Vector3.Dot(target - transform.position, routeRight);
            ApplyPlayerPosition(target);
            CoastalPracticeTutorial.ObserveMovement(this, step);
        }

        private bool CanApplyLateralInput() => movement && !isWorldYawTurnActive && !IsStationaryCombat &&
            !CoastalPracticeTutorial.IsReading && HighwayChapter2Controller.For(this)?.PopupPending != true &&
            !NoryangjinRevampDirector.LateralLocked(this) && !Chapter45Director.LateralLocked(this);

        private Vector3 LateralTarget(float deltaX, float deltaTime)
        {
            EnsureRouteFrame();
            float sensitivityDivisor = Mathf.Abs(moveSensitivity_Devision) > 0.0001f
                ? moveSensitivity_Devision
                : 1f;
            float currentOffset = Vector3.Dot(transform.position - routeLaneOrigin, routeRight);
            float targetOffset = Mathf.Clamp(
                currentOffset + deltaX * moveSensitivity / sensitivityDivisor,
                xRange.x,
                xRange.y);
            if(highwayRoute!=null)targetOffset=highwayRoute.ConstrainEncounterLane(targetOffset);
            targetOffset = Chapter45Director.ConstrainLane(this, targetOffset);
            // Scale the actual response, including swipes whose target already reached a lane edge.
            // Clamp again after the boost so fast frames cannot bypass the road or encounter limits.
            float nextOffset = Mathf.Clamp(Mathf.LerpUnclamped(currentOffset, targetOffset,
                LateralResponseFactor(deltaTime, movementSmoothness, TimeManager.timeFactor)), xRange.x, xRange.y);
            if (highwayRoute != null) nextOffset = highwayRoute.ConstrainEncounterLane(nextOffset);
            nextOffset = Chapter45Director.ConstrainLane(this, nextOffset);
            return transform.position + routeRight * (nextOffset - currentOffset);
        }

        private void ApplyForwardMovement()
        {
            if (!GameSpeed.ModalPaused) routePreparation.EvaluateApproach(transform.position);
            if (routePreparation.Remaining <= 0f) { AdvanceForwardCore(); return; }
            if (GameSpeed.ModalPaused) return;
            float activeSeconds = Time.fixedUnscaledDeltaTime;
            PreparationForwardMultiplier = routePreparation.Multiplier(activeSeconds);
            try { AdvanceForwardCore(); }
            finally { PreparationForwardMultiplier = 1f; }
            routePreparation.Elapse(activeSeconds);
        }

        private void AdvanceForwardCore()
        {
            if (Chapter45Director.TryAdvance(this, Time.fixedDeltaTime * TimeManager.timeFactor)) return;
            if (NoryangjinRevampDirector.AdvanceBranch(this, Time.fixedDeltaTime * TimeManager.timeFactor))
                return;
            if (highwayRoute != null && highwayRoute.isActiveAndEnabled)
            {
                highwayRoute.Advance(this, PreparationForwardMultiplier * ForwardMoveSpeed * Time.fixedDeltaTime * TimeManager.timeFactor);
                return;
            }
            // Curved ramps (RestStop entrance) keep the shark moving while it turns.
            if (RouteArcDriver.TryAdvance(this, PreparationForwardMultiplier * currentForwardMoveSpeed * Time.fixedDeltaTime * TimeManager.timeFactor))
                return;
            if (roadHeightFollower != null && roadHeightFollower.isActiveAndEnabled &&
                roadHeightFollower.AdvancePitch(Time.fixedDeltaTime * TimeManager.timeFactor, out float pitch))
            {
                Vector3 angles = transform.eulerAngles;
                ApplyWorldYawRotation(Quaternion.Euler(pitch, angles.y, angles.z));
            }
            Vector3 routeForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (routeForward.sqrMagnitude <= 0.0001f)
                return;

            Vector3 nextPosition = transform.position +
                                   routeForward.normalized *
                                   PreparationForwardMultiplier * currentForwardMoveSpeed * NoryangjinRevampDirector.ForwardMultiplier(this) *
                                   Time.fixedDeltaTime *
                                   TimeManager.timeFactor;
            ApplyPlayerPosition(DockForemanEncounter.ConstrainAdvance(this, nextPosition));
        }

        // Wet floor displacement uses the same route frame and support projection as player input.
        public void ApplySurfaceSlip(float metres)
        {
            if(!TimeManager.isGameRunning||isDead||currentHealth<=0||!movement||isWorldYawTurnActive||IsStationaryCombat||NoryangjinRevampDirector.LateralLocked(this))return;
            EnsureRouteFrame();
            float lane=Vector3.Dot(transform.position-routeLaneOrigin,routeRight);
            float next=Mathf.Clamp(lane+metres,xRange.x,xRange.y);
            ApplyPlayerPosition(transform.position+routeRight*(next-lane));
        }

        private Vector3 ResolvePlayerPosition(Vector3 position)
        {
            if (highwayRoute == null && encounterLanes != null && TimeManager.isGameRunning && !IsStationaryCombat && !isWorldYawTurnActive)
                position = encounterLanes.ConstrainWorldPosition(position, transform.forward);
            if (roadHeightFollower != null && roadHeightFollower.TryProjectPosition(position, transform.forward, out Vector3 supported))
                return supported;
            return position;
        }

        private void ApplyPlayerPosition(Vector3 position)
        {
            position = ResolvePlayerPosition(position);
            if (playerRigidbody != null)
            {
                playerRigidbody.position = position;
                if (!playerRigidbody.isKinematic)
                {
                    playerRigidbody.linearVelocity = Vector3.zero;
                    playerRigidbody.angularVelocity = Vector3.zero;
                }
            }

            transform.position = position;
        }

        public bool RequestSlopePitch(float targetX, float expectedYaw, float duration)
        {
            if (!isActiveAndEnabled || isDead || currentHealth <= 0f || CanvasScript.isGameOver ||
                winDancePlayed || !TimeManager.isGameRunning || isWorldYawTurnActive ||
                Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, expectedYaw)) > 5f)
                return false;
            roadHeightFollower ??= GetComponent<NoryangjinRoadHeightFollower>();
            if (roadHeightFollower == null || !roadHeightFollower.isActiveAndEnabled || roadHeightFollower.RoadRoot == null)
                return false;
            roadHeightFollower.BeginPitch(transform.eulerAngles.x, targetX, duration);
            return true;
        }

        public bool RequestWorldYawTurn(
            float targetWorldYaw,
            float duration = DefaultWorldYawTurnDuration,
            UnityEngine.Object source = null)
        {
            Quaternion currentRotation =
                playerRigidbody != null ? playerRigidbody.rotation : transform.rotation;
            return RequestWorldRotation(
                currentRotation.eulerAngles.x,
                targetWorldYaw,
                duration,
                source);
        }

        public bool RequestWorldRotation(
            float targetWorldX,
            float targetWorldY,
            float duration = DefaultWorldYawTurnDuration,
            UnityEngine.Object source = null)
        {
            if (!isActiveAndEnabled ||
                isDead ||
                currentHealth <= 0f ||
                CanvasScript.isGameOver ||
                winDancePlayed ||
                !TimeManager.isGameRunning)
            {
                return false;
            }

            float normalizedTargetX = NormalizeWorldAngle(targetWorldX);
            float normalizedTargetY = NormalizeWorldAngle(targetWorldY);
            Quaternion currentRotation =
                playerRigidbody != null ? playerRigidbody.rotation : transform.rotation;
            Quaternion targetRotation = Quaternion.Euler(
                normalizedTargetX,
                normalizedTargetY,
                currentRotation.eulerAngles.z);
            if (isWorldYawTurnActive &&
                activeWorldYawTurnSource == source &&
                Quaternion.Angle(
                    worldYawTurnTargetRotation,
                    targetRotation) <= 0.01f)
            {
                return false;
            }

            if (!isWorldYawTurnActive)
            {
                roadHeightFollower?.CancelPitch();
                worldYawTurnLockedPosition = transform.position;
                CaptureWorldYawTurnConstraints();
            }

            worldYawTurnStartRotation = currentRotation;
            worldYawTurnTargetRotation = targetRotation;
            worldYawTurnDuration = Mathf.Max(0f, duration);
            worldYawTurnElapsed = 0f;
            activeWorldYawTurnSource = source;
            isWorldYawTurnActive = true;

            if (worldYawTurnDuration <= 0f)
                CompleteWorldYawTurn();

            return true;
        }

        public void CancelWorldYawTurn()
        {
            if (!isWorldYawTurnActive && !worldYawTurnConstraintsCaptured)
                return;

            isWorldYawTurnActive = false;
            activeWorldYawTurnSource = null;
            worldYawTurnElapsed = 0f;
            ApplyPlayerPosition(worldYawTurnLockedPosition);
            RestoreWorldYawTurnConstraints();
            RebaseRouteFrame();
        }

        private void OnValidate()
        {
            characterDefaultsInitialized = false;
        }

        public void ReloadCharacterDefaults()
        {
            float previousMaximum = MaxHealth;
            float previousHealth = currentHealth;
            characterDefaultsInitialized = false;
            EnsureCharacterDefaultsInitialized();
            maxHealthWithUpgrades = UpgradeStatManager.S != null
                ? UpgradeStatManager.S.ApplyToBase(UpgradeStatManager.UpgradeType.HP, originalHealth)
                : originalHealth;
            maxHealthWithUpgrades += runMaxHealthBonus;
            // Full 50/50 becomes full 100/100; a damaged or dead player stays damaged or dead.
            currentHealth = previousMaximum > 0f
                ? Mathf.Clamp01(previousHealth / previousMaximum) * MaxHealth
                : Mathf.Clamp(previousHealth, 0f, MaxHealth);
            healthRegenPerSecond = UpgradeStatManager.S != null
                ? UpgradeStatManager.S.GetAppliedValue(UpgradeStatManager.UpgradeType.HP_REGEN, MaxHealth)
                : 0f;
            RefreshHealthUI(force: true);
        }

        public static float NormalizeWorldYaw(float yaw)
        {
            return NormalizeWorldAngle(yaw);
        }

        public static float NormalizeWorldAngle(float angle)
        {
            return Mathf.Repeat(angle, 360f);
        }

        public static Quaternion EvaluateWorldYawTurn(
            Quaternion start,
            Quaternion target,
            float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float eased = t * t * (3f - 2f * t);
            return Quaternion.Slerp(start, target, eased);
        }

        private void UpdateWorldYawTurn()
        {
            if (!isWorldYawTurnActive)
                return;

            if (isDead || currentHealth <= 0f || CanvasScript.isGameOver || winDancePlayed)
            {
                CancelWorldYawTurn();
                return;
            }

            worldYawTurnElapsed += Time.fixedDeltaTime * Mathf.Max(0f, TimeManager.timeFactor);
            float normalizedTime = worldYawTurnDuration <= 0f
                ? 1f
                : worldYawTurnElapsed / worldYawTurnDuration;
            Quaternion nextRotation = EvaluateWorldYawTurn(
                worldYawTurnStartRotation,
                worldYawTurnTargetRotation,
                normalizedTime);
            ApplyWorldYawRotation(nextRotation);
            ApplyPlayerPosition(worldYawTurnLockedPosition);

            if (normalizedTime >= 1f)
                CompleteWorldYawTurn();
        }

        private void CompleteWorldYawTurn()
        {
            var turnSpot = activeWorldYawTurnSource as NoryangjinTurnSpot;
            Vector3 completedRouteLaneOrigin = turnSpot != null ? turnSpot.transform.position : worldYawTurnLockedPosition;
            ApplyWorldYawRotation(worldYawTurnTargetRotation);
            ApplyPlayerPosition(worldYawTurnLockedPosition);
            isWorldYawTurnActive = false;
            activeWorldYawTurnSource = null;
            worldYawTurnElapsed = 0f;
            RestoreWorldYawTurnConstraints();
            RebaseRouteFrame(completedRouteLaneOrigin);
            // Authored corners complete while forward travel is locked.
            routePreparation.CompleteTurn(turnSpot, Mathf.DeltaAngle(worldYawTurnStartRotation.eulerAngles.y,
                worldYawTurnTargetRotation.eulerAngles.y));
        }

        private void ApplyWorldYawRotation(Quaternion rotation)
        {
            Quaternion currentRotation =
                playerRigidbody != null ? playerRigidbody.rotation : transform.rotation;
            Quaternion rotationDelta = rotation * Quaternion.Inverse(currentRotation);

            if (playerRigidbody != null)
            {
                playerRigidbody.rotation = rotation;
            }
            transform.rotation = rotation;

            BulletScript.ApplyRouteTurn(this, rotationDelta);
        }

        private void CaptureWorldYawTurnConstraints()
        {
            playerRigidbody ??= GetComponent<Rigidbody>();
            if (playerRigidbody == null || worldYawTurnConstraintsCaptured)
                return;

            ApplyPlayerPosition(worldYawTurnLockedPosition);
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
            constraintsBeforeWorldYawTurn = playerRigidbody.constraints;
            RigidbodyConstraints turnConstraints = constraintsBeforeWorldYawTurn;
            turnConstraints |= RigidbodyConstraints.FreezePositionX |
                               RigidbodyConstraints.FreezePositionZ;
            turnConstraints &= ~(RigidbodyConstraints.FreezeRotationX |
                                 RigidbodyConstraints.FreezeRotationY);
            playerRigidbody.constraints = turnConstraints;
            worldYawTurnConstraintsCaptured = true;
        }

        private void RestoreWorldYawTurnConstraints()
        {
            if (playerRigidbody == null || !worldYawTurnConstraintsCaptured)
                return;

            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
            playerRigidbody.constraints = constraintsBeforeWorldYawTurn;
            worldYawTurnConstraintsCaptured = false;
        }

        private void EnsureRouteFrame()
        {
            if (!routeFrameInitialized)
                RebaseRouteFrame();
        }

        private void RebaseRouteFrame()
        {
            RebaseRouteFrame(transform.position);
        }

        private void RebaseRouteFrame(Vector3 laneOrigin)
        {
            routeLaneOrigin = laneOrigin;
            Vector3 flattenedRight = Vector3.ProjectOnPlane(transform.right, Vector3.up);
            routeRight = flattenedRight.sqrMagnitude > 0.0001f
                ? flattenedRight.normalized
                : Vector3.right;
            routeFrameInitialized = true;
        }

        private void TryStartGameFromHorizontalInput()
        {
            if (startGestureTriggered || currentHealth <= 0 || CanvasScript.isGameOver)
                return;

            float horizontalDelta = 0f;

            if (Application.isMobilePlatform)
            {
                if (Input.touchCount <= 0)
                {
                    startGestureArmed = false;
                    return;
                }

                Touch touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    startGestureArmed = false;
                    return;
                }
                if (touch.phase == TouchPhase.Began)
                {
                    startPos = touch.position;
                    startGestureOrigin = touch.position;
                    startGestureArmed = canvasScript != null && canvasScript.IsPointerOverStartArea(touch.position)
                        && !PlayerPointerCapture.IsOverInteractiveUI(touch.position);
                    return;
                }

                if (!startGestureArmed || touch.phase != TouchPhase.Moved)
                    return;

                horizontalDelta = touch.position.x - startGestureOrigin.x;
                startPos = touch.position;
            }
            else
            {
                if (!Input.GetMouseButton(0))
                {
                    startGestureArmed = false;
                    return;
                }
                if (Input.GetMouseButtonDown(0))
                {
                    startPos = Input.mousePosition;
                    startGestureOrigin = Input.mousePosition;
                    startGestureArmed = canvasScript != null && canvasScript.IsPointerOverStartArea(Input.mousePosition)
                        && !PlayerPointerCapture.IsOverInteractiveUI(Input.mousePosition);
                    return;
                }

                if (!startGestureArmed || !Input.GetMouseButton(0))
                    return;

                horizontalDelta = Input.mousePosition.x - startGestureOrigin.x;
                startPos = Input.mousePosition;
            }

            if (Mathf.Abs(horizontalDelta) < StartDragThreshold)
                return;

            startGestureTriggered = true;

            if (canvasScript == null)
                canvasScript = FindFirstObjectByType<CanvasScript>();

            if (canvasScript != null)
            {
                // ResetState clears stale pointers. Keep this already-approved non-UI
                // start swipe continuous, rebased at the start threshold without a jump.
                int pointerId = Application.isMobilePlatform ? Input.GetTouch(0).fingerId : PlayerPointerCapture.MousePointerId;
                Vector2 position = startPos;
                canvasScript.PlayerPressedStartButton();
                if (TimeManager.isGameRunning && TimeManager.timeFactor > 0f)
                    pointerCapture.Begin(pointerId, position, false);
            }
        }

        private void RotateTowardEnemy()
        {
            if (CanvasScript.isGameOver || winDancePlayed)
                return;

            Collider[] colliders = Physics.OverlapSphere(transform.position, enemyDetectRadius);
            nearestEnemy = null;
            float minDistance = Mathf.Infinity;

            foreach (var obj in colliders)
            {
                if (obj.CompareTag("EnemyTag"))
                {
                    float dist = Vector3.Distance(transform.position, obj.transform.position);
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        nearestEnemy = obj.transform;
                    }
                }
            }

            if (nearestEnemy != null)
            {
                Vector3 enemyDir = nearestEnemy.position - playerMesh.position;
                enemyDir.y = 0;

                if (enemyDir != Vector3.zero)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(enemyDir);
                    playerMesh.rotation = Quaternion.Slerp(playerMesh.rotation, targetRotation, 10f * Time.deltaTime * TimeManager.timeFactor);

                }
            }
            else
            {
                Quaternion targetRot = Quaternion.LookRotation(Vector3.forward);
                playerMesh.rotation = Quaternion.Slerp(playerMesh.rotation, targetRot, 10f * Time.deltaTime * TimeManager.timeFactor);

            }

        }

        private void HandleAnimation()
        {
            if (playerAnimator == null) return;
            if (animationActive == false && TimeManager.isGameRunning == false)
            {
                if (winDancePlayed == true) return;
                playerAnimator.enabled = false;
                return;
            }

            playerAnimator.enabled = true;
            if (TimeManager.Instance != null && TimeManager.Instance.isForwardMarchScene == false && winDancePlayed == false)
                playerAnimator.SetBool("WalkFwd", false);

            bool isMoving = Mathf.Abs(lateralStep) > 0.01f;
            playerAnimator.SetBool("IsMoving", isMoving);

            if (isMoving == true && winDancePlayed == false)
            {
                playerAnimator.SetInteger(
                    "MoveDirection",
                    lateralStep > 0f ? 1 : -1);
            }

        }


        public void PlayWinDance()
        {
            if (winDancePlayed == true) return;
            CancelWorldYawTurn();
            if (animationActive == true && playerAnimator != null)
            {
                playerAnimator.SetTrigger("WinDance");
                transform.GetChild(0).GetChild(0).gameObject.SetActive(false);
                playerMesh.rotation = Quaternion.Euler(0, 180, 0);
            }

            winDancePlayed = true;
        }

        private bool equippedStartShield;
        public bool EquipmentShieldReady => equippedStartShield;
        public float EquipmentShotAttackMultiplier => 1f + (UpgradeStatManager.S != null ?
            UpgradeStatManager.S.GetPercentStat(UpgradeStatManager.UpgradeType.SHOT_HP_COST_ATTACK) / 100f : 0f);
        public float EquipmentHitHeal => UpgradeStatManager.S != null ?
            UpgradeStatManager.S.GetFlatStat(UpgradeStatManager.UpgradeType.HEAL_ON_HIT) : 0f;

        public void SpendEquipmentShotHealth()
        {
            if (currentHealth <= 0f || EquipmentShotAttackMultiplier <= 1f) return;
            // This is a weapon cost, not a hit: never consume any kind of shield.
            float cost = Mathf.Min(1f, currentHealth);
            currentHealth -= cost;
            if (currentHealth <= 0f) ReportDamage(cost, PlayerDamageCause.NegativeBonus);
            UpdateHealthAfterDamage(true);
        }

        public event Action<float, PlayerDamageCause> DamageTaken;

        public void UpdateHealth() => UpdateHealthAfterDamage(false);

        private void UpdateHealthAfterDamage(bool damageReported)
        {
            if (currentHealth <= 0 && isDead == false)
            {
                CancelWorldYawTurn();
                currentHealth = 0;
                isDead = true;
                RefreshSharkAnimator();
                if (sharkAnim != null)
                    sharkAnim.SetTrigger("Die");

                winDancePlayed = false;
                //二쎌쑝硫??좊땲 ?띾룄 0?쇰줈

            }

            RefreshHealthUI(damageReported: damageReported);
        }

        private void RefreshHealthUI(bool force = false, bool damageReported = false)
        {
            float maxHealth = MaxHealth;
            float healthBarValue = maxHealth > 0f ? currentHealth / maxHealth : 0f;
            bool statusChanged =
                force ||
                !Mathf.Approximately(lastReportedCurrentHealth, currentHealth) ||
                !Mathf.Approximately(lastReportedMaxHealth, maxHealth);

            if (healthBar != null &&
                (force || !Mathf.Approximately(lastHealthBarValue, healthBarValue)))
            {
                healthBar.fillAmount = healthBarValue;
                lastHealthBarValue = healthBarValue;
                statusChanged = true;
            }

            if (healthText != null &&
                (force || !Mathf.Approximately(lastHealthTextValue, currentHealth)))
            {
                MaterText.Set(healthText, currentHealth.ToString("N0"));
                lastHealthTextValue = currentHealth;
                statusChanged = true;
            }

            if (!statusChanged)
                return;

            if (!force && !damageReported && !float.IsNaN(lastReportedCurrentHealth) && currentHealth < lastReportedCurrentHealth)
            {
                ReportDamage(lastReportedCurrentHealth - currentHealth, PlayerDamageCause.Other);
            }
            lastReportedCurrentHealth = currentHealth;
            lastReportedMaxHealth = maxHealth;

            if (canvasScript == null)
                canvasScript = FindFirstObjectByType<CanvasScript>();

            canvasScript?.UpdatePlayerHealthStatus(currentHealth, maxHealth);
        }

        public void ApplyHarnessHealthDelta(float delta)
        {
            EndlessRun.MarkDebug();
            if (delta < 0f) { ApplyDamage(-delta, PlayerDamageCause.Other); return; }
            Heal(delta);
        }

        public float ApplyDamage(float amount, PlayerDamageCause cause)
        {
            if(currentHealth<=0||amount<=0||float.IsNaN(amount)||float.IsInfinity(amount))return 0;
#if UNITY_EDITOR
            if (BlockEditorDamage(amount, cause)) return 0;
#endif
            if (DeviceCheatSession.Invincible) return 0;
            if (HighwayChapter2Controller.For(this)?.ConsumeShield(amount, cause) == true) return 0;
            if (NoryangjinRevampDirector.ConsumeShield(this, amount, cause)) return 0;
            if (Chapter45Director.PreventDamage(this, amount)) return 0;
            if (HelperSupportRoles.TryProtect(this, amount, cause)) return 0;
            if (equippedStartShield && cause != PlayerDamageCause.Hole && cause != PlayerDamageCause.NegativeBonus)
            {
                equippedStartShield = false;
                return 0;
            }
            return ApplyUnprotectedDamage(amount, cause);
        }

        // Protection is resolved by ApplyDamage; explicit fatal environment
        // contacts use this same reporting/death path without consuming a shield.
        private float ApplyUnprotectedDamage(float amount, PlayerDamageCause cause)
        {
#if UNITY_EDITOR
            if (BlockEditorDamage(amount, cause)) return 0;
#endif
            if (DeviceCheatSession.Invincible) return 0;
            float applied=Mathf.Min(currentHealth,amount);
            currentHealth -= applied;
            ReportDamage(applied, cause);
            UpdateHealthAfterDamage(true);
            return applied;
        }

        public bool TryPurchaseExtraProjectiles(WeaponScript weapon, int requested)
        {
            if (isDead || weapon == null || !weapon.transform.IsChildOf(transform)) return false;
            float before = currentHealth;
            if (!ProjectileChoiceRules.TryApply(ref weapon.bulletCount, weapon.ProjectileCapacity,
                    requested, ref currentHealth)) return false;

            // Both fields are committed before presentation/events. A failed observer must
            // not leave free projectiles, lost HP without projectiles, or a retryable grant.
            try { if (before > currentHealth) ReportDamage(before - currentHealth, PlayerDamageCause.NegativeBonus); }
            catch (Exception error) { Debug.LogException(error); }
            try { UpdateHealthAfterDamage(true); }
            catch (Exception error) { Debug.LogException(error); }
            return true;
        }

        public float Heal(float amount) => HealAllowed(amount, false);
        private float HealAllowed(float amount, bool skin)
        {
            if (EndlessRun.Active && !skin) return 0f;
            if (isDead || currentHealth <= 0f || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
            float restored = Mathf.Min(amount, Mathf.Max(0f, MaxHealth - currentHealth));
            if (restored <= 0f) return 0f;
            currentHealth += restored;
            UpdateHealth();
            return restored;
        }

        private void ReportDamage(float amount, PlayerDamageCause cause)
        {
            LastDamageCause = cause;
            LastDamageAmount = amount;
            LastDamageWasFatal = currentHealth <= 0f;
            GameAudioService.Play(LastDamageWasFatal ? GameSound.PlayerDeath : GameSound.PlayerHit);
            damageFeedback?.Show(amount, MaxHealth, cause);
            DamageTaken?.Invoke(amount, cause);
        }

        public bool TryTakeFallenPoleDamage(float time)
        {
            if (currentHealth <= 0f || time < nextFallenPoleHitTime) return false;
            nextFallenPoleHitTime = time + 1f;
            ApplyDamage(MaxHealth*.3f,PlayerDamageCause.Pole);
            return true;
        }

        public void DieFromHazard(bool fallIntoHole, PlayerDamageCause cause = PlayerDamageCause.Other)
        {
            if (currentHealth <= 0f) return;
            ApplyDamage(currentHealth,fallIntoHole?PlayerDamageCause.Hole:cause);
            FinishHazardDeath(fallIntoHole);
        }

        public void DieFromFatalHazard(bool fallIntoHole, PlayerDamageCause cause = PlayerDamageCause.Other)
        {
            if (currentHealth <= 0f) return;
            ApplyUnprotectedDamage(currentHealth, fallIntoHole ? PlayerDamageCause.Hole : cause);
            FinishHazardDeath(fallIntoHole);
        }

        private void FinishHazardDeath(bool fallIntoHole)
        {
            // A shield can absorb a normal hazard. Do not freeze a living player.
            if (currentHealth > 0f) return;
            movement = false;
            canShoot = false;
            if (playerRigidbody != null && !hazardBodyFrozen)
            {
                bodyWasKinematic = playerRigidbody.isKinematic;
                playerRigidbody.isKinematic = true;
                hazardBodyFrozen = true;
            }
            if (fallIntoHole) damageFeedback?.FallIntoHole();
        }

        public void ApplyRunHealthBonus(float amount, bool percent) =>
            TryApplyRunHealthBonus(amount, percent);

        public bool TryApplyRunHealthBonus(float amount, bool percent)
        {
            if (EndlessRun.Active || isDead || currentHealth <= 0f) return false;
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f)
                throw new ArgumentOutOfRangeException(nameof(amount));

            float previousMaximum = MaxHealth;
            // Resolve the percentage against the health that existed at the time of collection.
            float increase = percent ? previousMaximum * (amount / 100f) : amount;
            float nextMaximum = previousMaximum + increase;
            if (nextMaximum <= previousMaximum || float.IsNaN(nextMaximum) || float.IsInfinity(nextMaximum))
                return false;

            runMaxHealthBonus += nextMaximum - previousMaximum;
            maxHealthWithUpgrades = nextMaximum;
            // A capacity pickup also grants that many current HP. Preserve existing overheal;
            // the HUD publishes both numbers together, even when the fill stays at 100%.
            if (currentHealth < nextMaximum)
                currentHealth = Mathf.Min(nextMaximum, currentHealth + (nextMaximum - previousMaximum));
            UpdateHealth();
            GameAudioService.Play(GameSound.Heal);
            return true;
        }
        public void ClearRunHealthBonuses()
        {
            runMaxHealthBonus = 0f;
            RefreshUpgradeStats();
        }

        void OnTriggerEnter(Collider other)
        {
            if (ReplayFeaturePolicy.Practice) return;
            if (other.CompareTag("GameEndTriggerTag"))
            {
                CanvasScript canvasScript = FindAnyObjectByType<CanvasScript>();
                if (canvasScript != null && winDancePlayed == false) canvasScript.YouWin();
            }
        }

        public void ResetState()
        {
            renderMotion.Snap();
            lateralStep = 0f;
            equippedStartShield = UpgradeStatManager.S != null &&
                UpgradeStatManager.S.GetFlatStat(UpgradeStatManager.UpgradeType.START_SHIELD) > 0f;
            WeaponMode.Reset();
            ResetPointer();
            CombatGrowth.Reset();
#if UNITY_EDITOR
            EditorBlockedHits = 0; EditorBlockedDamage = 0; EditorLastBlockedCause = PlayerDamageCause.None;
#endif
            LastDamageCause=PlayerDamageCause.None;LastDamageAmount=0;LastDamageWasFatal=false;
            nextFallenPoleHitTime = float.NegativeInfinity;
            damageFeedback?.ResetFeedback();
            if (hazardBodyFrozen && playerRigidbody != null) playerRigidbody.isKinematic = bodyWasKinematic;
            hazardBodyFrozen = false;
            BulletScript.ResetStatBonus();
            foreach (var weapon in GetComponentsInChildren<WeaponScript>(true))
                weapon.ResetStatBonus();
            stationaryCombatOwner = null; HoldoutAim = null;
            highwayRoute = FindFirstObjectByType<HighwayRoute>();
            encounterLanes = highwayRoute == null ? FindFirstObjectByType<HighwayEncounterLanes>() : null;
            routePreparation.Reset();
            highwayRoute?.BeginRun();
            var slip = GetComponent<OilSteeringEffect>();
            if (slip != null) slip.Clear();
            GetComponent<NoryangjinWetSteering>()?.Clear();
            foreach (var spin in GetComponentsInChildren<CosmeticHitSpin>(true)) spin.ResetPose();
            ClearRunHealthBonuses();
            bucketShootBlockers.Clear();
            roadHeightFollower?.CancelPitch();
            Vector3 resetPosition = transform.position;
            CancelWorldYawTurn();
            ApplyPlayerPosition(resetPosition);
            isDead = false;
            winDancePlayed = false;  
            startGestureTriggered = false;
            startGestureArmed = false;
            currentForwardMoveSpeed = originalMoveSpeed;

            // ?좊땲硫붿씠???꾩쟾 珥덇린??DeathAnim ?덉텧)
            RefreshSharkAnimator();
            if (sharkAnim != null)
            {
                sharkAnim.enabled = true;
                sharkAnim.speed = 1;
                sharkAnim.ResetTrigger("Die");
                sharkAnim.ResetTrigger("Walk");
                sharkAnim.Rebind();
                SetSharkLocomotion(TimeManager.isGameRunning && !IsStationaryCombat && !Chapter45Director.LateralLocked(this));
            }
            if (playerAnimator != null)
            {
                playerAnimator.enabled = true;
                playerAnimator.SetBool("PlayerIsDead", false);
                playerAnimator.ResetTrigger("WinDance");
            }

            // 踰??ъ젒珥?荑?珥덇린??
            lastWallTouchTime = float.NegativeInfinity;

            // ?대룞/?꾪닾 蹂듦뎄
            movement = true;
            canShoot = true;
            RebaseRouteFrame();
            EnsurePlayerChildCanvasVisible();

            // ?ㅼ떆 ?섍컻????
            foreach (var w in GetComponentsInChildren<WeaponScript>(true))
                w.ResetShooting();
#if UNITY_EDITOR
            EditorRunPrepared?.Invoke(this);
#endif
        }

        private Canvas GetPlayerChildCanvas()
        {
            if (playerChildCanvas != null)
                return playerChildCanvas;

            // The damage vignette also lives below the player and has its own overlay canvas.
            playerChildCanvas = healthBar != null ? healthBar.GetComponentInParent<Canvas>(true) : null;
            if (playerChildCanvas != null && playerChildCanvas.transform.IsChildOf(transform) &&
                playerChildCanvas.transform != transform) return playerChildCanvas;
            playerChildCanvas = null;
            foreach (var canvas in GetComponentsInChildren<Canvas>(true))
            {
                if (canvas.transform != transform && canvas.renderMode == RenderMode.WorldSpace)
                {
                    playerChildCanvas = canvas;
                    break;
                }
            }

            return playerChildCanvas;
        }

        public void SetPlayerChildCanvasVisible(bool visible)
        {
            Canvas childCanvas = GetPlayerChildCanvas();
            if (childCanvas == null)
                return;

            if (childCanvas.gameObject.activeSelf != visible)
                childCanvas.gameObject.SetActive(visible);
        }

        public void EnsurePlayerChildCanvasVisible()
        {
            SetPlayerChildCanvasVisible(canvasScript == null || !canvasScript.HasPlayerStatusHud);
        }

        public void ConfigureCanvasScript(CanvasScript configuredCanvas)
        {
            canvasScript = configuredCanvas;
        }

        public void ResetStatBonus()
        {
            equippedStartShield = false;
            WeaponMode.Reset();
            ResetPointer();
            CombatGrowth.Reset();
            runMaxHealthBonus = 0f;
            BulletScript.ResetStatBonus();
            // 泥대젰 ?먮났
            currentHealth = originalHealth;

            // UI 利됱떆 諛섏쁺
            RefreshHealthUI(force: true);

            // Rare / ExtraHelp 愿??
            extraHelpCount = 0;
            if (extraHelpWeaponScript != null)
                extraHelpWeaponScript.Clear();

            // ?댁냽 ?먮났
            currentForwardMoveSpeed = originalMoveSpeed;
            RefreshUpgradeStats();
            PushCurrentDamageToCanvasIfChanged(force: true);
        }

        private void PushCurrentDamageToCanvasIfChanged(bool force = false)
        {
            if (canvasScript == null)
                canvasScript = FindFirstObjectByType<CanvasScript>();

            if (canvasScript == null)
                return;

            if (!force && Mathf.Approximately(lastReportedCurrentDamage, currentDamage))
                return;

            lastReportedCurrentDamage = currentDamage;
            canvasScript.UpdateAttackDebugText(currentDamage);
        }
        public void RefreshUpgradeStats()
        {
            maxHealthWithUpgrades = UpgradeStatManager.S != null
                ? UpgradeStatManager.S.ApplyToBase(UpgradeStatManager.UpgradeType.HP, originalHealth)
                : originalHealth;
            maxHealthWithUpgrades += runMaxHealthBonus;
            currentHealth = maxHealthWithUpgrades;

            RefreshHealthUI(force: true);
            if (UpgradeStatManager.S == null)
            {
                healthRegenPerSecond = 0f;
                return;
            }

            healthRegenPerSecond = UpgradeStatManager.S.GetAppliedValue(UpgradeStatManager.UpgradeType.HP_REGEN, maxHealthWithUpgrades);

            BulletScript.ApplyMissileDurationUpgrade(
                UpgradeStatManager.S.GetFlatStat(UpgradeStatManager.MissileDurationUpgradeType),
                UpgradeStatManager.S.GetPercentStat(UpgradeStatManager.MissileDurationUpgradeType));
        }

        public void LogWeaponDamageDebug(string context = "GameStart")
        {
            var weapons = GetComponentsInChildren<WeaponScript>(true);
            foreach (var weapon in weapons)
                weapon.LogDamageBreakdown(context);
        }

        void ApplySkinBonusFromActiveShark()
        {
            if (UpgradeStatManager.S == null)
                return;

            string activeSkinItem = GetActiveSharkItemName();
            if (string.Equals(appliedSkinItem, activeSkinItem, StringComparison.OrdinalIgnoreCase))
                return;

            appliedSkinItem = activeSkinItem;
            UpgradeStatManager.S.ClearRuntimeModifier(SkinBonusSourceKey);

            if (!SkinTables.TryGetByItem(activeSkinItem, out var skin))
                return;

            if (!SkinBonusResolver.TryResolve(skin.bonusType, out var upgradeType))
                return;

            if (Mathf.Approximately(skin.bonusValue, 0f))
                return;

            UpgradeStatManager.S.SetRuntimeModifier(SkinBonusSourceKey, upgradeType, skin.bonusValue, skin.bonusValueType);
        }

        string GetActiveSharkItemName()
        {
            if (sharksGO == null)
                return string.Empty;

            Transform sharksRoot = sharksGO.transform;
            for (int i = 0; i < sharksRoot.childCount; i++)
            {
                Transform shark = sharksRoot.GetChild(i);
                if (shark.gameObject.activeSelf)
                    return shark.name;
            }

            return string.Empty;
        }

        private void ApplyHealthRegen()
        {
            if (!TimeManager.isGameRunning) return;
            if (healthRegenPerSecond <= 0f) return;
            HealAllowed(healthRegenPerSecond * Time.deltaTime, true);
        }

        private void EnsureCharacterDefaultsInitialized()
        {
            if (characterDefaultsInitialized)
                return;

            float maxHealth = Mathf.Max(0.01f, originalHealth);
            float attackDamage = Mathf.Max(0f, defaultAttackDamage);
            float moveSpeed = Mathf.Max(0f, defaultForwardMoveSpeed);
            float fireRate = Mathf.Max(0.01f, defaultFireRate);
            int projectileCount = Mathf.Max(1, defaultProjectileCount);
            float missileSpeed = Mathf.Max(0.01f, defaultMissileSpeed);
            float missileDuration = Mathf.Max(0.01f, defaultMissileDuration);

            if (useExcelCharacterDefaults)
            {
                if (EnvironmentVariableTables.TryGetFloat(
                        PlayerDefaultHpVariableKey,
                        out var hpValue) &&
                    hpValue > 0f)
                {
                    maxHealth = hpValue;
                }

                if (EnvironmentVariableTables.TryGetFloat(
                        PlayerDefaultAttVariableKey,
                        out var attackValue) &&
                    attackValue > 0f)
                {
                    attackDamage = attackValue;
                }

                if (EnvironmentVariableTables.TryGetFloat(
                        PlayerSpeedVariableKey,
                        out var speedValue) &&
                    speedValue >= 0f)
                {
                    moveSpeed = speedValue;
                }
                if(EnvironmentVariableTables.TryGetFloat(PlayerSpeedVariableKey+"_"+ChapterSceneKey.Resolve(gameObject.scene.name),out var chapterSpeed)
                    && chapterSpeed>=0f && !float.IsInfinity(chapterSpeed))moveSpeed=chapterSpeed;

                bool hasMissileSpeed = EnvironmentVariableTables.TryGetFloat(
                    MissileSpeedVariableKey,
                    out var missileSpeedValue);
                if (!hasMissileSpeed || missileSpeedValue <= 0f)
                {
                    hasMissileSpeed = EnvironmentVariableTables.TryGetFloat(
                        LegacyMissileSpeedVariableKey,
                        out missileSpeedValue);
                }

                if (hasMissileSpeed && missileSpeedValue > 0f)
                {
                    missileSpeed = missileSpeedValue;
                }

                if (EnvironmentVariableTables.TryGetFloat(
                        MissileDurationVariableKey,
                        out var missileDurationValue) &&
                    missileDurationValue > 0f)
                {
                    missileDuration = missileDurationValue;
                }

                if (EnvironmentVariableTables.TryGetFloat(
                        PlayerDefaultFireRateVariableKey,
                        out var fireRateValue) &&
                    fireRateValue > 0f)
                {
                    fireRate = fireRateValue;
                }

                if (EnvironmentVariableTables.TryGetFloat(
                        PlayerDefaultMissileCountVariableKey,
                        out var projectileCountValue) &&
                    projectileCountValue >= 1f)
                {
                    projectileCount = Mathf.Max(1, Mathf.RoundToInt(projectileCountValue));
                }
            }

            originalHealth = maxHealth;
            originalDamage = attackDamage;
            originalMoveSpeed = moveSpeed;
            currentForwardMoveSpeed = moveSpeed;
            resolvedDefaultFireRate = fireRate;
            resolvedDefaultProjectileCount = projectileCount;
            resolvedDefaultMissileSpeed = missileSpeed;
            resolvedDefaultMissileDuration = missileDuration;

            BulletScript.ConfigureMissileDefaults(
                resolvedDefaultMissileSpeed,
                resolvedDefaultMissileDuration);
            characterDefaultsInitialized = true;
        }





    }
}









