using UnityEngine;

public class GameReset : MonoBehaviour
{
    [Header("References")]
    public KaijuGrowth kaijuGrowth;
    public CityGenerator cityGenerator;

    void Start()
    {
        if (kaijuGrowth == null)
            kaijuGrowth = FindObjectOfType<KaijuGrowth>();

        if (cityGenerator == null)
            cityGenerator = FindObjectOfType<CityGenerator>();

        Debug.Log($"GameReset found: KaijuGrowth={(kaijuGrowth != null)}, CityGenerator={(cityGenerator != null)}");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
            ResetLevel();
    }

    public void ResetLevel()
    {
        Debug.Log("=== RESET LEVEL CALLED ===");

        if (kaijuGrowth != null)
        {
            kaijuGrowth.ResetGrowth();
            Debug.Log("Growth reset done");
        }
        else
        {
            Debug.LogWarning("KaijuGrowth reference is missing!");
        }

        if (cityGenerator != null)
        {
            cityGenerator.GenerateCity();
            Debug.Log("City regenerated");
        }
        else
        {
            Debug.LogWarning("CityGenerator reference is missing!");
        }
    }
}