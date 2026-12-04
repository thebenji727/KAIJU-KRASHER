using UnityEngine;

public class Destructible : MonoBehaviour
{
    [Header("Growth")]
    public float growthValue = 10f;
    public KaijuGrowth kaijuGrowth;          // Optional: assign in inspector, or leave null to auto-find

    [Header("Destruction")]
    public bool destroyOnHit = true;
    public float destroyDelay = 0f;
    public GameObject destroyVFX;            // Optional particle prefab

    [Header("Filters")]
    public string playerTag = "Player";      // Tag on your Player root or BodyCollider
    public LayerMask playerLayers = ~0;      // Or restrict to specific layers

    private bool hasBeenDestroyed = false;

    void Start()
    {
        if (kaijuGrowth == null)
            kaijuGrowth = FindObjectOfType<KaijuGrowth>();
    }

    void OnCollisionEnter(Collision collision)
    {
        TryDestroy(collision.gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        TryDestroy(other.gameObject);
    }

    void TryDestroy(GameObject other)
    {
        if (hasBeenDestroyed) return;
        if (!other.CompareTag(playerTag) && (playerLayers & (1 << other.layer)) == 0) return;

        hasBeenDestroyed = true;

        // Award growth
        if (kaijuGrowth != null)
            kaijuGrowth.AddGrowth(growthValue);

        // Optional VFX
        if (destroyVFX != null)
            Instantiate(destroyVFX, transform.position, Quaternion.identity);

        // Destroy
        if (destroyOnHit)
        {
            if (destroyDelay > 0f)
                Destroy(gameObject, destroyDelay);
            else
                Destroy(gameObject);
        }
    }
}