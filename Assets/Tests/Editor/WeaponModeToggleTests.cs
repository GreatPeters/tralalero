#if UNITY_EDITOR
using System;
using System.Reflection;
using IndianOceanAssets.ShooterSurvival;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class WeaponModeToggleTests
{
    static string ExpectedCaption(bool rapid) => SelectedHudLayout.Korean ? (rapid ? "\uC5F0\uC0AC\n<size=64%>ON</size>" : "\uC6D0\uAC70\uB9AC") : (rapid ? "\uC5F0\uC0AC ON" : "\uC7A5\uAC70\uB9AC ON");
    // Preview scenes isolate fixture objects from the user's open gameplay scene.
    // The real Create factory and pointer callbacks are used; no test listener replaces SwitchMode.
    private sealed class Fixture : IDisposable
    {
        private readonly Scene scene;
        private readonly EventSystem previousEvents;
        private GameSpeedToggle speedToggle;
        public readonly EventSystem Events;
        public readonly CanvasScript Owner;
        public readonly PlayerScript Player;
        public readonly WeaponModeToggle Toggle;

        public Fixture()
        {
            scene = EditorSceneManager.NewPreviewScene();
            previousEvents = EventSystem.current;
            var events = NewObject("Mode test events");
            Events = events.AddComponent<EventSystem>();
            Events.pixelDragThreshold = 5;
            // EventSystem is not ExecuteAlways: EditMode does not register it through
            // OnEnable. Exercise that real callback before assigning current.
            InvokeLifecycle(Events, "OnEnable");
            EventSystem.current = Events;

            var canvasObject = NewObject("Mode test canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.SetActive(false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            Owner = canvasObject.AddComponent<CanvasScript>();
            Owner.enabled = false; // CanvasScript.Start requires a complete gameplay scene.
            Owner.pauseButton = NewObject("Pause", typeof(RectTransform), typeof(Image), typeof(Button));
            Owner.pauseButton.transform.SetParent(canvasObject.transform, false);
            var playerObject = NewObject("Mode test player");
            playerObject.SetActive(false);
            Player = playerObject.AddComponent<PlayerScript>();
            Toggle = WeaponModeToggle.Create(Owner, Player);
            canvasObject.SetActive(true);
            Toggle.gameObject.SetActive(true);
        }

        private GameObject NewObject(string name, params Type[] components)
        {
            var result = new GameObject(name, components);
            SceneManager.MoveGameObjectToScene(result, scene);
            return result;
        }

        public PointerEventData Pointer(int id = -1, Vector2? position = null)
            => new(Events)
            {
                pointerId = id,
                button = PointerEventData.InputButton.Left,
                position = position ?? new Vector2(900, 800),
                eligibleForClick = true,
                pointerPress = Toggle.gameObject,
                rawPointerPress = Toggle.gameObject,
                pointerEnter = Toggle.gameObject
            };

        public void Down(PointerEventData pointer)
        {
            Toggle.OnPointerEnter(pointer);
            Toggle.OnPointerDown(pointer);
        }

        public void Release(PointerEventData pointer)
        {
            Toggle.OnPointerUp(pointer);
            Toggle.OnPointerClick(pointer);
        }

        public void Tap(int id = -1)
        {
            var pointer = Pointer(id);
            Down(pointer);
            Release(pointer);
        }

        public GameSpeedToggle CreateSpeedToggle()
        {
            speedToggle = GameSpeedToggle.Create(Owner);
            speedToggle.gameObject.SetActive(true);
            // Unlike the Selectable-derived mode button, this plain MonoBehaviour
            // does not receive OnEnable in an EditMode test.
            InvokeLifecycle(speedToggle, "OnEnable");
            return speedToggle;
        }

        private static void InvokeLifecycle(Component target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"Missing production lifecycle callback: {target.GetType().Name}.{methodName}");
            method.Invoke(target, null);
        }

        public void Dispose()
        {
            try
            {
                if (speedToggle != null) InvokeLifecycle(speedToggle, "OnDisable");
                InvokeLifecycle(Events, "OnDisable");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                // Removing the fixture restores the original registration list. The
                // UGUI setter rejects null, so only reorder a real prior instance.
                if (previousEvents != null) EventSystem.current = previousEvents;
            }
        }
    }

    [Test]
    public void SuccessfulSwitchShowsTheFullColorWorkshopAttackBonusBadge()
    {
        using var f = new Fixture();
        var badge = f.Owner.transform.Find("Weapon swap attack buff").GetComponent<Image>();
        Assert.That(badge.gameObject.activeSelf, Is.False);
        f.Tap();
        Assert.That(badge.gameObject.activeSelf, Is.True);
        var icon = Resources.Load<Sprite>("UI/WeaponSwitchUpgrades/SwitchAttackBonus");
        Assert.That(icon, Is.Not.Null);
        Assert.That(badge.sprite, Is.SameAs(icon));
        Assert.That(badge.color, Is.EqualTo(Color.white));
        Assert.That(badge.raycastTarget, Is.False);
    }

    [Test]
    public void FactoryReusesOneTouchTargetAndKeepsLiveNativeInk()
    {
        using var f = new Fixture();
        Assert.That(WeaponModeToggle.Create(f.Owner, f.Player), Is.SameAs(f.Toggle));
        Assert.That(f.Owner.GetComponentsInChildren<WeaponModeToggle>(true).Length, Is.EqualTo(1));
        Assert.That(f.Toggle.navigation.mode, Is.EqualTo(Navigation.Mode.None));
        var art = f.Toggle.GetComponent<Image>();
        var longArt = Resources.Load<Sprite>("UI/WeaponModeR11/WeaponModeLongRange");
        var rapidArt = Resources.Load<Sprite>("UI/WeaponModeR11/WeaponModeRapidFire");
        Assert.That(longArt, Is.Not.Null, "Apply the exported PhotoCraft PNG and sprite importer before this test.");
        Assert.That(rapidArt, Is.Not.Null);
        if(!SelectedHudLayout.Korean)Assert.That(art.sprite, Is.SameAs(longArt));
        else Assert.That(f.Toggle.GetComponentsInChildren<ApprovedControlGraphic>(true),Has.Some.Matches<ApprovedControlGraphic>(g=>g.shape==ApprovedControlGraphic.Shape.TallFace));
        if(!SelectedHudLayout.Korean)Assert.That(art.type, Is.EqualTo(Image.Type.Simple));
        if(!SelectedHudLayout.Korean)Assert.That(art.preserveAspect, Is.True);
        Assert.That(art.raycastTarget, Is.True);
        Assert.That(f.Toggle.GetComponentInChildren<TMP_Text>().raycastTarget, Is.False);
        var caption = f.Toggle.GetComponentInChildren<TMP_Text>();
        var bakedFont = Resources.Load<TMP_FontAsset>("UI/WeaponModeR11/WeaponModeCaption SDF");
        Assert.That(bakedFont, Is.Not.Null, "R11's static caption asset must be imported with the code.");
        Assert.That(caption.font, Is.Not.Null);
        Assert.That(caption.fontSharedMaterial.mainTexture == caption.font.atlasTextures[0], Is.True,
            "Font override must not keep the old TextInk/Jua atlas.");
        f.Tap();
        if(!SelectedHudLayout.Korean)Assert.That(art.sprite, Is.SameAs(rapidArt));
        else
        {
            var workshop = f.Toggle.transform.Find("Workshop weapon glyph");
            if (workshop != null && workshop.gameObject.activeSelf)
                Assert.That(workshop.GetComponent<Image>().sprite, Is.Not.Null);
            else Assert.That(f.Toggle.transform.Find("Approved rapid bullets").gameObject.activeSelf, Is.True);
        }
    }

    [Test]
    public void TapPublishesExactlyOneModeChangeOnReleaseAndUpdatesCurrentCaption()
    {
        using var f = new Fixture();
        int changes = 0;
        f.Player.WeaponMode.Changed += () => changes++;
        var pointer = f.Pointer();
        Assert.That(f.Toggle.CurrentCaption, Is.EqualTo(ExpectedCaption(false)));
        f.Down(pointer);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        Assert.That(changes, Is.Zero, "Holding a button must not switch the mode.");
        f.Toggle.OnPointerUp(pointer);
        Assert.That(changes, Is.Zero, "Unity dispatches Click after Up.");
        f.Toggle.OnPointerClick(pointer);
        Assert.That(changes, Is.EqualTo(1));
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
        Assert.That(f.Toggle.CurrentCaption, Is.EqualTo(ExpectedCaption(true)));
        f.Toggle.OnPointerClick(pointer);
        Assert.That(changes, Is.EqualTo(1), "A release can be consumed only once.");
        for (int i = 0; i < 20; i++) f.Tap();
        Assert.That(changes, Is.EqualTo(1), "Fresh taps cannot bypass a cooling weapon.");
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
        Assert.That(f.Toggle.transform.Find("Weapon cooldown radial").gameObject.activeSelf, Is.True);
        f.Player.WeaponMode.AdvanceSwitchClock(5f);
        f.Tap();
        Assert.That(changes, Is.EqualTo(2));
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
    }

    [Test]
    public void FingerTapWithSmallMotionStillSwitchesExactlyOnce()
    {
        using var f = new Fixture();
        var pointer = f.Pointer(7);
        int changes = 0;
        f.Player.WeaponMode.Changed += () => changes++;
        f.Down(pointer);
        pointer.position += new Vector2(20, 0);
        f.Toggle.OnBeginDrag(pointer);
        f.Toggle.OnDrag(pointer);
        f.Release(pointer);
        f.Toggle.OnPointerClick(pointer);
        Assert.That(changes, Is.EqualTo(1), "A small finger shift inside the control must still count as one tap.");
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
    }

    [Test]
    public void FingerSwipeAndMouseDragStillCancelThePress()
    {
        using var f = new Fixture();
        foreach (int id in new[] { 7, -1 })
        {
            var pointer = f.Pointer(id);
            Vector2 start = pointer.position;
            f.Down(pointer);
            pointer.position += new Vector2(id >= 0 ? 100 : 20, 0);
            f.Toggle.OnBeginDrag(pointer);
            f.Toggle.OnDrag(pointer);
            pointer.position = start;
            f.Toggle.OnEndDrag(pointer);
            f.Release(pointer);
            Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        }
    }

    [Test]
    public void DraggingThenReturningInsideCannotTurnTheGestureIntoATap()
    {
        using var f = new Fixture();
        var pointer = f.Pointer();
        Vector2 start = pointer.position;
        f.Down(pointer);
        pointer.position += new Vector2(60, 0);
        f.Toggle.OnBeginDrag(pointer);
        f.Toggle.OnDrag(pointer);
        pointer.position = start;
        f.Toggle.OnEndDrag(pointer);
        f.Release(pointer);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        f.Tap();
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire), "A later fresh tap still works.");
    }

    [Test]
    public void ExitingAndReenteringTheButtonCancelsTheOriginalPress()
    {
        using var f = new Fixture();
        var pointer = f.Pointer();
        f.Down(pointer);
        f.Toggle.OnPointerExit(pointer);
        f.Toggle.OnPointerEnter(pointer);
        f.Release(pointer);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
    }

    [Test]
    public void SecondPointerCannotReplaceOrReleaseTheOwnedPress()
    {
        using var f = new Fixture();
        var first = f.Pointer(10);
        var second = f.Pointer(11, first.position + new Vector2(5, 0));
        f.Down(first);
        f.Down(second);
        f.Toggle.OnPointerExit(second);
        f.Release(second);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        f.Release(first);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire),
            "An unrelated pointer's exit and release must not cancel or consume the owner's valid tap.");
    }

    [Test]
    public void SecondPointerCannotRearmAPressThatWasCancelledByDragging()
    {
        using var f = new Fixture();
        var first = f.Pointer(3);
        f.Down(first);
        first.position += new Vector2(60, 0);
        f.Toggle.OnDrag(first);
        var second = f.Pointer(4, first.position);
        f.Down(second);
        f.Release(second);
        f.Release(first);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
    }

    [Test]
    public void DisabledPressAndOrphanReleaseCannotSwitchMode()
    {
        using var f = new Fixture();
        f.Release(f.Pointer());
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        f.Toggle.interactable = false;
        f.Tap();
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        f.Toggle.interactable = true;
        var pointer = f.Pointer();
        f.Down(pointer);
        f.Toggle.gameObject.SetActive(false);
        f.Toggle.gameObject.SetActive(true);
        f.Release(pointer);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        f.Tap();
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
    }

    [TestCase("OnApplicationFocus", false)]
    [TestCase("OnApplicationPause", true)]
    public void InterruptedPressCannotFireAfterResumeAndDoesNotBlockTheNextTap(string callback, bool interrupted)
    {
        using var f = new Fixture();
        var pointer = f.Pointer(8);
        f.Down(pointer);
        var method = typeof(WeaponModeToggle).GetMethod(callback,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        Assert.That(method, Is.Not.Null, "The custom pointer ownership must be cleared when the OS interrupts a held press.");
        method.Invoke(f.Toggle, new object[] { interrupted });
        method.Invoke(f.Toggle, new object[] { !interrupted });
        f.Release(pointer);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        f.Tap(9);
        Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
    }

    [Test]
    public void ReenabledUiResynchronizesWithTheActualModeAndNewPlayerStartsAtLongRange()
    {
        using (var f = new Fixture())
        {
            f.Tap();
            f.Toggle.gameObject.SetActive(false);
            f.Player.WeaponMode.Reset();
            f.Toggle.gameObject.SetActive(true);
            Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
            Assert.That(f.Toggle.CurrentCaption, Is.EqualTo(ExpectedCaption(false)));
            f.Tap();
        }
        using var reentered = new Fixture();
        Assert.That(reentered.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
        Assert.That(reentered.Toggle.CurrentCaption, Is.EqualTo(ExpectedCaption(false)));
    }

    [Test]
    public void ModeAndExistingX1X2ControlRemainIndependent()
    {
        float originalUserScale = GameSpeed.UserScale;
        float originalTimeScale = Time.timeScale;
        try
        {
            using var f = new Fixture();
            var speedToggle = f.CreateSpeedToggle();
            var speedCaption = speedToggle.GetComponentInChildren<TMP_Text>();
            GameSpeed.SetUserScale(GameSpeed.Fast);
            Assert.That(speedCaption.text, Is.EqualTo("X2"));
            Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.LongRange));
            f.Tap();
            Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
            Assert.That(GameSpeed.UserScale, Is.EqualTo(GameSpeed.Fast));
            Assert.That(speedCaption.text, Is.EqualTo("X2"));
            speedToggle.GetComponent<Button>().onClick.Invoke();
            Assert.That(GameSpeed.UserScale, Is.EqualTo(GameSpeed.Normal));
            Assert.That(speedCaption.text, Is.EqualTo("X1"));
            Assert.That(f.Player.WeaponMode.Mode, Is.EqualTo(WeaponFireMode.RapidFire));
            Assert.That(f.Toggle.CurrentCaption, Is.EqualTo(ExpectedCaption(true)));
        }
        finally
        {
            GameSpeed.SetUserScale(originalUserScale);
            Time.timeScale = originalTimeScale;
        }
    }

    [TestCase(1080, 2340, 1f, 0f)]
    [TestCase(1080, 2340, 1f, 430f)]
    [TestCase(1080, 1920, 1f, 0f)]
    [TestCase(1080, 1920, 1f, 430f)]
    [TestCase(1080, 1440, 1f, 0f)]
    [TestCase(1080, 1440, 1f, 430f)]
    [TestCase(1920, 1080, 1920f / 1080f, 0f)]
    [TestCase(1920, 1080, 1920f / 1080f, 430f)]
    public void CompleteHitTargetStaysAboveLowerGestureBandWhenSpacePermits(float width, float height, float scale, float dpi)
    {
        var safe = new Rect(0, 0, width, height);
        var rect = WeaponModeToggle.CalculateScreenRect(width, height, safe, scale, dpi);
        float reservedHeight = dpi > 0 ? dpi * 3.2f / 2.54f : height * .24f;
        AssertContained(rect, safe);
        Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(reservedHeight + 12f * scale - .01f),
            "The entire hit rectangle, not just the icon, must clear the reserved lower gesture region.");
        Assert.That(rect.width, Is.EqualTo(rect.height).Within(.01f));
    }

    [TestCase(1080, 2340, 1f, 0f)]
    [TestCase(1080, 2340, 1f, 430f)]
    [TestCase(1080, 1920, 1f, 0f)]
    [TestCase(1080, 1920, 1f, 430f)]
    [TestCase(1080, 1440, 1f, 0f)]
    [TestCase(1080, 1440, 1f, 430f)]
    [TestCase(1920, 1080, 1920f / 1080f, 0f)]
    [TestCase(1920, 1080, 1920f / 1080f, 430f)]
    public void NotchAndHomeInsetsKeepTheTargetSafeAndRespectThreePointTwoCentimetresWhereTheyFit(float width, float height, float scale, float dpi)
    {
        var safe = new Rect(24, 60, width - 48, height - 140);
        var rect = WeaponModeToggle.CalculateScreenRect(width, height, safe, scale, dpi);
        AssertContained(rect, safe);
        float reservedHeight = dpi > 0 ? dpi * 3.2f / 2.54f : height * .24f;
        float wantedBottom = safe.yMin + reservedHeight + 12f * scale;
        float highestBottom = safe.yMax - rect.height - 28f * scale;
        if (wantedBottom <= highestBottom)
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(wantedBottom - .01f));
        else
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(safe.yMax - 28f * scale + .01f),
                "When a physical 3.2cm band cannot fit, never move the control into unsafe screen pixels.");
    }

    private static void AssertContained(Rect rect, Rect safe)
    {
        Assert.That(float.IsNaN(rect.x) || float.IsNaN(rect.y) || float.IsInfinity(rect.width), Is.False);
        Assert.That(rect.width, Is.GreaterThan(0));
        Assert.That(rect.height, Is.GreaterThan(0));
        Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(safe.xMin - .01f));
        Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(safe.yMin - .01f));
        Assert.That(rect.xMax, Is.LessThanOrEqualTo(safe.xMax + .01f));
        Assert.That(rect.yMax, Is.LessThanOrEqualTo(safe.yMax + .01f));
    }
}
#endif
