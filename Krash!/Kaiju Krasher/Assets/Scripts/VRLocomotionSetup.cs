using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// One-stop VR rig setup for XR Interaction Toolkit 2.6.x (action based).
///
/// What it does at runtime (Awake, before any other script's Start):
///  1. Finds the XR Origin, assigns its Camera if missing, makes sure a CharacterController exists.
///  2. Enables the LocomotionSystem (adds one if missing) and points it at the XR Origin.
///  3. Gives the HMD TrackedPoseDriver and both ActionBasedControllers real Input System bindings
///     (they were serialized with EMPTY bindings, so XRI never received any input).
///  4. Creates ONE ActionBasedContinuousMoveProvider (left thumbstick / Vive trackpad, strafe on,
///     gravity on, head-relative via the camera) + CharacterControllerDriver, plus snap turn and
///     continuous turn providers on the RIGHT stick / trackpad.
///  5. Disables every XRI TeleportationProvider / TeleportationArea / TeleportationAnchor and the old
///     per-stage Locomotion_Pest / Locomotion_Menace / Locomotion_Titan objects (disabled, not deleted).
///
/// All bindings are built in code so no .inputactions asset has to be assigned in the Inspector.
/// </summary>
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public class VRLocomotionSetup : MonoBehaviour
{
    [Header("References (auto-found if left empty)")]
    public XROrigin xrOrigin;
    public Camera xrCamera;

    [Header("Continuous move")]
    [Tooltip("Metres per second at rig scale 1. XRI multiplies this by the rig's scale, so growth already makes the kaiju faster.")]
    public float moveSpeed = 3f;
    public bool enableStrafe = true;
    public bool useGravity = true;
    [Tooltip("Left stick/trackpad moves. Turn this off to move with the right hand instead.")]
    public bool moveWithLeftHand = true;
    [Tooltip("Also allow the right stick to move (then it can no longer turn).")]
    public bool moveWithRightHand = false;
    [Tooltip("Ignore tiny stick/trackpad values.")]
    [Range(0f, 0.5f)] public float stickDeadzone = 0.15f;

    [Header("Turning (on the other hand)")]
    public bool useContinuousTurn = false;
    public float snapTurnAmount = 45f;
    public float continuousTurnSpeed = 90f;

    [Header("Teleport")]
    public bool disableTeleportation = true;

    public ActionBasedContinuousMoveProvider MoveProvider { get; private set; }
    public ActionBasedSnapTurnProvider SnapTurnProvider { get; private set; }
    public ActionBasedContinuousTurnProvider ContinuousTurnProvider { get; private set; }

    const string k_ProviderObjectName = "Locomotion_Continuous (VRLocomotionSetup)";

    // Auto-create the component if someone forgets to put it in the scene.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureExists()
    {
        if (FindObjectOfType<VRLocomotionSetup>(true) != null)
            return;
        var origin = FindObjectOfType<XROrigin>(true);
        if (origin != null)
            origin.gameObject.AddComponent<VRLocomotionSetup>();
    }

    void Awake()
    {
        if (xrOrigin == null)
            xrOrigin = GetComponent<XROrigin>();
        if (xrOrigin == null)
            xrOrigin = FindObjectOfType<XROrigin>(true);
        if (xrOrigin == null)
        {
            Debug.LogError("[VRLocomotionSetup] No XROrigin found; VR locomotion not configured.", this);
            return;
        }

        // --- Camera ---------------------------------------------------------------------------------
        if (xrCamera == null) xrCamera = xrOrigin.Camera;
        if (xrCamera == null) xrCamera = xrOrigin.GetComponentInChildren<Camera>(true);
        if (xrCamera == null) xrCamera = Camera.main;
        if (xrOrigin.Camera == null) xrOrigin.Camera = xrCamera;

        var originGO = xrOrigin.Origin != null ? xrOrigin.Origin : xrOrigin.gameObject;

        // --- CharacterController (collision + gravity) -------------------------------------------------
        if (originGO.GetComponent<CharacterController>() == null)
            originGO.AddComponent<CharacterController>();

        // --- Locomotion system ------------------------------------------------------------------------
        var system = originGO.GetComponentInChildren<LocomotionSystem>(true);
        if (system == null) system = FindObjectOfType<LocomotionSystem>(true);
        if (system == null) system = originGO.AddComponent<LocomotionSystem>();
        system.xrOrigin = xrOrigin;
        system.enabled = true;

        // --- Retire the old per-stage / teleport locomotion ---------------------------------------------
        DisableLegacyLocomotion(originGO.transform);

        // --- Input: HMD + controllers -----------------------------------------------------------------
        ConfigureHmdTracking();
        ConfigureControllers(originGO.transform);

        // --- Providers --------------------------------------------------------------------------------
        BuildProviders(originGO.transform, system);
    }

    // ------------------------------------------------------------------------------------------------
    void DisableLegacyLocomotion(Transform origin)
    {
        // Old stage objects: Pest = snap turn + teleport, Menace = snap + move, Titan = continuous turn + move.
        // They all have empty input bindings and would fight the new providers, so switch them off.
        foreach (var t in origin.GetComponentsInChildren<Transform>(true))
        {
            if (t != origin && t.name.StartsWith("Locomotion_") && t.name != k_ProviderObjectName)
                t.gameObject.SetActive(false);
        }

        if (!disableTeleportation)
            return;

        foreach (var p in FindObjectsOfType<TeleportationProvider>(true)) p.enabled = false;
        foreach (var a in FindObjectsOfType<BaseTeleportationInteractable>(true)) a.enabled = false;
    }

    void ConfigureHmdTracking()
    {
        if (xrCamera == null) return;
        var driver = xrCamera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
        if (driver == null)
            driver = xrCamera.gameObject.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();

        var pos = new InputAction("HMD Position", InputActionType.Value, expectedControlType: "Vector3");
        pos.AddBinding("<XRHMD>/centerEyePosition");
        pos.AddBinding("<XRHMD>/devicePosition");
        var rot = new InputAction("HMD Rotation", InputActionType.Value, expectedControlType: "Quaternion");
        rot.AddBinding("<XRHMD>/centerEyeRotation");
        rot.AddBinding("<XRHMD>/deviceRotation");
        var state = new InputAction("HMD Tracking State", InputActionType.Value, expectedControlType: "Integer");
        state.AddBinding("<XRHMD>/trackingState");

        pos.Enable(); rot.Enable(); state.Enable();
        driver.positionInput = new InputActionProperty(pos);
        driver.rotationInput = new InputActionProperty(rot);
        driver.trackingStateInput = new InputActionProperty(state);
    }

    void ConfigureControllers(Transform origin)
    {
        foreach (var c in origin.GetComponentsInChildren<ActionBasedController>(true))
        {
            string hand = GuessHand(c.transform);
            if (hand == null)
            {
                Debug.LogWarning($"[VRLocomotionSetup] Could not tell if '{c.name}' is the left or right controller (put 'Left'/'Right' in its name); skipping its input bindings.", c);
                continue;
            }

            string h = "{" + hand + "}";
            string x = "<XRController>" + h;

            c.positionAction = Act("Position", InputActionType.Value, "Vector3", null, x + "/devicePosition");
            c.rotationAction = Act("Rotation", InputActionType.Value, "Quaternion", null, x + "/deviceRotation");
            c.trackingStateAction = Act("Tracking State", InputActionType.Value, "Integer", null, x + "/trackingState");

            // Grip = select, trigger = activate + UI press (XRI Default Input Actions layout).
            c.selectAction = Act("Select", InputActionType.Button, null, null, x + "/{GripButton}", x + "/gripPressed");
            c.selectActionValue = Act("Select Value", InputActionType.Value, "Axis", null, x + "/{Grip}", x + "/grip");
            c.activateAction = Act("Activate", InputActionType.Button, null, null, x + "/{TriggerButton}", x + "/triggerPressed");
            c.activateActionValue = Act("Activate Value", InputActionType.Value, "Axis", null, x + "/{Trigger}", x + "/trigger");
            c.uiPressAction = Act("UI Press", InputActionType.Button, null, null, x + "/{TriggerButton}", x + "/triggerPressed");
            c.uiPressActionValue = Act("UI Press Value", InputActionType.Value, "Axis", null, x + "/{Trigger}", x + "/trigger");
            c.hapticDeviceAction = Act("Haptic Device", InputActionType.PassThrough, null, null, x + "/{Haptic}");
        }
    }

    static string GuessHand(Transform t)
    {
        for (var p = t; p != null; p = p.parent)
        {
            string n = p.name.ToLowerInvariant();
            if (n.Contains("left")) return "LeftHand";
            if (n.Contains("right")) return "RightHand";
        }
        return null;
    }

    void BuildProviders(Transform origin, LocomotionSystem system)
    {
        // Re-use if Awake runs twice (domain reload off etc.).
        var existing = origin.Find(k_ProviderObjectName);
        if (existing != null) Destroy(existing.gameObject);

        var go = new GameObject(k_ProviderObjectName);
        go.SetActive(false);                       // keep Awake/OnEnable from running until fully configured
        go.transform.SetParent(origin, false);

        // ----- Move: left thumbstick (Quest) / left trackpad (Vive wand) -----
        var move = go.AddComponent<ActionBasedContinuousMoveProvider>();
        move.system = system;
        move.moveSpeed = moveSpeed;
        move.enableStrafe = enableStrafe;
        move.enableFly = false;
        move.useGravity = useGravity;
        move.gravityApplicationMode = ContinuousMoveProviderBase.GravityApplicationMode.AttemptingMove;
        move.forwardSource = xrCamera != null ? xrCamera.transform : null;   // head-relative
        move.leftHandMoveAction = moveWithLeftHand ? Stick("Left Hand Move", "LeftHand") : Empty("Left Hand Move");
        move.rightHandMoveAction = moveWithRightHand ? Stick("Right Hand Move", "RightHand") : Empty("Right Hand Move");
        MoveProvider = move;

        // Resizes the CharacterController capsule to the player's real height before every move.
        go.AddComponent<CharacterControllerDriver>();   // finds the move provider on this GameObject in Awake

        // ----- Turn on the other hand -----
        var snap = go.AddComponent<ActionBasedSnapTurnProvider>();
        snap.system = system;
        snap.turnAmount = snapTurnAmount;
        snap.enableTurnLeftRight = true;
        snap.enableTurnAround = false;
        snap.leftHandSnapTurnAction = moveWithLeftHand ? Empty("Left Hand Snap Turn") : Stick("Left Hand Snap Turn", "LeftHand");
        snap.rightHandSnapTurnAction = moveWithRightHand ? Empty("Right Hand Snap Turn") : Stick("Right Hand Snap Turn", "RightHand");
        SnapTurnProvider = snap;

        var cont = go.AddComponent<ActionBasedContinuousTurnProvider>();
        cont.system = system;
        cont.turnSpeed = continuousTurnSpeed;
        cont.leftHandTurnAction = moveWithLeftHand ? Empty("Left Hand Turn") : Stick("Left Hand Turn", "LeftHand");
        cont.rightHandTurnAction = moveWithRightHand ? Empty("Right Hand Turn") : Stick("Right Hand Turn", "RightHand");
        ContinuousTurnProvider = cont;

        SetContinuousTurn(useContinuousTurn);
        go.SetActive(true);
    }

    // ------------------------------------------------------------------------------------------------
    // Public API (used by KaijuLocomotionManager when the kaiju grows)
    // ------------------------------------------------------------------------------------------------
    public void SetMoveSpeed(float metersPerSecond)
    {
        moveSpeed = metersPerSecond;
        if (MoveProvider != null) MoveProvider.moveSpeed = metersPerSecond;
    }

    public void SetContinuousTurn(bool continuous)
    {
        useContinuousTurn = continuous;
        if (SnapTurnProvider != null) SnapTurnProvider.enabled = !continuous;
        if (ContinuousTurnProvider != null) ContinuousTurnProvider.enabled = continuous;
    }

    // ------------------------------------------------------------------------------------------------
    // Input helpers
    // ------------------------------------------------------------------------------------------------
    InputActionProperty Stick(string name, string hand)
    {
        string h = "{" + hand + "}";
        string proc = $"stickDeadzone(min={stickDeadzone.ToString(System.Globalization.CultureInfo.InvariantCulture)},max=0.95)";
        return Act(name, InputActionType.Value, "Vector2", proc,
            "<XRController>" + h + "/{Primary2DAxis}",      // Quest thumbstick, Vive trackpad via generic XR layout
            "<OculusTouchController>" + h + "/thumbstick",  // Quest 2 (Oculus loader)
            "<ViveController>" + h + "/trackpad",           // Vive wand (OpenVR layout)
            "<HTCViveController>" + h + "/trackpad",        // Vive wand (OpenXR HTC Vive profile)
            "<WMRSpatialController>" + h + "/joystick",
            "<XRController>" + h + "/thumbstick",
            "<XRController>" + h + "/trackpad");
    }

    static InputActionProperty Empty(string name)
    {
        var a = new InputAction(name, InputActionType.Value, expectedControlType: "Vector2");
        return new InputActionProperty(a);
    }

    static InputActionProperty Act(string name, InputActionType type, string control, string processors, params string[] bindings)
    {
        var a = new InputAction(name, type, processors: processors, expectedControlType: control);
        foreach (var b in bindings) a.AddBinding(b);
        return new InputActionProperty(a);
    }
}
