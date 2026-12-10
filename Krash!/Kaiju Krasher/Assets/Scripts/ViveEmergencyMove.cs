using UnityEngine;
using UnityEngine.XR;
using Unity.XR.CoreUtils;
using System.Collections.Generic;

/// <summary>
/// Emergency failsafe movement for Vive Pro controllers.
/// Reads the left trackpad directly and moves the CharacterController.
/// Completely independent of XR Interaction Toolkit locomotion providers.
/// Enable this component only if the normal VRLocomotionSetup fails.
/// </summary>
public class ViveEmergencyMove : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] float moveSpeed = 3.5f;
    [SerializeField] float deadzone = 0.5f;          // firm press required
    [SerializeField] bool useGravity = true;

    [Header("References (auto-filled)")]
    [SerializeField] CharacterController characterController;
    [SerializeField] Transform head;

    InputDevice leftController;
    bool hasLeftController;
    float verticalVelocity;

    void Start()
    {
        if (characterController == null)
            characterController = GetComponent<CharacterController>();

        if (head == null)
        {
            var origin = GetComponent<XROrigin>();
            if (origin != null && origin.Camera != null)
                head = origin.Camera.transform;
            else
                head = GetComponentInChildren<Camera>()?.transform;
        }

        FindLeftController();
    }

    void Update()
    {
        if (!hasLeftController)
        {
            FindLeftController();
            return;
        }

        // Read trackpad
        if (leftController.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis))
        {
            // Deadzone — light touch does nothing
            if (axis.magnitude < deadzone)
                axis = Vector2.zero;
            else
                axis = axis.normalized * ((axis.magnitude - deadzone) / (1f - deadzone));

            Move(axis);
        }
        else
        {
            // Controller lost, try again next frame
            hasLeftController = false;
        }
    }

    void Move(Vector2 input)
    {
        if (characterController == null || head == null) return;

        // Head-relative direction
        Vector3 forward = head.forward;
        Vector3 right = head.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 move = (forward * input.y + right * input.x) * moveSpeed;

        // Simple gravity
        if (useGravity)
        {
            if (characterController.isGrounded)
                verticalVelocity = -1f;
            else
                verticalVelocity += Physics.gravity.y * Time.deltaTime;

            move.y = verticalVelocity;
        }

        characterController.Move(move * Time.deltaTime);
    }

    void FindLeftController()
    {
        var devices = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller,
            devices);

        if (devices.Count > 0)
        {
            leftController = devices[0];
            hasLeftController = true;
            Debug.Log("[ViveEmergencyMove] Left controller found.", this);
        }
        else
        {
            hasLeftController = false;
        }
    }
}
