using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using Device = UnityEngine.XR.InputDevice;
using Usage = UnityEngine.XR.CommonUsages;

// OpenXR is opt-in. No device initialization or extra input on the desktop path.
[DefaultExecutionOrder(-100)]
public sealed class MineXR : MonoBehaviour
{
    public struct Hand
    {
        public bool tracked, grip, trigger, primary, secondary;
        public Vector2 stick;
        public Pose pose;

        public static Hand Read(XRNode node)
        {
            Device device = InputDevices.GetDeviceAtXRNode(node);
            var hand = new Hand();
            hand.tracked = TryPose(device, out hand.pose);
            if (!hand.tracked) return hand;
            device.TryGetFeatureValue(Usage.primary2DAxis, out hand.stick);
            device.TryGetFeatureValue(Usage.primaryButton, out hand.primary);
            device.TryGetFeatureValue(Usage.secondaryButton, out hand.secondary);
            device.TryGetFeatureValue(Usage.gripButton, out hand.grip);
            device.TryGetFeatureValue(Usage.triggerButton, out hand.trigger);
            if (device.TryGetFeatureValue(Usage.grip, out float squeeze)) hand.grip |= squeeze > .65f;
            if (device.TryGetFeatureValue(Usage.trigger, out float pull)) hand.trigger |= pull > .75f;
            return hand;
        }
    }

    public static bool Running { get; private set; }
    public static Hand Left { get; private set; }
    public static Hand Right { get; private set; }
    public static bool JumpPressed { get; private set; }
    public static bool CanPlay { get; private set; }
    public static bool HeadTracked { get; private set; }
    public static Pose Head { get; private set; }
    public static bool FloorOrigin { get; private set; }
    private XRManagerSettings manager;
    public static bool Starting { get; private set; }
    private bool heldTrigger, heldPrimary, heldPause, heldMenu, navHeld;
    private Camera menuCamera;
    private Pose menuOrigin;
    private Vector3 menuCenter;
    private bool menuCalibrated;
    private string status;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Starting = Running = HeadTracked = CanPlay = JumpPressed = FloorOrigin = false;
        Left = Right = default;
        var session = new GameObject("MineVR OpenXR").AddComponent<MineXR>();
        DontDestroyOnLoad(session.gameObject);
        if (!Application.isBatchMode && System.Array.Exists(System.Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-vr", System.StringComparison.OrdinalIgnoreCase)))
            session.StartCoroutine(session.StartVR());
    }

    private IEnumerator StartVR()
    {
        Starting = true;
        status = "OpenXR ...";
        yield return null;
        manager = XRGeneralSettings.Instance?.Manager;
        if (manager != null)
        {
            if (manager.activeLoader == null) yield return manager.InitializeLoader();
            if (manager.activeLoader != null)
            {
                manager.StartSubsystems();
                var display = manager.activeLoader.GetLoadedSubsystem<XRDisplaySubsystem>();
                var input = manager.activeLoader.GetLoadedSubsystem<XRInputSubsystem>();
                float timeout = Time.realtimeSinceStartup + 8f;
                while (display != null && input != null && Time.realtimeSinceStartup < timeout &&
                       (!display.running || !TryPose(InputDevices.GetDeviceAtXRNode(XRNode.Head), out _)))
                    yield return null;
                if (display != null && display.running && input != null &&
                    TryPose(InputDevices.GetDeviceAtXRNode(XRNode.Head), out _))
                {
                    input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                    FloorOrigin = (input.GetTrackingOriginMode() & TrackingOriginModeFlags.Floor) != 0;
                    Running = true;
                    status = null;
                }
            }
        }
        if (!Running)
        {
            Shutdown();
            status = "OpenXR unavailable  |  Desktop mode  |  F8 retry";
            Debug.LogWarning(status);
        }
        Starting = false;
    }

    private void Shutdown()
    {
        Running = false;
        if (manager != null && manager.isInitializationComplete) manager.DeinitializeLoader();
        manager = null;
    }

    private void OnDestroy() => Shutdown();

    private void OnGUI()
    {
        if (Running || SceneManager.GetActiveScene().name != "MainMenu") return;
        GUI.Label(new Rect(16, Screen.height - 38, 470, 30), status ?? "F8   |   PC VR  (OpenXR)");
    }

    private static bool TryPose(Device device, out Pose pose)
    {
        pose = Pose.identity;
        return device.isValid && device.TryGetFeatureValue(Usage.isTracked, out bool tracked) && tracked &&
            device.TryGetFeatureValue(Usage.devicePosition, out pose.position) &&
            device.TryGetFeatureValue(Usage.deviceRotation, out pose.rotation);
    }

    public static void Pulse(XRNode node)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        if (device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse && caps.numChannels > 0)
            device.SendHapticImpulse(0, .45f, .055f);
    }

    private static bool Press(bool current, ref bool previous)
    {
        bool edge = current && !previous;
        previous = current;
        return edge;
    }

    private void Update()
    {
        bool menu = SceneManager.GetActiveScene().name == "MainMenu";
        if (!Running)
        {
            if (!Starting && menu && Keyboard.current?.f8Key.wasPressedThisFrame == true)
                StartCoroutine(StartVR());
            return;
        }

        bool previouslyTracked = HeadTracked;
        HeadTracked = TryPose(InputDevices.GetDeviceAtXRNode(XRNode.Head), out Pose head);
        Head = head;
        Left = Hand.Read(XRNode.LeftHand);
        Right = Hand.Read(XRNode.RightHand);
        CanPlay = JumpPressed = false;
        bool confirm = Press(Right.trigger || Left.trigger, ref heldTrigger);
        bool primary = Press(Right.primary, ref heldPrimary);
        bool pause = Press(Right.secondary, ref heldPause);
        bool rescue = Press(Left.primary, ref heldMenu);
        if (!HeadTracked)
        {
            if (previouslyTracked && !menu) GameManager.Instance.Pause();
            return;
        }

        if (menu)
        {
            UpdateMenu(head);
            Navigate(confirm || primary);
            return;
        }

        var game = GameManager.Instance;
        if (ShopUI.ConsumesInput || TutorialCompleteUI.ConsumesInput || game.State == GameState.Victory)
        {
            if (ShopUI.IsOpen && pause) ShopUI.Instance.Close();
            else Navigate(confirm || primary);
            return;
        }
        if (game.State == GameState.Paused)
        {
            if (rescue) Object.FindAnyObjectByType<PlayerController>()?.ReturnToSpawn();
            if (pause || primary || rescue) game.Resume();
            return;
        }
        if (game.State != GameState.Playing) return;
        if (pause) { game.Pause(); return; }
        if (confirm && Machine.Nearby != null)
        {
            Machine.Nearby.Interact();
            return;
        }
        JumpPressed = primary;
        CanPlay = true;
    }

    private void UpdateMenu(Pose head)
    {
        var camera = Camera.main;
        if (camera == null) return;
        if (menuCamera != camera)
        {
            menuCamera = camera;
            menuCalibrated = false;
            menuOrigin = new Pose(camera.transform.position, camera.transform.rotation);
            foreach (var canvas in Object.FindObjectsByType<Canvas>())
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1.5f;
            }
        }
        if (!menuCalibrated) { menuCenter = head.position; menuCalibrated = true; }
        camera.transform.SetPositionAndRotation(menuOrigin.position + menuOrigin.rotation * (head.position - menuCenter),
            menuOrigin.rotation * head.rotation);
    }

    private void Navigate(bool confirm)
    {
        var system = EventSystem.current;
        if (system == null) return;
        var selected = system.currentSelectedGameObject;
        var button = selected != null ? selected.GetComponent<Selectable>() : null;
        if (button == null || !button.isActiveAndEnabled || !button.IsInteractable()) return;
        Vector2 axis = Left.stick;
        if (axis.magnitude < .35f) navHeld = false;
        if (!navHeld && axis.magnitude > .7f)
        {
            navHeld = true;
            var next = Mathf.Abs(axis.x) > Mathf.Abs(axis.y)
                ? (axis.x > 0 ? button.FindSelectableOnRight() : button.FindSelectableOnLeft())
                : (axis.y > 0 ? button.FindSelectableOnUp() : button.FindSelectableOnDown());
            if (next != null) next.Select();
        }
        else if (confirm)
            ExecuteEvents.Execute(selected, new BaseEventData(system), ExecuteEvents.submitHandler);
    }
}
