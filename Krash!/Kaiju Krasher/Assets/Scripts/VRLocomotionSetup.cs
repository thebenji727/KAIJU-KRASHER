using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// One-stop VR rig setup for XR Interaction Toolkit 2.6.x (action based). Works with the scripts alone:
/// no .inputactions asset and no Inspector wiring needed.
///
/// At runtime (Awake, before other scripts' Start) it:
///  1. Finds the XR Origin, assigns its Camera if missing, adds a CharacterController if missing.
///  2. Enables the LocomotionSystem (adds one if missing).
///  3. Gives the HMD TrackedPoseDriver and both ActionBasedControllers real Input System bindings.
///  4. MOVE: left trackpad (Vive wand) / left thumbstick (Quest, Index),
///     head-relative, strafe on, gravity on (ActionBasedContinuousMoveProvider + CharacterControllerDriver).
///  5. TURN: right trackpad / right thumbstick (snap turn, or smooth turn from a growth stage on).
///  6. TELEPORT: trigger on either hand -> VRTriggerTeleporter (arc + reticle, release to teleport onto any
///     upward-facing collider, e.g. the city ground or rooftops).
///     (Without a headset, the existing DesktopLocomotion script still gives WASD + mouse look.)
///  7. Disables the XRI teleport components, the old Locomotion_Pest/Menace/Titan objects and the SteamVR
///     Interaction System teleport components (TeleportArea etc.). Nothing is deleted.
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
    [Tooltip("Left trackpad/stick moves. Turn this off to move with the right hand instead.")]
    public bool moveWithLeftHand = true;
    [Tooltip("Also allow the right trackpad/stick to move (then it can no longer turn).")]
    public bool moveWithRightHand = false;
    [Tooltip("Ignore tiny trackpad/stick values when moving.")]
    [Range(0f, 0.5f)] public float stickDeadzone = 0.15f;

    [Header("Turning (on the other hand)")]
    public bool useContinuousTurn = false;
    public float snapTurnAmount = 45f;
    public float continuousTurnSpeed = 90f;
    [Tooltip("The thumb must be this far from the trackpad centre before it turns (a Vive thumb resting on the pad will not spin you).")]
    [Range(0f, 0.9f)] public float turnDeadzone = 0.5f;

    [Header("Teleport (trigger)")]
    [Tooltip("Disables the old XRI TeleportationProvider / TeleportationArea / TeleportationAnchor components (the trigger teleporter below replaces them).")]
    public bool disableTeleportation = true;
    [Tooltip("Pull the trigger to aim an arc, release to teleport.")]
    public bool enableTriggerTeleport = true;
    public bool teleportWithLeftHand = true;
    public bool teleportWithRightHand = true;
    [Tooltip("Arc launch speed at rig scale 1 (about 10 = 10-12 m range). Range also grows with the rig's scale.")]
    public float teleportArcVelocity = 10f;
    [Tooltip("Steepest ground you can teleport onto, in degrees.")]
    [Range(0f, 89f)] public float teleportMaxSlope = 40f;

    [Header("Conflicts")]
    [Tooltip("Disable SteamVR Interaction System teleport components (Teleport/TeleportArea/TeleportPoint) in the scene.")]
    public bool disableSteamVRComponents = true;

    public ActionBasedContinuousMoveProvider MoveProvider { get; private set; }
    public ActionBasedSnapTurnProvider SnapTurnProvider { get; private set; }
    public ActionBasedContinuousTurnProvider ContinuousTurnProvider { get; private set; }
    public VRTriggerTeleporter LeftTeleporter { get; private set; }
    public VRTriggerTeleporter RightTeleporter { get; private set; }

    const string k_ProviderObjectName = "Locomotion_Continuous (VRLocomotionSetup)";

    float m_TeleportRangeMultiplier = 1f;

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

        // --- Retire conflicting locomotion --------------------------------------------------------------
        DisableLegacyLocomotion(originGO.transform);
        if (disableSteamVRComponents)
            DisableSteamVRComponents();

        // --- Input: HMD + controllers -----------------------------------------------------------------
        ConfigureHmdTracking();
        ConfigureControllers(originGO.transform);

        // --- Providers --------------------------------------------------------------------------------
        BuildProviders(originGO.transform, system);
        BuildTeleporters(originGO.transform);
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

    // SteamVR Interaction System teleport components (Teleport, TeleportArea, TeleportPoint, ...). The scene's two
    // TeleportArea objects throw a NullReferenceException in Start because there is no SteamVR Teleporting prefab.
    // Only these components are disabled (objects, meshes and colliders stay, so they are still teleport targets).
    // Matched by name, so this compiles even if the SteamVR folder is deleted later.
    static void DisableSteamVRComponents()
    {
        int count = 0;
        foreach (var mb in FindObjectsOfType<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            var type = mb.GetType();
            if (type.Namespace != "Valve.VR.InteractionSystem" || !type.Name.StartsWith("Teleport")) continue;
            mb.enabled = false;
            count++;
        }
        if (count > 0)
            Debug.Log($"[VRLocomotionSetup] Disabled {count} SteamVR Interaction System teleport component(s); trigger teleport uses VRTriggerTeleporter.");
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

        // ----- Move: left trackpad (Vive wand) / left thumbstick (Quest, Index) -----
        var move = go.AddComponent<ActionBasedContinuousMoveProvider>();
        move.system = system;
        move.moveSpeed = moveSpeed;
        move.enableStrafe = enableStrafe;
        move.enableFly = false;
        move.useGravity = useGravity;
        move.gravityApplicationMode = ContinuousMoveProviderBase.GravityApplicationMode.AttemptingMove;
        move.forwardSource = xrCamera != null ? xrCamera.transform : null;   // head-relative

        move.leftHandMoveAction = moveWithLeftHand ? Stick("Left Hand Move", "LeftHand", stickDeadzone) : Empty("Left Hand Move");
        move.rightHandMoveAction = moveWithRightHand ? Stick("Right Hand Move", "RightHand", stickDeadzone) : Empty("Right Hand Move");
        MoveProvider = move;

        // Resizes the CharacterController capsule to the player's real height before every move.
        go.AddComponent<CharacterControllerDriver>();   // finds the move provider on this GameObject

        // ----- Turn on the other hand (bigger dead zone so a resting Vive thumb does not turn you) -----
        var snap = go.AddComponent<ActionBasedSnapTurnProvider>();
        snap.system = system;
        snap.turnAmount = snapTurnAmount;
        snap.enableTurnLeftRight = true;
        snap.enableTurnAround = false;
        snap.leftHandSnapTurnAction = moveWithLeftHand ? Empty("Left Hand Snap Turn") : Stick("Left Hand Snap Turn", "LeftHand", turnDeadzone);
        snap.rightHandSnapTurnAction = moveWithRightHand ? Empty("Right Hand Snap Turn") : Stick("Right Hand Snap Turn", "RightHand", turnDeadzone);
        SnapTurnProvider = snap;

        var cont = go.AddComponent<ActionBasedContinuousTurnProvider>();
        cont.system = system;
        cont.turnSpeed = continuousTurnSpeed;
        cont.leftHandTurnAction = moveWithLeftHand ? Empty("Left Hand Turn") : Stick("Left Hand Turn", "LeftHand", turnDeadzone);
        cont.rightHandTurnAction = moveWithRightHand ? Empty("Right Hand Turn") : Stick("Right Hand Turn", "RightHand", turnDeadzone);
        ContinuousTurnProvider = cont;

        SetContinuousTurn(useContinuousTurn);
        go.SetActive(true);
    }

    void BuildTeleporters(Transform origin)
    {
        if (!enableTriggerTeleport)
            return;

        foreach (var c in origin.GetComponentsInChildren<ActionBasedController>(true))
        {
            string hand = GuessHand(c.transform);
            if (hand == null) continue;
            bool left = hand == "LeftHand";
            if (left && !teleportWithLeftHand) continue;
            if (!left && !teleportWithRightHand) continue;

            var tp = c.GetComponent<VRTriggerTeleporter>();
            if (tp == null) tp = c.gameObject.AddComponent<VRTriggerTeleporter>();
            tp.arcVelocity = teleportArcVelocity;
            tp.maxSlope = teleportMaxSlope;
            tp.rangeMultiplier = m_TeleportRangeMultiplier;
            tp.Initialize(left ? VRTriggerTeleporter.Hand.Left : VRTriggerTeleporter.Hand.Right, xrOrigin, xrCamera);

            if (left) LeftTeleporter = tp; else RightTeleporter = tp;
        }

        if (LeftTeleporter == null && RightTeleporter == null)
            Debug.LogWarning("[VRLocomotionSetup] No Left/Right ActionBasedController found under the XR Origin, so trigger teleport is not available.", this);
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

    /// <summary>Extra teleport range on top of the rig-scale growth (1 = size only).</summary>
    public void SetTeleportRangeMultiplier(float multiplier)
    {
        m_TeleportRangeMultiplier = Mathf.Max(0.01f, multiplier);
        if (LeftTeleporter != null) LeftTeleporter.rangeMultiplier = m_TeleportRangeMultiplier;
        if (RightTeleporter != null) RightTeleporter.rangeMultiplier = m_TeleportRangeMultiplier;
    }

    // ------------------------------------------------------------------------------------------------
    // Input helpers
    // ------------------------------------------------------------------------------------------------
    static InputActionProperty Stick(string name, string hand, float deadzone)
    {
        string h = "{" + hand + "}";
        string proc = "stickDeadzone(min=" + deadzone.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",max=0.95)";
        return Act(name, InputActionType.Value, "Vector2", proc,
            "<XRController>" + h + "/{Primary2DAxis}",      // generic: Vive trackpad, Quest/Index thumbstick
            "<ViveController>" + h + "/trackpad",           // Vive wand (OpenXR HTC Vive profile layout)
            "<OculusTouchController>" + h + "/thumbstick",  // Quest 2
            "<ValveIndexController>" + h + "/thumbstick",   // Index knuckles
            "<XRController>" + h + "/thumbstick",           // OpenVR generic names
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
