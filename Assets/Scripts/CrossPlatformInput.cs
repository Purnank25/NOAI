using UnityEngine;

/// <summary>
/// Unified input manager supporting Windows (Keyboard & Mouse) and Mobile (Touch Joystick & Buttons).
/// </summary>
public class CrossPlatformInput : MonoBehaviour
{
    public static CrossPlatformInput Instance { get; private set; }

    [Header("Platform Settings")]
    [Tooltip("If true, shows on-screen touch controls even on PC (for testing).")]
    public bool forceMobileUI = false;

    // Movement & Look inputs
    public static Vector2 MoveInput { get; private set; }
    public static Vector2 LookDelta { get; private set; }

    // Actions
    public static bool JumpDown { get; private set; }
    public static bool JumpHeld { get; private set; }
    public static bool FlyToggleDown { get; private set; }
    public static float FlyVerticalAxis { get; private set; }
    public static bool FireDown { get; private set; }
    public static bool ShieldHeld { get; private set; }
    public static bool SwordToggleDown { get; private set; }
    public static bool ReloadDown { get; private set; }
    public static bool AbilityDown { get; private set; }
    public static bool PlantDown { get; private set; }
    public static bool DefuseDown { get; private set; }

    // Virtual Touch state (fed by touch / mobile controls)
    public static Vector2 VirtualJoystickAxis;
    public static Vector2 VirtualLookDelta;
    public static bool VirtualJumpDown;
    public static bool VirtualJumpHeld;
    public static bool VirtualFlyToggleDown;
    public static float VirtualFlyVerticalAxis;
    public static bool VirtualFireDown;
    public static bool VirtualShieldHeld;
    public static bool VirtualSwordToggleDown;
    public static bool VirtualReloadDown;
    public static bool VirtualAbilityDown;
    public static bool VirtualPlantDown;
    public static bool VirtualDefuseDown;

    public static bool IsMobilePlatform
    {
        get
        {
            if (Instance != null && Instance.forceMobileUI) return true;
            return Application.isMobilePlatform || SystemInfo.deviceType == DeviceType.Handheld;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Update()
    {
        // Toggle mobile UI in Editor with F1 key
        if (Input.GetKeyDown(KeyCode.F1))
        {
            forceMobileUI = !forceMobileUI;
            Debug.Log($"[CrossPlatformInput] Mobile touch overlay set to: {forceMobileUI}");
        }

        // ── 1. MOVEMENT INPUT ──────────────────────────────────────────────
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        Vector2 kbMove = new Vector2(h, v);
        Vector2 combinedMove = kbMove + VirtualJoystickAxis;
        MoveInput = Vector2.ClampMagnitude(combinedMove, 1f);

        // ── 2. LOOK INPUT ──────────────────────────────────────────────────
        float mouseX = Input.GetAxis("Mouse X");
        float mouseY = Input.GetAxis("Mouse Y");
        Vector2 mouseLook = new Vector2(mouseX, mouseY);
        LookDelta = mouseLook + VirtualLookDelta;
        VirtualLookDelta = Vector2.zero; // consumed each frame

        // ── 3. JUMP ────────────────────────────────────────────────────────
        JumpDown = Input.GetKeyDown(KeyCode.Space) || VirtualJumpDown;
        JumpHeld = Input.GetKey(KeyCode.Space) || VirtualJumpHeld;
        VirtualJumpDown = false; // single-frame consume

        // Flight ability removed
        FlyToggleDown = false;
        VirtualFlyToggleDown = false;
        FlyVerticalAxis = 0f;

        // ── 5. COMBAT (Fire, Shield, Sword, Reload) ────────────────────────
        bool pcClickAllowed = !IsMobilePlatform && Cursor.lockState == CursorLockMode.Locked;
        FireDown = (pcClickAllowed && Input.GetMouseButtonDown(0)) || VirtualFireDown;
        VirtualFireDown = false;

        ShieldHeld = Input.GetMouseButton(1) || VirtualShieldHeld;

        SwordToggleDown = Input.GetKeyDown(KeyCode.Q) || VirtualSwordToggleDown;
        VirtualSwordToggleDown = false;

        ReloadDown = Input.GetKeyDown(KeyCode.R) || VirtualReloadDown;
        VirtualReloadDown = false;

        AbilityDown = Input.GetKeyDown(KeyCode.C) || VirtualAbilityDown;
        VirtualAbilityDown = false;

        // ── 6. OBJECTIVES (Plant, Defuse) ──────────────────────────────────
        PlantDown = Input.GetKeyDown(KeyCode.F) || VirtualPlantDown;
        VirtualPlantDown = false;

        DefuseDown = Input.GetKeyDown(KeyCode.Alpha4) || VirtualDefuseDown;
        VirtualDefuseDown = false;
    }
}
