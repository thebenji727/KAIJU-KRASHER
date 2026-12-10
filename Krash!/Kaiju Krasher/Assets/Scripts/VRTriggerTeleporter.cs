using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Self-contained trigger teleport for one controller (no TeleportationArea / XRI teleport plumbing needed).
///
/// Hold the trigger: a curved arc and a ring show where you will land (green = OK, red = too steep / nothing hit).
/// Release the trigger: the rig moves so your feet (the point under the headset) land on the aimed spot.
/// Any collider whose surface faces up (within maxSlope) is valid: the city ground, rooftops, etc.
///
/// VRLocomotionSetup adds this to the Left/Right controllers automatically. It can also be added by hand to a
/// controller GameObject whose name contains "Left" or "Right".
/// Only one hand aims at a time. If that controller's XRRayInteractor is pointing at UI when the trigger is
/// pulled, no teleport happens (the trigger clicks the UI instead).
/// </summary>
[DisallowMultipleComponent]
public class VRTriggerTeleporter : MonoBehaviour
{
    public enum Hand { Left, Right }

    [Header("Setup (filled in automatically)")]
    public Hand hand = Hand.Right;
    public XROrigin xrOrigin;
    public Camera xrCamera;

    [Header("Arc")]
    [Tooltip("Launch speed of the arc at rig scale 1. Range grows with the rig's scale (kaiju growth).")]
    public float arcVelocity = 10f;
    [Tooltip("Extra range multiplier (set per growth stage by KaijuLocomotionManager). 1 = size only.")]
    public float rangeMultiplier = 1f;
    public float arcGravity = 9.81f;
    public float timeStep = 0.04f;
    public int maxSegments = 100;
    [Tooltip("Steepest surface you can land on, in degrees.")]
    [Range(0f, 89f)] public float maxSlope = 40f;
    public LayerMask teleportLayers = Physics.DefaultRaycastLayers;

    [Header("Input")]
    [Tooltip("Analog trigger value that counts as pulled.")]
    [Range(0.05f, 1f)] public float triggerThreshold = 0.5f;
    [Tooltip("Seconds after a teleport before the next one can start.")]
    public float cooldown = 0.2f;

    [Header("Visuals")]
    public Color validColor = new Color(0.2f, 1f, 0.35f, 1f);
    public Color invalidColor = new Color(1f, 0.25f, 0.2f, 1f);
    [Tooltip("Line width at rig scale 1, in metres.")]
    public float lineWidth = 0.015f;
    [Tooltip("Landing ring radius at rig scale 1, in metres.")]
    public float reticleRadius = 0.3f;

    static VRTriggerTeleporter s_Aiming;     // the hand that is currently aiming (only one at a time)

    const int k_ReticleSegments = 32;

    InputAction m_TriggerButton;
    InputAction m_TriggerValue;
    InputAction m_AimPosition;
    InputAction m_AimRotation;

    LineRenderer m_Arc;
    LineRenderer m_Reticle;
    Material m_Material;
    Vector3[] m_ArcPoints;
    Vector3[] m_ReticlePoints;
    readonly RaycastHit[] m_Hits = new RaycastHit[16];

    XRRayInteractor m_RayInteractor;
    XRInteractorLineVisual m_RayVisual;
    bool m_RayVisualWasEnabled;
    XRBaseController m_Controller;

    bool m_Initialized;
    bool m_WasPressed;
    bool m_HasTarget;
    bool m_HitSomething;
    Vector3 m_TargetPoint;
    Vector3 m_HitNormal;
    float m_NextAllowedTime;

    // --------------------------------------------------------------------------------------------
    // Setup
    // --------------------------------------------------------------------------------------------
    public void Initialize(Hand whichHand, XROrigin origin, Camera cam)
    {
        hand = whichHand;
        if (origin != null) xrOrigin = origin;
        if (cam != null) xrCamera = cam;
        if (xrCamera == null && xrOrigin != null) xrCamera = xrOrigin.Camera;
        if (xrCamera == null) xrCamera = Camera.main;

        DisposeActions();
        BuildActions();
        BuildVisuals();
        m_Initialized = true;

        if (isActiveAndEnabled)
            EnableActions();
    }

    void Start()
    {
        if (m_Initialized)
            return;

        // Added by hand in the scene: work out the hand from the GameObject names.
        Hand h = hand;
        for (var p = transform; p != null; p = p.parent)
        {
            string n = p.name.ToLowerInvariant();
            if (n.Contains("left")) { h = Hand.Left; break; }
            if (n.Contains("right")) { h = Hand.Right; break; }
        }
        Initialize(h, xrOrigin != null ? xrOrigin : GetComponentInParent<XROrigin>(), xrCamera);
    }

    void OnEnable()
    {
        if (m_Initialized)
            EnableActions();
    }

    void OnDisable()
    {
        if (s_Aiming == this)
            EndAim();
        m_WasPressed = false;
        if (m_TriggerButton != null) m_TriggerButton.Disable();
        if (m_TriggerValue != null) m_TriggerValue.Disable();
        if (m_AimPosition != null) m_AimPosition.Disable();
        if (m_AimRotation != null) m_AimRotation.Disable();
    }

    void OnDestroy()
    {
        DisposeActions();
        if (m_Arc != null) Destroy(m_Arc.gameObject);
        if (m_Reticle != null) Destroy(m_Reticle.gameObject);
        if (m_Material != null) Destroy(m_Material);
    }

    void BuildActions()
    {
        string h = hand == Hand.Left ? "{LeftHand}" : "{RightHand}";

        // Trigger click (digital). Generic usage + per-device names (OpenXR Vive / Oculus / Index layouts).
        m_TriggerButton = new InputAction("Teleport Trigger " + hand, InputActionType.Button);
        m_TriggerButton.AddBinding("<XRController>" + h + "/{TriggerButton}");
        m_TriggerButton.AddBinding("<ViveController>" + h + "/triggerPressed");
        m_TriggerButton.AddBinding("<OculusTouchController>" + h + "/triggerPressed");
        m_TriggerButton.AddBinding("<ValveIndexController>" + h + "/triggerPressed");
        m_TriggerButton.AddBinding("<XRController>" + h + "/triggerPressed");   // OpenVR generic name

        // Analog trigger (fallback, also lets a half pull count).
        m_TriggerValue = new InputAction("Teleport Trigger Value " + hand, InputActionType.PassThrough, expectedControlType: "Axis");
        m_TriggerValue.AddBinding("<XRController>" + h + "/{Trigger}");
        m_TriggerValue.AddBinding("<XRController>" + h + "/trigger");            // OpenVR generic name

        // Aim pose (OpenXR "pointer"/aim pose points straight along the controller; grip pose is tilted).
        m_AimPosition = new InputAction("Teleport Aim Position " + hand, InputActionType.PassThrough, expectedControlType: "Vector3");
        m_AimPosition.AddBinding("<XRController>" + h + "/pointerPosition");
        m_AimRotation = new InputAction("Teleport Aim Rotation " + hand, InputActionType.PassThrough, expectedControlType: "Quaternion");
        m_AimRotation.AddBinding("<XRController>" + h + "/pointerRotation");

        m_RayInteractor = GetComponent<XRRayInteractor>();
        m_RayVisual = GetComponent<XRInteractorLineVisual>();
        m_Controller = GetComponent<XRBaseController>();
    }

    void EnableActions()
    {
        if (m_TriggerButton != null) m_TriggerButton.Enable();
        if (m_TriggerValue != null) m_TriggerValue.Enable();
        if (m_AimPosition != null) m_AimPosition.Enable();
        if (m_AimRotation != null) m_AimRotation.Enable();
    }

    void DisposeActions()
    {
        if (m_TriggerButton != null) { m_TriggerButton.Dispose(); m_TriggerButton = null; }
        if (m_TriggerValue != null) { m_TriggerValue.Dispose(); m_TriggerValue = null; }
        if (m_AimPosition != null) { m_AimPosition.Dispose(); m_AimPosition = null; }
        if (m_AimRotation != null) { m_AimRotation.Dispose(); m_AimRotation = null; }
    }

    void BuildVisuals()
    {
        if (m_Arc != null)
            return;

        var shader = Shader.Find("Sprites/Default");   // in Always Included Shaders; uses vertex colours
        if (shader != null)
        {
            m_Material = new Material(shader);
        }
        else
        {
            var existing = GetComponent<LineRenderer>();
            if (existing != null && existing.sharedMaterial != null)
                m_Material = new Material(existing.sharedMaterial);
        }

        m_Arc = CreateLine("Teleport Arc (" + hand + ")", false);
        m_Reticle = CreateLine("Teleport Reticle (" + hand + ")", true);
        m_ArcPoints = new Vector3[maxSegments + 2];
        m_ReticlePoints = new Vector3[k_ReticleSegments];
        m_Reticle.positionCount = k_ReticleSegments;
    }

    LineRenderer CreateLine(string objectName, bool loop)
    {
        // Not parented to the controller: world-space points, and it must not inherit the rig's scale.
        var go = new GameObject(objectName);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = 0;
        if (m_Material != null) lr.sharedMaterial = m_Material;
        lr.enabled = false;
        return lr;
    }

    // --------------------------------------------------------------------------------------------
    // Per frame
    // --------------------------------------------------------------------------------------------
    void Update()
    {
        if (!m_Initialized)
            return;

        bool pressed = ReadTriggerPressed();

        if (pressed && !m_WasPressed)
            BeginAim();

        if (pressed && s_Aiming == this)
            UpdateAim();

        if (!pressed && m_WasPressed && s_Aiming == this)
        {
            if (m_HasTarget)
                TeleportTo(m_TargetPoint);
            EndAim();
        }

        m_WasPressed = pressed;
    }

    bool ReadTriggerPressed()
    {
        if (m_TriggerButton != null && m_TriggerButton.IsPressed())
            return true;

        float value = 0f;
        if (m_TriggerValue != null && m_TriggerValue.controls.Count > 0)
            value = m_TriggerValue.ReadValue<float>();

        // Hysteresis: easier to keep holding than to start.
        float threshold = m_WasPressed ? triggerThreshold * 0.6f : triggerThreshold;
        return value >= threshold;
    }

    void BeginAim()
    {
        if (s_Aiming != null && s_Aiming != this) return;       // other hand is already aiming
        if (Time.time < m_NextAllowedTime) return;
        if (m_RayInteractor != null && m_RayInteractor.isActiveAndEnabled && m_RayInteractor.IsOverUIGameObject())
            return;                                              // trigger is clicking UI

        s_Aiming = this;
        m_HasTarget = false;

        // Hide the straight XRI ray on this hand while the arc is shown.
        if (m_RayVisual != null)
        {
            m_RayVisualWasEnabled = m_RayVisual.enabled;
            m_RayVisual.enabled = false;
        }

        if (m_Arc != null) m_Arc.enabled = true;
    }

    void EndAim()
    {
        if (m_Arc != null) m_Arc.enabled = false;
        if (m_Reticle != null) m_Reticle.enabled = false;
        if (m_RayVisual != null && m_RayVisualWasEnabled)
            m_RayVisual.enabled = true;
        m_RayVisualWasEnabled = false;
        m_HasTarget = false;
        if (s_Aiming == this)
            s_Aiming = null;
    }

    void UpdateAim()
    {
        GetAimPose(out Vector3 start, out Vector3 direction);

        if (m_ArcPoints == null || m_ArcPoints.Length < maxSegments + 2)
            m_ArcPoints = new Vector3[Mathf.Max(2, maxSegments + 2)];

        float scale = RigScale();
        Vector3 velocity = direction * (arcVelocity * Mathf.Sqrt(Mathf.Max(0.01f, rangeMultiplier)) * scale);
        Vector3 gravity = Vector3.down * (arcGravity * scale);
        Transform rig = RigTransform();

        int count = 0;
        m_ArcPoints[count++] = start;
        Vector3 prev = start;
        m_HasTarget = false;
        m_HitSomething = false;
        float step = Mathf.Max(0.005f, timeStep);

        for (int i = 1; i <= maxSegments; i++)
        {
            float t = i * step;
            Vector3 p = start + velocity * t + 0.5f * t * t * gravity;
            Vector3 segment = p - prev;
            float length = segment.magnitude;

            if (length > 1e-5f && FindHit(prev, segment / length, length, rig, out RaycastHit hit))
            {
                m_ArcPoints[count++] = hit.point;
                m_HitSomething = true;
                m_TargetPoint = hit.point;
                m_HitNormal = hit.normal;
                m_HasTarget = Vector3.Angle(hit.normal, Vector3.up) <= maxSlope;
                break;
            }

            m_ArcPoints[count++] = p;
            prev = p;
        }

        Color c = m_HasTarget ? validColor : invalidColor;
        if (m_Arc != null)
        {
            m_Arc.positionCount = count;
            for (int i = 0; i < count; i++)
                m_Arc.SetPosition(i, m_ArcPoints[i]);
            m_Arc.widthMultiplier = lineWidth * scale;
            m_Arc.startColor = c;
            m_Arc.endColor = c;
        }

        if (m_Reticle != null)
        {
            m_Reticle.enabled = m_HitSomething;
            if (m_HitSomething)
            {
                Vector3 normal = m_HitNormal.sqrMagnitude > 0f ? m_HitNormal.normalized : Vector3.up;
                Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.99f ? Vector3.up : Vector3.forward).normalized;
                Vector3 bitangent = Vector3.Cross(normal, tangent);
                float r = reticleRadius * scale;
                Vector3 centre = m_TargetPoint + normal * (0.02f * scale);
                for (int i = 0; i < k_ReticleSegments; i++)
                {
                    float a = i * Mathf.PI * 2f / k_ReticleSegments;
                    m_ReticlePoints[i] = centre + (tangent * Mathf.Cos(a) + bitangent * Mathf.Sin(a)) * r;
                }
                m_Reticle.SetPositions(m_ReticlePoints);
                m_Reticle.widthMultiplier = lineWidth * 1.5f * scale;
                m_Reticle.startColor = c;
                m_Reticle.endColor = c;
            }
        }
    }

    // Nearest hit along a segment that is not part of the player rig (CharacterController, hands, etc.).
    bool FindHit(Vector3 from, Vector3 dir, float length, Transform rig, out RaycastHit best)
    {
        best = default;
        int n = Physics.RaycastNonAlloc(from, dir, m_Hits, length, teleportLayers, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            var h = m_Hits[i];
            if (h.collider == null) continue;
            if (rig != null && h.collider.transform.IsChildOf(rig)) continue;
            if (h.distance < bestDistance)
            {
                bestDistance = h.distance;
                best = h;
                found = true;
            }
        }
        return found;
    }

    void GetAimPose(out Vector3 position, out Vector3 forward)
    {
        if (m_AimPosition != null && m_AimRotation != null &&
            m_AimPosition.controls.Count > 0 && m_AimRotation.controls.Count > 0)
        {
            Quaternion r = m_AimRotation.ReadValue<Quaternion>();
            if (r.x != 0f || r.y != 0f || r.z != 0f || r.w != 0f)
            {
                Vector3 local = m_AimPosition.ReadValue<Vector3>();
                // Pointer pose is in the same tracking space as the controller's local pose (Camera Offset).
                Transform space = transform.parent;
                if (space != null)
                {
                    position = space.TransformPoint(local);
                    forward = space.rotation * (r * Vector3.forward);
                }
                else
                {
                    position = local;
                    forward = r * Vector3.forward;
                }
                return;
            }
        }

        position = transform.position;
        forward = transform.forward;
    }

    Transform RigTransform()
    {
        if (xrOrigin == null) return null;
        return xrOrigin.Origin != null ? xrOrigin.Origin.transform : xrOrigin.transform;
    }

    float RigScale()
    {
        var rig = RigTransform();
        return rig != null ? Mathf.Max(0.01f, Mathf.Abs(rig.lossyScale.y)) : 1f;
    }

    // --------------------------------------------------------------------------------------------
    // Teleport
    // --------------------------------------------------------------------------------------------
    /// <summary>Moves the rig so the floor point under the headset lands on <paramref name="target"/>.</summary>
    public void TeleportTo(Vector3 target)
    {
        var rig = RigTransform();
        if (rig == null)
            return;

        Vector3 up = rig.up;
        Vector3 cameraPos = xrCamera != null ? xrCamera.transform.position : rig.position;
        Vector3 headOffsetOnFloor = Vector3.ProjectOnPlane(cameraPos - rig.position, up);

        var cc = rig.GetComponent<CharacterController>();
        if (cc == null && xrOrigin != null) cc = xrOrigin.GetComponent<CharacterController>();
        bool ccWasEnabled = cc != null && cc.enabled;
        if (ccWasEnabled) cc.enabled = false;      // a CharacterController would undo a direct position change

        rig.position = target - headOffsetOnFloor;
        Physics.SyncTransforms();

        if (ccWasEnabled) cc.enabled = true;

        m_NextAllowedTime = Time.time + cooldown;
        if (m_Controller != null)
            m_Controller.SendHapticImpulse(0.4f, 0.08f);
    }
}
