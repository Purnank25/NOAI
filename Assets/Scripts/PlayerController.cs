using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Network-aware cross-platform player controller.
/// Supports Windows (WASD/Space/Shift) and Mobile (Virtual Joystick/Buttons).
/// Movement is synced across the network via NetworkTransform.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 6f;
    public float jumpHeight = 2f;
    public float gravity = -20f;
    public float flightSpeed = 8f;
    public Transform cameraTransform;

    private CharacterController characterController;
    private Vector3 verticalVelocity;
    private Vector3 externalImpulse;

    public void ApplyClassStats(float speed, float jump, float flight)
    {
        moveSpeed = speed;
        jumpHeight = jump;
        flightSpeed = flight;
    }

    public void AddImpulse(Vector3 impulse)
    {
        externalImpulse += impulse;
    }

    public void SetVerticalVelocity(float y)
    {
        verticalVelocity.y = y;
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    private void Update()
    {
        // Only process movement during active gameplay in GameScene
        if (!IsOwner) return;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "GameScene") return;

        // Apply external impulse (e.g. Dash / Slam impulse)
        if (externalImpulse.sqrMagnitude > 0.001f)
        {
            characterController.Move(externalImpulse * Time.deltaTime);
            externalImpulse = Vector3.MoveTowards(externalImpulse, Vector3.zero, 50f * Time.deltaTime);
        }

        // Cross-platform movement input (WASD + Virtual Joystick)
        Vector2 input = CrossPlatformInput.MoveInput;

        Transform movementReference = cameraTransform != null ? cameraTransform : transform;
        Vector3 forward = Vector3.ProjectOnPlane(movementReference.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(movementReference.right, Vector3.up).normalized;
        Vector3 moveDirection = right * input.x + forward * input.y;

        if (forward.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        if (characterController.isGrounded && verticalVelocity.y < 0f)
        {
            verticalVelocity.y = -2f;
        }

        // Jump (Space on PC or JUMP button on Mobile)
        if (characterController.isGrounded && CrossPlatformInput.JumpDown)
        {
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity.y += gravity * Time.deltaTime;
        characterController.Move((moveDirection * moveSpeed + verticalVelocity) * Time.deltaTime);
    }
}
