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

    [Header("Weapon Recall (Force Pull)")]
    public float recallRange = 8.0f;
    public float recallPullSpeed = 14.0f;

    private Rigidbody heldBody;
    private FixedJoint grabJoint;
    private CharacterJoint grabbedLimbJoint;
    private DummyController grabbedDummy;
    private Vector3 grabStartAnchorWorld;

    private Rigidbody recallingWeapon;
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
        UpdateWeaponRecall();

        timer += Time.deltaTime;
        if (timer < updateInterval) return;
        timer = 0f;

        UpdateHandSkeleton();
    }

    void UpdateHandSkeleton()
    {
        // Map your MediaPipe / OpenXR 21 hand landmarks to your rigged hand bones here
    }

    // Call this from a controller button, palm-open gesture, or VR menu button to summon a weapon
    public void RecallNearestWeapon()
    {
        if (heldBody != null) return;

        Collider[] nearbyWeapons = Physics.OverlapSphere(handRoot.position, recallRange, weaponLayer);
        float closestDist = float.MaxValue;
        Rigidbody bestCandidate = null;

        foreach (Collider col in nearbyWeapons)
        {
            if (col.attachedRigidbody == null) continue;
            float dist = Vector3.Distance(handRoot.position, col.attachedRigidbody.position);
            if (dist < closestDist)
            {
                closestDist = dist;
                bestCandidate = col.attachedRigidbody;
            }
        }

        recallingWeapon = bestCandidate;
    }

    private void UpdateWeaponRecall()
    {
        if (recallingWeapon == null || heldBody != null)
        {
            recallingWeapon = null;
            return;
        }

        Vector3 toHand = handRoot.position - recallingWeapon.position;
        float dist = toHand.magnitude;

        if (dist <= grabRadius)
        {
            AttachBodyToHand(recallingWeapon, snapToHand: true);
            recallingWeapon = null;
            return;
        }

        recallingWeapon.useGravity = false;
        recallingWeapon.velocity = toHand.normalized * recallPullSpeed;
        recallingWeapon.angularVelocity = Vector3.Lerp(recallingWeapon.angularVelocity, Vector3.zero, Time.deltaTime * 8f);
    }

    public void OnPinchStart()
    {
        if (heldBody != null) return;

        // 1. Prioritize grabbing nearby weapons (including severed limbs converted to weapons)
        Collider[] weaponHits = Physics.OverlapSphere(handRoot.position, grabRadius, weaponLayer);
        if (weaponHits.Length > 0 && weaponHits[0].attachedRigidbody != null)
        {
            AttachBodyToHand(weaponHits[0].attachedRigidbody, snapToHand: true);
            return;
        }

        // 2. Otherwise check for attached dummy limbs to grab and rip off
        Collider[] limbHits = Physics.OverlapSphere(handRoot.position, grabRadius, limbLayer);
        if (limbHits.Length > 0 && limbHits[0].attachedRigidbody != null)
        {
            Rigidbody limbRb = limbHits[0].attachedRigidbody;
            grabbedLimbJoint = limbHits[0].GetComponent<CharacterJoint>();
            if (grabbedLimbJoint == null)
                grabbedLimbJoint = limbRb.GetComponent<CharacterJoint>();

            grabbedDummy = limbHits[0].GetComponentInParent<DummyController>();
            grabStartAnchorWorld = limbRb.worldCenterOfMass;

            limbRb.isKinematic = false;
            limbRb.useGravity = true;

            AttachBodyToHand(limbRb, snapToHand: false);
        }
    }

    private void AttachBodyToHand(Rigidbody target, bool snapToHand)
    {
        heldBody = target;
        heldBody.useGravity = true;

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
                grabbedDummy.DismemberLimb(grabbedLimbJoint, ripPoint);
            }
            else
            {
                Destroy(grabbedLimbJoint);
            }

            // Turn the severed limb into a usable blunt weapon!
            ConvertLimbToWeapon(heldBody.gameObject);

            grabbedLimbJoint = null;
            grabbedDummy = null;
        }
    }

    private void ConvertLimbToWeapon(GameObject limbObject)
    {
        // Put on weapon layer so it can be dropped, recalled, and re-grabbed as a club
        int weaponLayerIndex = FirstLayerFromMask(weaponLayer);
        if (weaponLayerIndex >= 0)
            limbObject.layer = weaponLayerIndex;

        WeaponPhysics limbWeapon = limbObject.GetComponent<WeaponPhysics>();
        if (limbWeapon == null)
            limbWeapon = limbObject.AddComponent<WeaponPhysics>();

        limbWeapon.isSharp = false;
        limbWeapon.damageMultiplier = 12f;
        limbWeapon.ownerDummy = null;
    }

    private int FirstLayerFromMask(LayerMask mask)
    {
        int value = mask.value;
        for (int i = 0; i < 32; i++)
        {
            if ((value & (1 << i)) != 0)
                return i;
        }
        return -1;
    }

    public void OnPinchRelease()
    {
        if (grabJoint != null)
        {
            Destroy(grabJoint);
            if (heldBody != null)
            {
                heldBody.velocity = handVelocity * 1.25f;
                heldBody = null;
            }
        }

        grabbedLimbJoint = null;
        grabbedDummy = null;
    }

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
