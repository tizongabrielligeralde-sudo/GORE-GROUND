using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class WeaponPhysics : MonoBehaviour
{
    [Header("Weapon Stats")]
    public bool isSharp = true;
    public float damageMultiplier = 15f;
    public float dismemberVelocityThreshold = 4.2f;

    [Header("Impact Feel (Hit-Stop)")]
    public bool enableHitStop = true;
    public float heavyHitSpeedThreshold = 4.0f;
    public float hitStopDuration = 0.035f; // 35ms micro-freeze on heavy hits

    [HideInInspector]
    public DummyController ownerDummy; // Prevents a severed limb from damaging its own body before tearing off

    private Rigidbody rb;
    private static bool isHitStopped = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void OnCollisionEnter(Collision collision)
    {
        float impactSpeed = rb.velocity.magnitude;
        if (impactSpeed < 1.2f) return;

        DummyController dummy = collision.collider.GetComponentInParent<DummyController>();
        if (dummy != null && dummy != ownerDummy)
        {
            ContactPoint contact = collision.GetContact(0);
            float totalDamage = impactSpeed * damageMultiplier;

            if (enableHitStop && impactSpeed >= heavyHitSpeedThreshold && !isHitStopped)
            {
                StartCoroutine(TriggerHitStop());
            }

            if (isSharp && impactSpeed >= dismemberVelocityThreshold)
            {
                CharacterJoint joint = collision.collider.GetComponent<CharacterJoint>();
                if (joint != null)
                {
                    dummy.DismemberLimb(joint, contact.point);
                    return;
                }
            }

            dummy.TakeDamage(totalDamage, contact.point, contact.normal, isSharp);
        }
    }

    private IEnumerator TriggerHitStop()
    {
        isHitStopped = true;
        float originalScale = Time.timeScale;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(hitStopDuration);
        Time.timeScale = originalScale > 0f ? originalScale : 1f;
        isHitStopped = false;
    }
}
