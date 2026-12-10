using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Applies kaiju growth-stage changes to VR locomotion.
///
/// Locomotion is always: trackpad/thumbstick continuous move + trigger teleport (see VRLocomotionSetup and
/// VRTriggerTeleporter). This script no longer swaps locomotion objects. Per stage it only tweaks:
///  - move speed   : baseMoveSpeed * speedMultiplierPerStage^stage
///                   (XRI already multiplies move speed by the rig's scale, and KaijuGrowth scales the rig,
///                    so keep speedMultiplierPerStage at 1 unless you want extra speed on top of the size gain)
///  - turn style   : snap turn below continuousTurnFromStage, smooth turn from that stage up (the old "Titan" behaviour)
///  - teleport     : optional extra range per stage (teleportRangeMultiplierPerStage^stage)
/// </summary>
public class KaijuLocomotionManager : MonoBehaviour
{
    [Header("References")]
    public KaijuGrowth kaijuGrowth;
    public VRLocomotionSetup locomotionSetup;

    [Header("Legacy per-stage objects (no longer toggled - VRLocomotionSetup disables them)")]
    public GameObject pestLocomotion;
    public GameObject menaceLocomotion;
    public GameObject titanLocomotion;

    [Header("Speed Scaling")]
    [Tooltip("Metres per second at stage 0 / rig scale 1.")]
    public float baseMoveSpeed = 3f;
    [Tooltip("Extra multiplier per stage ON TOP of the rig-scale speed-up XRI already applies. 1 = size only.")]
    public float speedMultiplierPerStage = 1f;

    [Header("Teleport")]
    [Tooltip("Extra teleport range per stage ON TOP of the rig-scale growth (the arc already reaches further as the kaiju grows). 1 = size only.")]
    public float teleportRangeMultiplierPerStage = 1f;

    [Header("Turning")]
    [Tooltip("Stage at which snap turn is replaced by smooth turning. Set above maxStage to always snap turn.")]
    public int continuousTurnFromStage = 2;

    public UnityEvent<int> onLocomotionStageChanged;

    private int lastStage = -1;

    void Start()
    {
        if (kaijuGrowth == null)
            kaijuGrowth = FindObjectOfType<KaijuGrowth>();
        if (locomotionSetup == null)
            locomotionSetup = FindObjectOfType<VRLocomotionSetup>();

        if (kaijuGrowth != null)
        {
            kaijuGrowth.onStageUp.AddListener(OnStageChanged);
            UpdateLocomotionForStage(kaijuGrowth.currentStage);
        }
        else
        {
            UpdateLocomotionForStage(0);
        }
    }

    void OnDestroy()
    {
        if (kaijuGrowth != null)
            kaijuGrowth.onStageUp.RemoveListener(OnStageChanged);
    }

    void OnStageChanged(int newStage)
    {
        UpdateLocomotionForStage(newStage);
    }

    void Update()
    {
        // Also catches ResetGrowth(), which does not fire onStageUp.
        if (kaijuGrowth != null && kaijuGrowth.currentStage != lastStage)
            UpdateLocomotionForStage(kaijuGrowth.currentStage);
    }

    void UpdateLocomotionForStage(int stage)
    {
        lastStage = stage;

        if (locomotionSetup == null)
            locomotionSetup = FindObjectOfType<VRLocomotionSetup>();

        if (locomotionSetup != null)
        {
            locomotionSetup.SetMoveSpeed(baseMoveSpeed * Mathf.Pow(speedMultiplierPerStage, stage));
            locomotionSetup.SetContinuousTurn(stage >= continuousTurnFromStage);
            locomotionSetup.SetTeleportRangeMultiplier(Mathf.Pow(teleportRangeMultiplierPerStage, stage));
        }

        onLocomotionStageChanged?.Invoke(stage);
    }

    [ContextMenu("Refresh Locomotion")]
    public void Refresh()
    {
        if (kaijuGrowth != null)
            UpdateLocomotionForStage(kaijuGrowth.currentStage);
    }
}
