using UnityEngine;

public class HandTrackingMgr : MonoBehaviour
{
    public enum TrackingQuality { Low_30Hz, Medium_60Hz, High_90Hz }
    public enum CameraQualityMode { Low_Fast, High_Detailed }
    public enum CameraFacing { Rear, Front }

    [Header("Tracking & Camera Settings")]
    public TrackingQuality currentQuality = TrackingQuality.Medium_60Hz;
    public CameraQualityMode cameraQuality = CameraQualityMode.High_Detailed;
    public CameraFacing cameraFacing = CameraFacing.Rear;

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

    private WebCamTexture activeWebCam;
    private int requestedCamWidth = 1280;
    private int requestedCamHeight = 720;
    private int requestedCamFPS = 60;
    private bool mirrorHorizontal = false;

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
        ApplyCameraSettings(cameraQuality, cameraFacing);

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

    // Low = lower resolution (320x240) so tracking runs faster on weak cameras
    // High = HD resolution (1280x720) for sharp finger tracking on good cameras
    public void SetCameraQuality(CameraQualityMode mode)
    {
        ApplyCameraSettings(mode, cameraFacing);
    }

    // Rear = standard back camera facing outward (typical mobile VR headset)
    // Front = selfie camera facing user (automatically mirrors X-axis landmarks)
    public void SetCameraFacing(CameraFacing facing)
    {
        ApplyCameraSettings(cameraQuality, facing);
    }

    public void ApplyCameraSettings(CameraQualityMode mode, CameraFacing facing)
    {
        cameraQuality = mode;
        cameraFacing = facing;

        if (cameraQuality == CameraQualityMode.Low_Fast)
        {
            requestedCamWidth = 320;
            requestedCamHeight = 240;
            requestedCamFPS = 60; // Lower pixel count lets weaker phones process frames faster
        }
        else
        {
            requestedCamWidth = 1280;
            requestedCamHeight = 720;
            requestedCamFPS = 60;
        }

        mirrorHorizontal = (cameraFacing == CameraFacing.Front);
        RestartTrackingCamera();
    }

    private void RestartTrackingCamera()
    {
        if (activeWebCam != null && activeWebCam.isPlaying)
        {
            activeWebCam.Stop();
        }

        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices == null || devices.Length == 0) return;

        string chosenDeviceName = devices[0].name;
        bool wantFrontFacing = (cameraFacing == CameraFacing.Front);

        for (int i = 0; i < devices.Length; i++)
        {
            if (devices[i].isFrontFacing == wantFrontFacing)
            {
                chosenDeviceName = devices[i].name;
                break;
            }
        }

        activeWebCam = new WebCamTexture(chosenDeviceName, requestedCamWidth, requestedCamHeight, requestedCamFPS);
        activeWebCam.Play();
    }

    // Helper for MediaPipe / vision landmark conversion: flips X when using Front camera
    public Vector3 ConvertNormalizedLandmarkToLocal(Vector3 normalizedLandmark)
    {
        float x = mirrorHorizontal ? (1f - normalizedLandmark.x) : normalizedLandmark.x;
        float y = 1f - normalizedLandmark.y;
        float z = normalizedLandmark.z;
        return new Vector3((x - 0.5f) * 0.8f, (y - 0.5f) * 0.6f, 0.45f - z * 0.5f);
    }

    public Texture GetCameraFeedTexture()
    {
        return activeWebCam;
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
        // Feed activeWebCam into MediaPipe / OpenXR hand landmark detector
        // Use ConvertNormalizedLandmarkToLocal(landmark) so Front/Rear mirroring is applied automatically
    }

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

        Collider[] weaponHits = Physics.OverlapSphere(handRoot.position, grabRadius, weaponLayer);
        if (weaponHits.Length > 0 && weaponHits[0].attachedRigidbody != null)
        {
            AttachBodyToHand(weaponHits[0].attachedRigidbody, snapToHand: true);
            return;
        }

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

            ConvertLimbToWeapon(heldBody.gameObject);

            grabbedLimbJoint = null;
            grabbedDummy = null;
        }
    }

    private void ConvertLimbToWeapon(GameObject limbObject)
    {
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

    void OnDestroy()
    {
        if (activeWebCam != null && activeWebCam.isPlaying)
            activeWebCam.Stop();
    }
}
