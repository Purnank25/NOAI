using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unity Canvas HUD controller for Gameplay (GameScene).
/// Replaces legacy OnGUI with fully editable Canvas GameObjects.
/// </summary>
public class GameCanvasHUD : MonoBehaviour
{
    [Header("Scene Manager Reference")]
    public GameSceneManager sceneManager;

    [Header("HUD Widgets")]
    public TMP_Text teamAndClassBadgeText;
    public TMP_Text ammoDisplayText;
    public TMP_Text abilityStatusText;
    public TMP_Text bombTimerText;
    public TMP_Text plantPromptText;
    public GameObject crosshairContainer;
    public Button exitLobbyButton;

    private BombObjective bombObjective;

    private void Awake()
    {
        if (sceneManager == null)
        {
            sceneManager = FindFirstObjectByType<GameSceneManager>();
        }
    }

    private void Start()
    {
        bombObjective = FindFirstObjectByType<BombObjective>();

        if (exitLobbyButton != null)
        {
            exitLobbyButton.onClick.RemoveAllListeners();
            exitLobbyButton.onClick.AddListener(OnExitClicked);
        }
    }

    private void Update()
    {
        UpdateLocalPlayerHUD();
        UpdateBombHUD();
    }

    private void UpdateLocalPlayerHUD()
    {
        var localPlayer = NetworkManager.Singleton?.LocalClient?.PlayerObject;
        if (localPlayer == null) return;

        // 1. Team & Class Badge
        var data = localPlayer.GetComponent<NetworkPlayerData>();
        if (data != null && teamAndClassBadgeText != null)
        {
            string tColor = data.Team.Value == 1 ? "#3498DB" : (data.Team.Value == 2 ? "#E74C3C" : "#ECF0F1");
            string tName = data.Team.Value == 1 ? "TEAM A (BLUE)" : (data.Team.Value == 2 ? "TEAM B (RED)" : "SPECTATOR");
            string cName = CharacterClassData.GetClass(data.CharacterClass.Value).name;

            teamAndClassBadgeText.text = $"<color={tColor}>{tName}</color>  •  {cName.ToUpper()}";
        }

        // 2. Ammo display
        var combat = localPlayer.GetComponent<PlayerCombat>();
        if (combat != null && ammoDisplayText != null)
        {
            if (combat.IsReloading)
            {
                ammoDisplayText.text = "<color=#F1C40F>RELOADING...</color>";
            }
            else
            {
                ammoDisplayText.text = $"AMMO: {combat.ShotsRemaining} / {combat.magazineSize}";
            }
        }

        // 3. Class Ability readout
        var ability = localPlayer.GetComponent<PlayerClassAbility>();
        if (ability != null && abilityStatusText != null)
        {
            string keyHint = CrossPlatformInput.IsMobilePlatform ? "[ABILITY]" : "[C]";
            if (ability.CooldownRemaining > 0f)
            {
                abilityStatusText.text = $"<color=#BDC3C7>{ability.CurrentAbilityName.ToUpper()}: {ability.CooldownRemaining:F1}s</color>";
            }
            else
            {
                var cInfo = CharacterClassData.GetClass(ability.CurrentClassIndex);
                string hexCol = ColorUtility.ToHtmlStringRGB(cInfo.accentColor);
                abilityStatusText.text = $"<color=#{hexCol}>{ability.CurrentAbilityName.ToUpper()} {keyHint}: READY</color>";
            }
        }
    }

    private void UpdateBombHUD()
    {
        if (bombObjective == null)
        {
            bombObjective = FindFirstObjectByType<BombObjective>();
            if (bombObjective == null) return;
        }

        // Bomb timer
        if (bombTimerText != null)
        {
            if (bombObjective.IsPlanted.Value)
            {
                int secs = Mathf.CeilToInt(bombObjective.TimeRemaining.Value);
                string col = secs <= 5 ? "#E74C3C" : "#F39C12";
                bombTimerText.gameObject.SetActive(true);
                bombTimerText.text = $"<color={col}>BOMB: {secs}s</color>";
            }
            else
            {
                bombTimerText.gameObject.SetActive(false);
            }
        }

        // Plant prompt
        if (plantPromptText != null)
        {
            var localPlayer = NetworkManager.Singleton?.LocalClient?.PlayerObject;
            if (localPlayer != null && !bombObjective.IsPlanted.Value && !CrossPlatformInput.IsMobilePlatform)
            {
                Collider site = bombObjective.GetNearbySite(localPlayer.transform);
                if (site != null)
                {
                    plantPromptText.gameObject.SetActive(true);
                    plantPromptText.text = $"<color=#00FFFF>Press [F] to plant at {site.name}</color>";
                }
                else
                {
                    plantPromptText.gameObject.SetActive(false);
                }
            }
            else
            {
                plantPromptText.gameObject.SetActive(false);
            }
        }
    }

    private void OnExitClicked()
    {
        if (sceneManager != null)
        {
            sceneManager.DisconnectToLobby();
        }
    }
}
