using UnityEngine;
using TMPro;
using System.Collections;

/// <summary>
/// Prevents the kaiju from destroying buildings until it reaches a minimum stage.
/// Shows a flashing UI warning when the player tries.
/// Attach to any GameObject (player or empty manager object).
/// </summary>
public class KaijuSizeLimiter : MonoBehaviour
{
    [Header("References")]
    public KaijuGrowth kaijuGrowth;
    public TextMeshProUGUI warningText;          // TMP text in a corner of your canvas

    [Header("Building Rules")]
    public int minStageToDestroyBuildings = 1;   // Stage 0 (Pest) cannot destroy buildings
    public string buildingTag = "Building";
    public string warningMessage = "TOO SMALL!";

    [Header("Flash Settings")]
    public float flashDuration = 1.2f;
    public int flashCount = 3;

    private Coroutine flashRoutine;
    private bool isFlashing;

    void Start()
    {
        if (kaijuGrowth == null)
            kaijuGrowth = FindObjectOfType<KaijuGrowth>();

        if (warningText != null)
            warningText.gameObject.SetActive(false);
    }

    /// <summary>
    /// Returns true if the object is allowed to be destroyed.
    /// Call this before awarding growth or destroying the object.
    /// </summary>
    public bool CanDestroy(GameObject target)
    {
        if (kaijuGrowth == null || target == null) return true;

        if (target.CompareTag(buildingTag) && kaijuGrowth.currentStage < minStageToDestroyBuildings)
        {
            ShowWarning();
            return false;
        }

        return true;
    }

    public void ShowWarning()
    {
        if (warningText == null || isFlashing) return;

        if (flashRoutine != null)
            StopCoroutine(flashRoutine);

        flashRoutine = StartCoroutine(FlashWarning());
    }

    IEnumerator FlashWarning()
    {
        isFlashing = true;
        warningText.gameObject.SetActive(true);
        warningText.text = warningMessage;

        float halfFlash = flashDuration / (flashCount * 2f);

        for (int i = 0; i < flashCount; i++)
        {
            warningText.alpha = 1f;
            yield return new WaitForSeconds(halfFlash);
            warningText.alpha = 0.15f;
            yield return new WaitForSeconds(halfFlash);
        }

        warningText.gameObject.SetActive(false);
        isFlashing = false;
    }
}
