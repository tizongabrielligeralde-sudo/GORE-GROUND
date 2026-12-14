using UnityEngine;

public class HandTrackingMgr : MonoBehaviour
{
    public enum TrackingQuality { Low_30Hz, Medium_60Hz, High_90Hz }
    public TrackingQuality currentQuality = TrackingQuality.Medium_60Hz;

    [Header("Hand References")]
    public Transform handRoot;
    public LayerMask weaponLayer;
    public LayerMask limbLayer;
    public float grabRadius = 0.14f;
    public float punchDamageMultiplier = 8f;

    [Header("Bare-Handed Limb Ripping")]
    public float ripPullSpeedThreshold = 3.2f;
    public float ripPullDistanceThreshold = 0.35f;

    private Rigidbody heldBody;
    private FixedJoint grabJoint;
    private CharacterJoint grabbedLimbJoint;
    private DummyController grabbedDummy;
    private Vector3 grabStartAnchorWorld;

    private float updateInterval;
    private float timer;
    private Vector3 lastPosition;
    private Vector3 handVelocity;

    void Start()
    {
        SetTrackingQuality(currentQuality);
        if (handRoot != null)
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
        if (handRoot == null) return;

        handVelocity = (handRoot.position - lastPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastPosition = handRoot.position;

        CheckLimbRip();

        timer += Time.deltaTime;
        if (timer < updateInterval) return;
        timer = 0f;

        UpdateHandSkeleton();
    }

    void UpdateHandSkeleton()
    {
        // Map your MediaPipe / OpenXR 21 hand landmarks to your rigged hand bones here
    }

    // Call this from your pinch/fist gesture recognizer
    public void OnPinchStart()
    {
        if (heldBody != null) return;

        // 1. Prioritize grabbing nearby weapons first
        Collider[] weaponHits = Physics.OverlapSphere(handRoot.position, grabRadius, weaponLayer);
        if (weaponHits.Length > 0 && weaponHits[0].attachedRigidbody != null)
        {
            AttachBodyToHand(weaponHits[0].attachedRigidbody, snapToHand: true);
            return;
        }

        // 2. Otherwise check for grabbable dummy limbs (arms, legs, head)
        Collider[] limbHits = Physics.OverlapSphere(handRoot.position, grabRadius, limbLayer);
        if (limbHits.Length > 0 && limbHits[0].attachedRigidbody != null)
        {
            Rigidbody limbRb = limbHits[0].attachedRigidbody;
            grabbedLimbJoint = limbHits[0].GetComponent<CharacterJoint>();
            if (grabbedLimbJoint == null)
                grabbedLimbJoint = limbRb.GetComponent<CharacterJoint>();

            grabbedDummy = limbHits[0].GetComponentInParent<DummyController>();
            grabStartAnchorWorld = limbRb.worldCenterOfMass;

            // Enable physics on this limb so you can tug it
            limbRb.isKinematic = false;
            limbRb.useGravity = true;

            AttachBodyToHand(limbRb, snapToHand: false);
        }
    }

    private void AttachBodyToHand(Rigidbody target, bool snapToHand)
    {
        heldBody = target;
        if (snapToHand)
        {
            heldBody.transform.position = handRoot.position;
            heldBody.transform.rotation = handRoot.rotation;
        }

        grabJoint = gameObject.AddComponent<FixedJoint>();
        grabJoint.connectedBody = heldBody;
        grabJoint.breakForce = Mathf.Infinity;
    }

    private void CheckLimbRip()
    {
        if (heldBody == null || grabbedLimbJoint == null) return;

        float pullSpeed = handVelocity.magnitude;
        float pullDistance = Vector3.Distance(handRoot.position, grabStartAnchorWorld);

        if (pullSpeed >= ripPullSpeedThreshold || pullDistance >= ripPullDistanceThreshold)
        {
            Vector3 ripPoint = grabbedLimbJoint.transform.position;

            if (grabbedDummy != null)
            {
                // DismemberLimb destroys the CharacterJoint, spawns blood, and triggers scream/damage
                grabbedDummy.DismemberLimb(grabbedLimbJoint, ripPoint);
            }
            else
            {
                Destroy(grabbedLimbJoint);
            }

            // Keep holding the torn-off limb so the player can wave or throw it
            grabbedLimbJoint = null;
            grabbedDummy = null;
        }
    }

    public void OnPinchRelease()
    {
        if (grabJoint != null)
        {
            Destroy(grabJoint);
            if (heldBody != null)
            {
                heldBody.velocity = handVelocity * 1.2f; // Throw weapon or severed arm
                heldBody = null;
            }
        }

        grabbedLimbJoint = null;
        grabbedDummy = null;
    }

    // Bare-handed punching when not holding a weapon or limb
    void OnCollisionEnter(Collision collision)
    {
        if (heldBody != null) return;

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
