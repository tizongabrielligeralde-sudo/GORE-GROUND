using UnityEngine;

public class HandTrackingMgr : MonoBehaviour
{
    public enum TrackingQuality { Low_30Hz, Medium_60Hz, High_90Hz }
    public TrackingQuality currentQuality = TrackingQuality.Medium_60Hz;

    [Header("Hand References")]
    public Transform handRoot;
    public LayerMask weaponLayer;
    public float grabRadius = 0.14f;
    public float punchDamageMultiplier = 8f;

    private Rigidbody heldWeapon;
    private FixedJoint grabJoint;
    private float updateInterval;
    private float timer;
    private Vector3 lastPosition;
    private Vector3 handVelocity;

    void Start()
    {
        SetTrackingQuality(currentQuality);
        lastPosition = handRoot.position;
    }

    public void SetTrackingQuality(TrackingQuality quality)
    {
        currentQuality = quality;
        switch (quality)
        {
            case TrackingQuality.Low_30Hz: updateInterval = 1f / 30f; break;
            case TrackingQuality.Medium_60Hz: updateInterval = 1f / 60f; break;
            case TrackingQuality.High_90Hz: updateInterval = 1f / 90f; break;
        }
    }

    void Update()
    {
        handVelocity = (handRoot.position - lastPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastPosition = handRoot.position;

        timer += Time.deltaTime;
        if (timer < updateInterval) return;
        timer = 0f;

        UpdateHandSkeleton();
    }

    void UpdateHandSkeleton()
    {
        // Map your MediaPipe / OpenXR 21 hand landmarks to your rigged hand bones here
    }

    public void OnPinchStart()
    {
        if (heldWeapon != null) return;

        Collider[] hits = Physics.OverlapSphere(handRoot.position, grabRadius, weaponLayer);
        if (hits.Length > 0 && hits[0].attachedRigidbody != null)
        {
            heldWeapon = hits[0].attachedRigidbody;
            heldWeapon.transform.position = handRoot.position;
            heldWeapon.transform.rotation = handRoot.rotation;

            grabJoint = gameObject.AddComponent<FixedJoint>();
            grabJoint.connectedBody = heldWeapon;
            grabJoint.breakForce = Mathf.Infinity;
        }
    }

    public void OnPinchRelease()
    {
        if (grabJoint != null)
        {
            Destroy(grabJoint);
            if (heldWeapon != null)
            {
                heldWeapon.velocity = handVelocity * 1.2f; // Allows throwing weapons
                heldWeapon = null;
            }
        }
    }

    // Allows bare-handed punching when not holding a weapon
    void OnCollisionEnter(Collision collision)
    {
        if (heldWeapon != null) return;

        float punchSpeed = handVelocity.magnitude;
        if (punchSpeed > 2.5f)
        {
            DummyController dummy = collision.collider.GetComponentInParent<DummyController>();
            if (dummy != null)
            {
                ContactPoint contact = collision.GetContact(0);
                dummy.TakeDamage(punchSpeed * punchDamageMultiplier, contact.point, contact.normal, false);
            }
        }
    }
}
