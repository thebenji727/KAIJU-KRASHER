using UnityEngine;
using Unity.XR.CoreUtils;                     // XROrigin lives here in XRI 2.6
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Drop this on the XR Origin / PlayerRig GameObject.
/// Switches locomotion to continuous movement via controller thumbstick / trackpad
/// and disables teleport. Uses XRI 2.6 Device-based providers (no Input Actions asset required).
/// </summary>
public class VRLocomotionSetup : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] float moveSpeed = 3f;
    [SerializeField] bool enableStrafe = true;
    [SerializeField] bool useGravity = true;

    [Header("Turning")]
    [SerializeField] bool useContinuousTurn = false;
    [SerializeField] float continuousTurnSpeed = 90f;
    [SerializeField] float snapTurnAmount = 45f;

    [Header("Debug")]
    [SerializeField] bool disableTeleportOnStart = true;

    XROrigin xrOrigin;
    LocomotionSystem locomotionSystem;
    CharacterController characterController;
    Camera headCamera;

    void Awake()
    {
        xrOrigin = GetComponent<XROrigin>();
        if (xrOrigin == null)
        {
            Debug.LogError("[VRLocomotionSetup] No XROrigin found on this GameObject. Add the script to PlayerRig.", this);
            return;
        }

        // Ensure camera is assigned
        headCamera = xrOrigin.Camera;
        if (headCamera == null)
        {
            headCamera = GetComponentInChildren<Camera>();
            if (headCamera != null)
                xrOrigin.Camera = headCamera;
        }

        // CharacterController for collision / gravity
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
            characterController = gameObject.AddComponent<CharacterController>();

        characterController.height = 1.6f;
        characterController.radius = 0.25f;
        characterController.center = new Vector3(0f, 0.8f, 0f);

        // Locomotion System
        locomotionSystem = GetComponent<LocomotionSystem>();
        if (locomotionSystem == null)
            locomotionSystem = gameObject.AddComponent<LocomotionSystem>();

        locomotionSystem.enabled = true;
        if (locomotionSystem.xrOrigin == null)
            locomotionSystem.xrOrigin = xrOrigin;

        SetupContinuousMove();
        SetupTurn();

        if (disableTeleportOnStart)
            DisableTeleport();
    }

    void SetupContinuousMove()
    {
        foreach (var p in GetComponents<DeviceBasedContinuousMoveProvider>())
            p.enabled = false;

        var move = gameObject.AddComponent<DeviceBasedContinuousMoveProvider>();
        move.system = locomotionSystem;
        move.moveSpeed = moveSpeed;
        move.enableStrafe = enableStrafe;
        move.enableFly = false;
        move.useGravity = useGravity;
        move.gravityApplicationMode = ContinuousMoveProviderBase.GravityApplicationMode.Immediately;
        move.forwardSource = headCamera != null ? headCamera.transform : transform;

        // Primary 2D Axis = thumbstick / trackpad
        move.inputBinding = DeviceBasedContinuousMoveProvider.InputAxes.Primary2DAxis;
        move.enabled = true;

        Debug.Log("[VRLocomotionSetup] Continuous move enabled (Primary 2D Axis).", this);
    }

    void SetupTurn()
    {
        foreach (var p in GetComponents<DeviceBasedSnapTurnProvider>())
            p.enabled = false;
        foreach (var p in GetComponents<DeviceBasedContinuousTurnProvider>())
            p.enabled = false;

        if (useContinuousTurn)
        {
            var turn = gameObject.AddComponent<DeviceBasedContinuousTurnProvider>();
            turn.system = locomotionSystem;
            turn.turnSpeed = continuousTurnSpeed;
            turn.inputBinding = DeviceBasedContinuousTurnProvider.InputAxes.Primary2DAxis;
            turn.enabled = true;
            Debug.Log("[VRLocomotionSetup] Continuous turn enabled.", this);
        }
        else
        {
            var snap = gameObject.AddComponent<DeviceBasedSnapTurnProvider>();
            snap.system = locomotionSystem;
            snap.turnAmount = snapTurnAmount;
            snap.enableTurnLeftRight = true;
            snap.enableTurnAround = false;
            snap.turnUsage = DeviceBasedSnapTurnProvider.InputAxes.Primary2DAxis;
            snap.enabled = true;
            Debug.Log("[VRLocomotionSetup] Snap turn enabled.", this);
        }
    }

    void DisableTeleport()
    {
        var teleports = GetComponentsInChildren<TeleportationProvider>(true);
        foreach (var t in teleports)
        {
            t.enabled = false;
            Debug.Log($"[VRLocomotionSetup] Disabled TeleportationProvider on {t.gameObject.name}", t);
        }

        string[] oldNames = { "Locomotion_Pest", "Locomotion_Menace", "Locomotion_Titan" };
        foreach (string name in oldNames)
        {
            var obj = GameObject.Find(name);
            if (obj != null)
            {
                obj.SetActive(false);
                Debug.Log($"[VRLocomotionSetup] Deactivated {name}", obj);
            }
        }
    }
}
