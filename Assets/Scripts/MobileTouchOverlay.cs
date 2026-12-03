using UnityEngine;

/// <summary>
/// On-screen mobile touch controls: Virtual Joystick, Touch Swipe Camera Look, and Action Buttons.
/// Automatically active on Mobile platforms, or on PC when forceMobileUI is enabled.
/// </summary>
public class MobileTouchOverlay : MonoBehaviour
{
    [Header("Sensitivity")]
    public float touchLookSensitivity = 0.25f;

    // Joystick state
    private bool isJoystickActive = false;
    private int joystickFingerId = -1;
    private Vector2 joystickCenter;
    private Vector2 joystickPosition;
    private float joystickRadius = 80f;

    // Look touch state
    private int lookFingerId = -1;
    private Vector2 lastLookPos;

    // Context flags for plant/defuse
    public static bool CanPlantHere = false;
    public static bool CanDefuseHere = false;

    private void Start()
    {
        // Adjust joystick radius based on screen density
        float scale = Screen.height / 720f;
        joystickRadius = 75f * Mathf.Clamp(scale, 0.8f, 2.5f);
    }

    private void Update()
    {
        if (!CrossPlatformInput.IsMobilePlatform)
        {
            CrossPlatformInput.VirtualJoystickAxis = Vector2.zero;
            return;
        }

        ProcessTouchInput();
    }

    private void ProcessTouchInput()
    {
        // If no touches (e.g. testing in editor with mouse)
        if (Input.touchCount == 0)
        {
            ProcessMouseFallback();
            return;
        }

        // ── Process Multi-Touch ────────────────────────────────────────────
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            Vector2 screenPos = touch.position;
            // Invert Y for GUI coordinates
            Vector2 guiPos = new Vector2(screenPos.x, Screen.height - screenPos.y);

            // Left half of screen: Movement Joystick
            if (screenPos.x < Screen.width * 0.45f && screenPos.y < Screen.height * 0.7f)
            {
                if (touch.phase == TouchPhase.Began && !isJoystickActive)
                {
                    isJoystickActive = true;
                    joystickFingerId = touch.fingerId;
                    joystickCenter = guiPos;
                    joystickPosition = guiPos;
                }
                else if (touch.fingerId == joystickFingerId)
                {
                    if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                    {
                        Vector2 offset = guiPos - joystickCenter;
                        offset = Vector2.ClampMagnitude(offset, joystickRadius);
                        joystickPosition = joystickCenter + offset;

                        // Normalize (-1 to 1) with Y inverted for forward
                        CrossPlatformInput.VirtualJoystickAxis = new Vector2(offset.x / joystickRadius, -offset.y / joystickRadius);
                    }
                    else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        isJoystickActive = false;
                        joystickFingerId = -1;
                        CrossPlatformInput.VirtualJoystickAxis = Vector2.zero;
                    }
                }
            }
            // Right half of screen: Camera Swipe Look (avoiding the button area at bottom-right)
            else if (screenPos.x >= Screen.width * 0.45f && screenPos.y > Screen.height * 0.35f)
            {
                if (touch.phase == TouchPhase.Began && lookFingerId == -1)
                {
                    lookFingerId = touch.fingerId;
                    lastLookPos = screenPos;
                }
                else if (touch.fingerId == lookFingerId)
                {
                    if (touch.phase == TouchPhase.Moved)
                    {
                        Vector2 delta = touch.position - lastLookPos;
                        CrossPlatformInput.VirtualLookDelta += new Vector2(delta.x, delta.y) * touchLookSensitivity;
                        lastLookPos = touch.position;
                    }
                    else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        lookFingerId = -1;
                    }
                }
            }
        }

        // Safety reset if finger ended
        if (isJoystickActive && !IsFingerActive(joystickFingerId))
        {
            isJoystickActive = false;
            joystickFingerId = -1;
            CrossPlatformInput.VirtualJoystickAxis = Vector2.zero;
        }

        if (lookFingerId != -1 && !IsFingerActive(lookFingerId))
        {
            lookFingerId = -1;
        }
    }

    private bool IsFingerActive(int fingerId)
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            if (Input.GetTouch(i).fingerId == fingerId) return true;
        }
        return false;
    }

    private void ProcessMouseFallback()
    {
        // For Editor testing of touch controls with mouse
        if (Input.GetMouseButton(0))
        {
            Vector2 mousePos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (mousePos.x < Screen.width * 0.4f && mousePos.y > Screen.height * 0.5f)
            {
                if (!isJoystickActive)
                {
                    isJoystickActive = true;
                    joystickCenter = mousePos;
                    joystickPosition = mousePos;
                }
                else
                {
                    Vector2 offset = mousePos - joystickCenter;
                    offset = Vector2.ClampMagnitude(offset, joystickRadius);
                    joystickPosition = joystickCenter + offset;
                    CrossPlatformInput.VirtualJoystickAxis = new Vector2(offset.x / joystickRadius, -offset.y / joystickRadius);
                }
            }
        }
        else if (isJoystickActive)
        {
            isJoystickActive = false;
            CrossPlatformInput.VirtualJoystickAxis = Vector2.zero;
        }
    }

    // ── OnGUI Touch Buttons ───────────────────────────────────────────────

    private void OnGUI()
    {
        if (!CrossPlatformInput.IsMobilePlatform) return;

        float uiScale = Mathf.Clamp(Screen.height / 720f, 0.85f, 2.2f);
        float btnSize = 65f * uiScale;
        float padding = 15f * uiScale;

        // Button style
        GUIStyle btnStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = Mathf.RoundToInt(15 * uiScale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        // ── Draw Joystick ──────────────────────────────────────────────────
        if (isJoystickActive)
        {
            // Base circle
            GUI.color = new Color(1f, 1f, 1f, 0.25f);
            GUI.Box(new Rect(joystickCenter.x - joystickRadius, joystickCenter.y - joystickRadius, joystickRadius * 2, joystickRadius * 2), "");

            // Knob
            float knobSize = 45f * uiScale;
            GUI.color = new Color(0.4f, 0.8f, 1f, 0.85f);
            GUI.Box(new Rect(joystickPosition.x - knobSize / 2, joystickPosition.y - knobSize / 2, knobSize, knobSize), "");
            GUI.color = Color.white;
        }
        else
        {
            // Subtle hint for joystick area
            float defaultX = 120f * uiScale;
            float defaultY = Screen.height - (120f * uiScale);
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.Box(new Rect(defaultX - joystickRadius, defaultY - joystickRadius, joystickRadius * 2, joystickRadius * 2), "MOVE");
            GUI.color = Color.white;
        }

        // ── Right Side Action Buttons ──────────────────────────────────────
        float rightX = Screen.width - padding - btnSize;
        float bottomY = Screen.height - padding - btnSize;

        // 1. FIRE Button (Big red/orange)
        GUI.color = new Color(1f, 0.35f, 0.25f, 0.9f);
        float fireSize = btnSize * 1.25f;
        Rect fireRect = new Rect(rightX - (fireSize - btnSize), bottomY - (fireSize - btnSize) / 2, fireSize, fireSize);
        if (GUI.RepeatButton(fireRect, "FIRE", btnStyle))
        {
            CrossPlatformInput.VirtualFireDown = true;
        }

        // 2. JUMP Button
        GUI.color = new Color(0.2f, 0.7f, 1f, 0.85f);
        Rect jumpRect = new Rect(rightX - btnSize * 1.3f, bottomY - btnSize * 0.1f, btnSize, btnSize);
        if (GUI.RepeatButton(jumpRect, "JUMP", btnStyle))
        {
            CrossPlatformInput.VirtualJumpDown = true;
            CrossPlatformInput.VirtualJumpHeld = true;
        }

        // 3. SHIELD Button (Hold)
        GUI.color = new Color(0.3f, 0.9f, 0.6f, 0.85f);
        Rect shieldRect = new Rect(rightX, bottomY - btnSize * 1.4f, btnSize, btnSize);
        CrossPlatformInput.VirtualShieldHeld = GUI.RepeatButton(shieldRect, "SHIELD", btnStyle);

        // 4. SWORD Toggle Button
        GUI.color = new Color(0.85f, 0.5f, 1f, 0.85f);
        Rect swordRect = new Rect(rightX - btnSize * 1.25f, bottomY - btnSize * 1.25f, btnSize, btnSize);
        if (GUI.Button(swordRect, "SWORD", btnStyle))
        {
            CrossPlatformInput.VirtualSwordToggleDown = true;
        }

        // 6. RELOAD Button
        GUI.color = Color.white;
        Rect reloadRect = new Rect(rightX - btnSize * 0.6f, bottomY - btnSize * 2.25f, btnSize, btnSize * 0.75f);
        if (GUI.Button(reloadRect, "RELOAD", btnStyle))
        {
            CrossPlatformInput.VirtualReloadDown = true;
        }

        // 7. ABILITY Button (With class-specific name & cooldown display)
        var localObj = Unity.Netcode.NetworkManager.Singleton?.LocalClient?.PlayerObject;
        var classAbility = localObj != null ? localObj.GetComponent<PlayerClassAbility>() : null;
        string abilityBtnText = "ABILITY";
        if (classAbility != null)
        {
            if (classAbility.CooldownRemaining > 0f)
            {
                abilityBtnText = $"{classAbility.CurrentAbilityName}\n({classAbility.CooldownRemaining:F1}s)";
                GUI.color = new Color(0.7f, 0.7f, 0.7f, 0.75f);
            }
            else
            {
                abilityBtnText = $"{classAbility.CurrentAbilityName}\n[READY]";
                var classInfo = CharacterClassData.GetClass(classAbility.CurrentClassIndex);
                GUI.color = classInfo.accentColor;
            }
        }
        else
        {
            GUI.color = new Color(0.3f, 0.8f, 1f, 0.85f);
        }

        Rect abilityRect = new Rect(rightX - btnSize * 1.85f, bottomY - btnSize * 2.25f, btnSize * 1.15f, btnSize * 0.8f);
        if (GUI.Button(abilityRect, abilityBtnText, btnStyle))
        {
            CrossPlatformInput.VirtualAbilityDown = true;
            if (classAbility != null && classAbility.IsAbilityReady)
            {
                classAbility.TriggerAbility();
            }
        }

        // 8. Context PLANT / DEFUSE Button (Glowing green/yellow when available)
        if (CanPlantHere || CanDefuseHere)
        {
            string actionText = CanPlantHere ? "PLANT BOMB" : "DEFUSE BOMB";
            GUI.color = CanPlantHere ? new Color(0.2f, 1f, 0.4f, 0.95f) : new Color(1f, 0.8f, 0.2f, 0.95f);
            float actionW = 160f * uiScale;
            float actionH = 50f * uiScale;
            Rect actionRect = new Rect((Screen.width - actionW) / 2, Screen.height - actionH - 40f * uiScale, actionW, actionH);

            if (GUI.Button(actionRect, actionText, btnStyle))
            {
                if (CanPlantHere) CrossPlatformInput.VirtualPlantDown = true;
                if (CanDefuseHere) CrossPlatformInput.VirtualDefuseDown = true;
            }
        }

        GUI.color = Color.white;
    }
}
