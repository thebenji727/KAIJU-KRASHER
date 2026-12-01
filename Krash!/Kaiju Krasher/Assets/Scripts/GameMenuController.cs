using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class GameMenuController : MonoBehaviour
{
    [Header("References")]
    public CityGenerator cityGenerator;
    public KaijuGrowth kaijuGrowth;
    public KaijuLocomotionManager locomotionManager;
    public Transform playerRoot;   // XR Origin (or the object with CharacterController)

    [Header("Reset Options")]
    public bool randomizeCityOnReset = true;
    public Vector3 spawnOffset = Vector3.zero;

    void Start()
    {
        if (cityGenerator == null) cityGenerator = FindObjectOfType<CityGenerator>();
        if (kaijuGrowth == null) kaijuGrowth = FindObjectOfType<KaijuGrowth>();
        if (locomotionManager == null) locomotionManager = FindObjectOfType<KaijuLocomotionManager>();

        if (playerRoot == null)
        {
            var cc = FindObjectOfType<CharacterController>();
            if (cc != null) playerRoot = cc.transform;
            else
            {
                var xr = GameObject.Find("XR Origin") ?? GameObject.Find("XROrigin");
                if (xr != null) playerRoot = xr.transform;
            }
        }
    }

    public void ResetGame()
    {
        Debug.Log("Resetting game to start...");

        if (kaijuGrowth != null)
            kaijuGrowth.ResetGrowth();

        if (cityGenerator != null)
        {
            if (randomizeCityOnReset)
                cityGenerator.seed = Random.Range(int.MinValue, int.MaxValue);
            cityGenerator.GenerateCity();
        }

        if (playerRoot != null && cityGenerator != null)
        {
            Vector3 spawn = cityGenerator.playerSpawnPoint + spawnOffset;
            spawn.y = playerRoot.position.y;

            var cc = playerRoot.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            playerRoot.position = spawn;
            if (cc != null) cc.enabled = true;
        }

        if (locomotionManager != null)
            locomotionManager.Refresh();

        Debug.Log("Reset complete.");
    }

    public void QuitGame()
    {
        Debug.Log("Quitting game...");
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Optional nuclear option
    public void ReloadScene()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}