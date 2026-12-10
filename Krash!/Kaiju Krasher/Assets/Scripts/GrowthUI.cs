using UnityEngine;
using TMPro;

public class GrowthUI : MonoBehaviour
{
    [Header("References")]
    public KaijuGrowth kaijuGrowth;
    public TextMeshProUGUI stageText;
    public TextMeshProUGUI nextStageText;

    [Header("Display")]
    public string stageFormat = "Stage {0} of {1}";
    public string nextStageFormat = "Next stage in {0}";

    void Start()
    {
        if (kaijuGrowth == null)
            kaijuGrowth = FindObjectOfType<KaijuGrowth>();

        // Subscribe so UI updates immediately on growth changes
        if (kaijuGrowth != null)
            kaijuGrowth.onGrowthChanged.AddListener(RefreshUI);

        RefreshUI();
    }

    void OnDestroy()
    {
        if (kaijuGrowth != null)
            kaijuGrowth.onGrowthChanged.RemoveListener(RefreshUI);
    }

    void Update()
    {
        // Fallback refresh in case events aren't wired
        if (kaijuGrowth != null)
            RefreshUI();
    }

    public void RefreshUI()
    {
        if (kaijuGrowth == null) return;

        int stage = kaijuGrowth.currentStage;
        int maxStage = kaijuGrowth.maxStage;
        float remaining = kaijuGrowth.GetCurrentStageCost() - kaijuGrowth.currentGrowth;

        if (stageText != null)
            stageText.text = string.Format(stageFormat, stage, maxStage);

        if (nextStageText != null)
        {
            if (stage >= maxStage)
                nextStageText.text = "MAX STAGE";
            else
                nextStageText.text = string.Format(nextStageFormat, Mathf.Max(0, Mathf.CeilToInt(remaining)));
        }
    }
}