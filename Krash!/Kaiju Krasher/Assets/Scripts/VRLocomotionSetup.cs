using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using System.Collections.Generic;

/// <summary>
/// Continuous movement on Vive trackpad that requires a firm press.
/// Turning is done by physically rotating your body/head.
/// Drop on PlayerRig. XRI 2.6 Device-based.
/// </summary>
public class VRLocomotionSetup : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] float moveSpeed = 3f;
    [SerializeField] bool enableStrafe = true;
    [SerializeField] bool useGravity = true;

    [Header("Press Sensitivity")]
    [Tooltip("Higher = must push harder toward the edge of the trackpad. 0.5–0.7 recommended.")]
    [Range(0f, 0.9f)]
    [SerializeField] float deadzoneMin = 0.55f;

    XROrigin xrOrigin;
    LocomotionSystem locomotionSystem;
    CharacterController characterController;
    Camera headCamera;

    void Awake()
    {
        xrOrigin = GetComponent<XROrigin>();
        if (xrOrigin == null)
        {
            Debug.LogError("[VRLocomotionSetup] No XROrigin on this object.");
            return;
        }

        // Force camera assignment if missing
        headCamera = xrOrigin.Camera;
        if (headCamera == null)
        {
            headCamera = GetComponentInChildren<Camera>();
            if (headCamera != null)
                xrOrigin.Camera = headCamera;
        }

        characterController = GetComponent<CharacterController>();
        if (characterController == null)
            characterController = gameObject.AddComponent<CharacterController>();

        characterController.height = 1.8f;
        characterController.radius = 0.3f;
        characterController.center = new Vector3(0f, 0.9f, 0f);
        characterController.skinWidth = 0.08f;

        locomotionSystem = GetComponent<LocomotionSystem>();
        if (locomotionSystem == null)
            locomotionSystem = gameObject.AddComponent<LocomotionSystem>();

        locomotionSystem.enabled = true;
        locomotionSystem.xrOrigin = xrOrigin;

        SetupContinuousMove();
        DisableAllTurnProviders();
        DisableOldLocomotionObjects();

        Debug.Log("[VRLocomotionSetup] Ready — firm press on trackpad to move, turn by rotating your body.");
    }

    void SetupContinuousMove()
    {
        foreach (var p in GetComponents<DeviceBasedContinuousMoveProvider>())
            Destroy(p);

        var move = gameObject.AddComponent<DeviceBasedContinuousMoveProvider>();
        move.system = locomotionSystem;
        move.moveSpeed = moveSpeed;
        move.enableStrafe = enableStrafe;
        move.enableFly = false;
        move.useGravity = useGravity;
        move.gravityApplicationMode = ContinuousMoveProviderBase.GravityApplicationMode.AttemptingMove;
        move.forwardSource = headCamera != null ? headCamera.transform : transform;
        move.inputBinding = DeviceBasedContinuousMoveProvider.InputAxes.Primary2DAxis;
        move.deadzoneMin = deadzoneMin;
        move.deadzoneMax = 0.95f;
        move.controllers = FindControllers();
        move.enabled = true;
    }

    void DisableAllTurnProviders()
    {
        foreach (var p in GetComponents<DeviceBasedSnapTurnProvider>()) Destroy(p);
        foreach (var p in GetComponents<DeviceBasedContinuousTurnProvider>()) Destroy(p);
        foreach (var p in GetComponents<ActionBasedSnapTurnProvider>()) p.enabled = false;
        foreach (var p in GetComponents<ActionBasedContinuousTurnProvider>()) p.enabled = false;
    }

    void DisableOldLocomotionObjects()
    {
        string[] names = { "Locomotion_Pest", "Locomotion_Menace", "Locomotion_Titan" };
        foreach (string n in names)
        {
            var obj = GameObject.Find(n);
            if (obj != null) obj.SetActive(false);
        }

        foreach (var t in GetComponentsInChildren<TeleportationProvider>(true))
            t.enabled = false;
    }

    List<XRBaseController> FindControllers()
    {
        var list = new List<XRBaseController>();
        foreach (var c in GetComponentsInChildren<XRBaseController>(true))
        {
            string n = c.gameObject.name.ToLower();
            if (n.Contains("left") || n.Contains("right"))
                list.Add(c);
        }
        return list;
    }
}