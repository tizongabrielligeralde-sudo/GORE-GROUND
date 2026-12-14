using UnityEngine;

public class VRHeadTracker : MonoBehaviour
{
    [Header("Stereoscopic Cameras")]
    public Camera leftEyeCam;
    public Camera rightEyeCam;

    [Header("Settings")]
    public float gyroSensitivity = 1.0f;
    public float ipd = 0.064f; // 64mm default
    public float fov = 90f;

    private Gyroscope gyro;
    private bool gyroSupported;

    void Start()
    {
        gyroSupported = SystemInfo.supportsGyroscope;
        if (gyroSupported)
        {
            gyro = Input.gyro;
            gyro.enabled = true;
        }
        ApplyLensSettings(ipd, fov);
    }

    void Update()
    {
        if (gyroSupported)
        {
            Quaternion deviceRot = new Quaternion(gyro.attitude.x, gyro.attitude.y, -gyro.attitude.z, -gyro.attitude.w);
            Quaternion offsetRot = Quaternion.Euler(90f, 0f, 0f) * deviceRot;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, offsetRot, gyroSensitivity);
        }
    }

    public void ApplyLensSettings(float newIpd, float newFov)
    {
        ipd = newIpd;
        fov = newFov;

        if (leftEyeCam != null)
        {
            leftEyeCam.transform.localPosition = new Vector3(-ipd / 2f, 0f, 0f);
            leftEyeCam.fieldOfView = fov;
        }

        if (rightEyeCam != null)
        {
            rightEyeCam.transform.localPosition = new Vector3(ipd / 2f, 0f, 0f);
            rightEyeCam.fieldOfView = fov;
        }
    }
}
