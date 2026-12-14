using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class WeaponPhysics : MonoBehaviour
{
    [Header("Weapon Stats")]
    public bool isSharp = true;
    public float damageMultiplier = 15f;
    public float dismemberVelocityThreshold = 4.2f;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void OnCollisionEnter(Collision collision)
    {
        float impactSpeed = rb.velocity.magnitude;
        if (impactSpeed < 1.2f) return;

        DummyController dummy = collision.collider.GetComponentInParent<DummyController>();
        if (dummy != null)
        {
            ContactPoint contact = collision.GetContact(0);
            float totalDamage = impactSpeed * damageMultiplier;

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
}
