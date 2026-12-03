using UnityEngine;

/// <summary>
/// Cross-platform First-Person POV camera controller.
/// Sits on the local Main Camera in the scene.
/// Locks to the player's eye anchor at head height with zero distance.
/// Supports Desktop (Mouse look + cursor lock) and Mobile (Touch swipe look).
/// </summary>
public class FirstPersonCamera : MonoBehaviour
{
    public Transform target;

    [Header("First Person Eye Setup")]
    public Vector3 eyeOffset = new Vector3(0f, 0.75f, 0.15f);
    public float mouseSensitivity = 2.5f;
    public float minPitch = -85f;
    public float maxPitch = 85f;
    public bool lockCursor = false;

    // Backwards-compatibility fields for scenes referencing previous variables
    [HideInInspector] public float distance = 0f;
    [HideInInspector] public float minDistance = 0f;
    [HideInInspector] public float followSmoothing = 0f;
    public Vector3 targetOffset { get => eyeOffset; set => eyeOffset = value; }

    private float yaw;
    private float pitch = 0f;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            yaw = target.eulerAngles.y;
            pitch = 0f;
            lockCursor = !CrossPlatformInput.IsMobilePlatform;
            UpdateCursorState();
        }
        else
        {
            lockCursor = false;
            UpdateCursorState();
        }
    }

    private void Start()
    {
        Camera cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.nearClipPlane = 0.03f;
        }

        if (target != null)
        {
            yaw = target.eulerAngles.y;
            lockCursor = !CrossPlatformInput.IsMobilePlatform;
        }
        else
        {
            lockCursor = false;
        }
        UpdateCursorState();
    }

    private void Update()
    {
        if (target == null)
        {
            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            return;
        }

        // On PC, allow Escape to toggle cursor lock
        if (!CrossPlatformInput.IsMobilePlatform && Input.GetKeyDown(KeyCode.Escape))
        {
            lockCursor = !lockCursor;
            UpdateCursorState();
        }

        // Cross-platform look input (Mouse delta on PC or Touch swipe delta on Mobile)
        Vector2 lookDelta = CrossPlatformInput.LookDelta;

        if (CrossPlatformInput.IsMobilePlatform)
        {
            // Direct touch look on mobile
            yaw += lookDelta.x;
            pitch -= lookDelta.y;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }
        else if (lockCursor)
        {
            // Mouse look on desktop when cursor is locked
            yaw += lookDelta.x * mouseSensitivity;
            pitch -= lookDelta.y * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        // In first person, rotating horizontally (yaw) turns the player's body directly
        target.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // Position camera directly at player's eye level with zero orbit distance
        Vector3 eyeWorldPos = target.position + target.rotation * eyeOffset;
        transform.position = eyeWorldPos;

        // Camera rotates vertically (pitch) and horizontally (yaw)
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    public void UpdateCursorState()
    {
        if (CrossPlatformInput.IsMobilePlatform)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockCursor;
    }
}
