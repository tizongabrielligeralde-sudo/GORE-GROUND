using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

[RequireComponent(typeof(CharacterController))]
public class VRMovementController : MonoBehaviour
{
    [Header("References")]
    public Transform headTransform; // Assign your VRHeadTracker / Camera transform

    [Header("Movement Settings")]
    public float moveSpeed = 3.5f;
    public float gravity = -9.81f;
    public float deadzone = 0.15f;

    [Header("Input Axis Names (Legacy / Bluetooth Gamepad Fallback)")]
    public string horizontalAxis = "Horizontal";
    public string verticalAxis = "Vertical";

    private CharacterController characterController;
    private float verticalVelocity;
    private readonly List<InputDevice> leftHandDevices = new List<InputDevice>();

    void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    void Update()
    {
        Vector2 stickInput = GetLeftJoystickInput();

        // Apply deadzone
        if (stickInput.magnitude < deadzone)
            stickInput = Vector2.zero;

        // Calculate head-relative forward and right vectors on the horizontal plane
        Vector3 forward = headTransform != null ? headTransform.forward : transform.forward;
        Vector3 right = headTransform != null ? headTransform.right : transform.right;

        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 moveDir = (forward * stickInput.y + right * stickInput.x);
        if (moveDir.magnitude > 1f)
            moveDir.Normalize();

        // Gravity handling
        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalVelocity = (moveDir * moveSpeed) + (Vector3.up * verticalVelocity);
        characterController.Move(finalVelocity * Time.deltaTime);
    }

    private Vector2 GetLeftJoystickInput()
    {
        // 1. Try OpenXR / Unity XR Left-Hand Controller primary2DAxis first
        InputDevices.GetDevicesAtXRNode(XRNode.LeftHand, leftHandDevices);
        for (int i = 0; i < leftHandDevices.Count; i++)
        {
            if (leftHandDevices[i].TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 xrAxis) && xrAxis.sqrMagnitude > 0.01f)
            {
                return xrAxis;
            }
        }

        // 2. Fallback to standard Unity Input Manager axes (works with mobile Bluetooth controllers)
        float h = Input.GetAxisRaw(horizontalAxis);
        float v = Input.GetAxisRaw(verticalAxis);
        return new Vector2(h, v);
    }
}
