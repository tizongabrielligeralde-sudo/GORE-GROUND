using UnityEngine;
using TMPro;
using System.Collections;

public class DummyController : MonoBehaviour
{
    [Header("Respawn Setup")]
    public GameObject dummyPrefab;
    public Transform spawnPoint;
    public TextMeshProUGUI respawnIndicatorText;

    [Header("Gore, Blood & Organs")]
    public GameObject bloodSplashPrefab;
    public GameObject bloodDecalPrefab;
    public GameObject[] organPrefabs; // Heart, Lungs, Liver, Intestines
    public Transform torsoSocket;
    public float maxHealth = 100f;

    private float currentHealth;
    private bool isDead = false;
    private bool organsExposed = false;

    void Start()
    {
        currentHealth = maxHealth;
        if (respawnIndicatorText != null)
            respawnIndicatorText.gameObject.SetActive(false);

        if (spawnPoint == null)
        {
            GameObject sp = new GameObject("DummySpawnPoint");
            sp.transform.position = transform.position;
            sp.transform.rotation = transform.rotation;
            spawnPoint = sp.transform;
        }
    }

    public void TakeDamage(float damage, Vector3 hitPoint, Vector3 hitNormal, bool isSharpWeapon)
    {
        if (isDead) return;

        currentHealth -= damage;

        // 1. Directional blood spray particle
        if (bloodSplashPrefab != null)
        {
            GameObject spray = Instantiate(bloodSplashPrefab, hitPoint, Quaternion.LookRotation(hitNormal));
            Destroy(spray, 4f);
        }

        // 2. Raycast downward/outward to place permanent blood splatter decal on floor/walls
        SpawnBloodDecal(hitPoint, hitNormal);

        // 3. Rupture torso and spill organs below 50% health on sharp hits
        if (currentHealth <= maxHealth * 0.5f && !organsExposed && isSharpWeapon)
        {
            SpillOrgans();
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    void SpawnBloodDecal(Vector3 origin, Vector3 hitNormal)
    {
        if (bloodDecalPrefab == null) return;

        Vector3 splatterDir = (Vector3.down + Random.insideUnitSphere * 0.5f).normalized;
        if (Physics.Raycast(origin, splatterDir, out RaycastHit hit, 3.0f))
        {
            Quaternion decalRot = Quaternion.LookRotation(hit.normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            GameObject decal = Instantiate(bloodDecalPrefab, hit.point + hit.normal * 0.005f, decalRot);
            decal.transform.localScale = Vector3.one * Random.Range(0.3f, 0.85f);
            Destroy(decal, 25f); // Auto-cleanup to preserve mobile FPS
        }
    }

    void SpillOrgans()
    {
        organsExposed = true;
        if (organPrefabs == null || torsoSocket == null) return;

        foreach (GameObject organ in organPrefabs)
        {
            if (organ == null) continue;
            GameObject spawnedOrgan = Instantiate(organ, torsoSocket.position, Random.rotation);
            Rigidbody rb = spawnedOrgan.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.AddExplosionForce(180f, torsoSocket.position, 1.2f);
            }
            Destroy(spawnedOrgan, 15f);
        }
    }

    public void DismemberLimb(CharacterJoint limbJoint, Vector3 cutPoint)
    {
        if (limbJoint == null || isDead) return;

        if (bloodSplashPrefab != null)
        {
            GameObject spray = Instantiate(bloodSplashPrefab, cutPoint, Quaternion.identity);
            Destroy(spray, 4f);
        }

        SpawnBloodDecal(cutPoint, Vector3.up);
        Destroy(limbJoint); // Severs limb joint
        TakeDamage(45f, cutPoint, Vector3.up, true);
    }

    void Die()
    {
        isDead = true;
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
        {
            rb.isKinematic = false;
        }
        StartCoroutine(RespawnRoutine());
    }

    IEnumerator RespawnRoutine()
    {
        if (respawnIndicatorText != null)
            respawnIndicatorText.gameObject.SetActive(true);

        float countdown = 3.0f;
        while (countdown > 0f)
        {
            if (respawnIndicatorText != null)
                respawnIndicatorText.text = $"RESPAWNING IN: {countdown:F1}s";

            countdown -= Time.deltaTime;
            yield return null;
        }

        if (respawnIndicatorText != null)
            respawnIndicatorText.gameObject.SetActive(false);

        if (dummyPrefab != null)
        {
            GameObject newDummy = Instantiate(dummyPrefab, spawnPoint.position, spawnPoint.rotation);
            DummyController newController = newDummy.GetComponent<DummyController>();
            if (newController != null)
            {
                newController.dummyPrefab = dummyPrefab;
                newController.spawnPoint = spawnPoint;
                newController.respawnIndicatorText = respawnIndicatorText;
            }
        }

        Destroy(gameObject);
    }
}
