using System.Collections;
using UnityEngine;
using TMPro;

[RequireComponent(typeof(AudioSource))]
public class DummyController : MonoBehaviour
{
    public enum GoreIntensity { Off, Low, Medium, High }

    [Header("Gore & Intensity")]
    public GoreIntensity goreIntensity = GoreIntensity.High;

    [Header("Attack Strength Thresholds")]
    public float mediumAttackThreshold = 20f;
    public float strongAttackThreshold = 45f;

    [Header("Vocal Reaction Clips (Optional - Procedural Fallback Used if Null)")]
    public AudioClip gaspClip;
    public AudioClip chokeClip;
    public AudioClip screamClip;
    [Range(0f, 1f)] public float vocalVolume = 0.85f;

    [Header("Ragdoll & Respawn Setup")]
    public GameObject dummyPrefab;
    public Transform spawnPoint;
    public TextMeshProUGUI respawnIndicatorText;
    public Animator animator;
    public Rigidbody[] ragdollBodies;
    public Collider[] ragdollColliders;
    public Rigidbody rootHipsBody;

    [Header("Gore, Blood & Organs")]
    public GameObject bloodSplashPrefab;
    public GameObject bloodDecalPrefab;
    public GameObject[] organPrefabs;
    public Transform torsoSocket;
    public float maxHealth = 100f;

    private AudioSource vocalSource;
    private float currentHealth;
    private bool isDead = false;
    private bool organsExposed = false;
    private Vector3 lastHitPoint;
    private Vector3 lastHitNormal = Vector3.up;
    private float lastHitDamage;

    void Awake()
    {
        vocalSource = GetComponent<AudioSource>();
        vocalSource.playOnAwake = false;
        vocalSource.spatialBlend = 1f; // 3D spatial sound in VR space

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        CacheRagdollComponents();
        SetRagdollActive(false);
    }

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

    private void CacheRagdollComponents()
    {
        if (ragdollBodies == null || ragdollBodies.Length == 0)
            ragdollBodies = GetComponentsInChildren<Rigidbody>(true);

        if (ragdollColliders == null || ragdollColliders.Length == 0)
            ragdollColliders = GetComponentsInChildren<Collider>(true);

        if (rootHipsBody == null && ragdollBodies.Length > 0)
            rootHipsBody = ragdollBodies[0];
    }

    // Keep alive limbs kinematic while standing/animated; enable full physics on death
    private void SetRagdollActive(bool active)
    {
        if (animator != null)
            animator.enabled = !active;

        if (ragdollBodies != null)
        {
            foreach (Rigidbody rb in ragdollBodies)
            {
                if (rb == null) continue;
                rb.isKinematic = !active;
                rb.useGravity = active;
                if (active)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }

        if (ragdollColliders != null)
        {
            foreach (Collider col in ragdollColliders)
            {
                if (col == null) continue;
                col.enabled = active;
            }
        }
    }

    public void SetGoreIntensity(GoreIntensity intensity)
    {
        goreIntensity = intensity;
    }

    public void TakeDamage(float damage, Vector3 hitPoint, Vector3 hitNormal, bool isSharpWeapon)
    {
        if (isDead || damage <= 0f) return;

        currentHealth -= damage;
        lastHitPoint = hitPoint;
        lastHitNormal = hitNormal.sqrMagnitude > 0.0001f ? hitNormal.normalized : Vector3.up;
        lastHitDamage = damage;

        PlayReactionByStrength(damage);

        // 1. Blood spray particle (scaled by gore intensity)
        if (goreIntensity != GoreIntensity.Off && bloodSplashPrefab != null)
        {
            GameObject spray = Instantiate(bloodSplashPrefab, hitPoint, Quaternion.LookRotation(lastHitNormal));
            float scale = goreIntensity == GoreIntensity.High ? 1.3f : (goreIntensity == GoreIntensity.Medium ? 1.0f : 0.6f);
            spray.transform.localScale = Vector3.one * scale;
            Destroy(spray, 4f);
        }

        // 2. Floor/wall blood decals (Medium and High only)
        if (goreIntensity == GoreIntensity.Medium || goreIntensity == GoreIntensity.High)
        {
            SpawnBloodDecal(hitPoint, lastHitNormal);
        }

        // 3. Rupture torso and spill organs below 50% health (High gore + sharp weapon)
        if (goreIntensity == GoreIntensity.High && currentHealth <= maxHealth * 0.5f && !organsExposed && isSharpWeapon)
        {
            SpillOrgans();
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void PlayReactionByStrength(float damage)
    {
        if (damage >= strongAttackThreshold)
        {
            PlayVocalSound(screamClip, VocalType.Scream);
        }
        else if (damage >= mediumAttackThreshold)
        {
            PlayVocalSound(chokeClip, VocalType.Choke);
        }
        else
        {
            PlayVocalSound(gaspClip, VocalType.Gasp);
        }
    }

    private enum VocalType { Gasp, Choke, Scream }

    private void PlayVocalSound(AudioClip assignedClip, VocalType fallbackType)
    {
        if (vocalSource == null) return;

        if (assignedClip != null)
        {
            vocalSource.pitch = Random.Range(0.92f, 1.08f);
            vocalSource.PlayOneShot(assignedClip, vocalVolume);
            return;
        }

        AudioClip generated = CreateFallbackVocalClip(fallbackType);
        if (generated != null)
        {
            vocalSource.pitch = 1f;
            vocalSource.PlayOneShot(generated, vocalVolume);
        }
    }

    // Simple procedural fallback clips so vocal cues work even before importing custom voice audio
    private AudioClip CreateFallbackVocalClip(VocalType type)
    {
        int sampleRate = 22050;
        float duration = type == VocalType.Scream ? 0.65f : (type == VocalType.Choke ? 0.45f : 0.22f);
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = (float)i / sampleCount;
            float env = Mathf.Sin(progress * Mathf.PI);

            if (type == VocalType.Gasp)
            {
                // Quick sharp intake-like pitch sweep
                float freq = Mathf.Lerp(210f, 360f, progress);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.5f;
            }
            else if (type == VocalType.Choke)
            {
                // Strained pulsing throat modulation
                float pulse = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                float freq = Mathf.Lerp(175f, 130f, progress);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * pulse * env * 0.65f;
            }
            else // Scream
            {
                // High-pitched intense shout with slight pitch drop
                float freq = Mathf.Lerp(540f, 380f, progress);
                float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f +
                             Mathf.Sin(2f * Mathf.PI * (freq * 1.5f) * t) * 0.3f;
                samples[i] = wave * env * 0.8f;
            }
        }

        AudioClip clip = AudioClip.Create($"Fallback_{type}", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    void SpawnBloodDecal(Vector3 origin, Vector3 hitNormal)
    {
        if (bloodDecalPrefab == null) return;

        int decalCount = goreIntensity == GoreIntensity.High ? 3 : 1;
        float maxScale = goreIntensity == GoreIntensity.High ? 1.1f : 0.7f;

        for (int i = 0; i < decalCount; i++)
        {
            Vector3 splatterDir = (Vector3.down + Random.insideUnitSphere * 0.65f).normalized;
            if (Physics.Raycast(origin, splatterDir, out RaycastHit hit, 3.5f))
            {
                Quaternion decalRot = Quaternion.LookRotation(hit.normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                GameObject decal = Instantiate(bloodDecalPrefab, hit.point + hit.normal * 0.005f, decalRot);
                decal.transform.localScale = Vector3.one * Random.Range(0.3f, maxScale);
                Destroy(decal, 25f);
            }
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

        bool canDismember = goreIntensity == GoreIntensity.High || goreIntensity == GoreIntensity.Medium;
        if (!canDismember)
        {
            TakeDamage(35f, cutPoint, Vector3.up, true);
            return;
        }

        if (bloodSplashPrefab != null)
        {
            GameObject spray = Instantiate(bloodSplashPrefab, cutPoint, Quaternion.identity);
            Destroy(spray, 4f);
        }

        if (goreIntensity == GoreIntensity.High)
        {
            SpawnBloodDecal(cutPoint, Vector3.up);
        }

        Destroy(limbJoint);
        TakeDamage(45f, cutPoint, Vector3.up, true);
    }

    public void ActivateRagdoll()
    {
        SetRagdollActive(true);

        // Apply a realistic knockback impulse from the killing blow
        Rigidbody targetBody = rootHipsBody;
        if (ragdollBodies != null && ragdollBodies.Length > 0)
        {
            float closestDist = float.MaxValue;
            foreach (Rigidbody rb in ragdollBodies)
            {
                if (rb == null) continue;
                float d = Vector3.SqrMagnitude(rb.worldCenterOfMass - lastHitPoint);
                if (d < closestDist)
                {
                    closestDist = d;
                    targetBody = rb;
                }
            }
        }

        if (targetBody != null)
        {
            Vector3 pushDir = (-lastHitNormal + Vector3.up * 0.25f).normalized;
            float impulse = Mathf.Clamp(lastHitDamage * 0.12f, 2.5f, 14f);
            targetBody.AddForce(pushDir * impulse, ForceMode.Impulse);
        }
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;

        ActivateRagdoll();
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
                newController.goreIntensity = goreIntensity;
                newController.mediumAttackThreshold = mediumAttackThreshold;
                newController.strongAttackThreshold = strongAttackThreshold;
                newController.gaspClip = gaspClip;
                newController.chokeClip = chokeClip;
                newController.screamClip = screamClip;
                newController.vocalVolume = vocalVolume;
                newController.dummyPrefab = dummyPrefab;
                newController.spawnPoint = spawnPoint;
                newController.respawnIndicatorText = respawnIndicatorText;
            }
        }

        Destroy(gameObject);
    }
}
