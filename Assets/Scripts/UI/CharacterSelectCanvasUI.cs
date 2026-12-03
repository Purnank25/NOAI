using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unity Canvas UI controller for the Character Selection Scene (CharacterSelectScene).
/// Replaces legacy OnGUI with fully editable Canvas GameObjects.
/// </summary>
public class CharacterSelectCanvasUI : MonoBehaviour
{
    [Header("Manager Reference")]
    public CharacterSelectManager selectManager;

    [Header("Header")]
    public TMP_Text headerTitleText;
    public TMP_Text headerSubtitleText;

    [Header("Character Cards")]
    public Button selectDuelistButton;
    public TMP_Text selectDuelistButtonText;
    public Image duelistCardOutline;

    public Button selectVanguardButton;
    public TMP_Text selectVanguardButtonText;
    public Image vanguardCardOutline;

    public Button selectHealerButton;
    public TMP_Text selectHealerButtonText;
    public Image healerCardOutline;

    [Header("Team Rosters")]
    public TMP_Text teamAText;
    public TMP_Text teamBText;

    [Header("Action Controls")]
    public Button lockInButton;
    public TMP_Text lockInButtonText;
    public Button launchMatchButton;
    public TMP_Text launchMatchButtonText;
    public Button backToLobbyButton;

    private void Awake()
    {
        if (selectManager == null)
        {
            selectManager = FindFirstObjectByType<CharacterSelectManager>();
        }
    }

    private void Start()
    {
        BindEvents();
    }

    private void BindEvents()
    {
        if (selectDuelistButton != null)
        {
            selectDuelistButton.onClick.RemoveAllListeners();
            selectDuelistButton.onClick.AddListener(() => selectManager?.SelectClass(0));
        }

        if (selectVanguardButton != null)
        {
            selectVanguardButton.onClick.RemoveAllListeners();
            selectVanguardButton.onClick.AddListener(() => selectManager?.SelectClass(1));
        }

        if (selectHealerButton != null)
        {
            selectHealerButton.onClick.RemoveAllListeners();
            selectHealerButton.onClick.AddListener(() => selectManager?.SelectClass(2));
        }

        if (lockInButton != null)
        {
            lockInButton.onClick.RemoveAllListeners();
            lockInButton.onClick.AddListener(() => selectManager?.ToggleLockIn());
        }

        if (launchMatchButton != null)
        {
            launchMatchButton.onClick.RemoveAllListeners();
            launchMatchButton.onClick.AddListener(() => selectManager?.LaunchMatch());
        }

        if (backToLobbyButton != null)
        {
            backToLobbyButton.onClick.RemoveAllListeners();
            backToLobbyButton.onClick.AddListener(() => selectManager?.ReturnToLobby());
        }
    }

    private void Update()
    {
        if (selectManager == null) return;

        UpdateHeaderUI();
        UpdateCardsUI();
        UpdateRostersUI();
        UpdateActionButtonsUI();
    }

    private void UpdateHeaderUI()
    {
        var localData = GetLocalPlayerData();
        if (localData != null && headerSubtitleText != null)
        {
            string tName = localData.Team.Value == 1 ? "<color=#3498DB>TEAM A (BLUE)</color>" : "<color=#E74C3C>TEAM B (RED)</color>";
            headerSubtitleText.text = $"YOUR TEAM: {tName}   |   CHOOSE YOUR AGENT BEFORE LAUNCH";
        }
    }

    private void UpdateCardsUI()
    {
        int selected = selectManager.selectedClassIndex;

        // Duelist (0)
        bool isDuelist = (selected == 0);
        if (selectDuelistButtonText != null)
            selectDuelistButtonText.text = isDuelist ? "★ ACTIVE AGENT ★" : "SELECT DUELIST";
        if (duelistCardOutline != null)
            duelistCardOutline.color = isDuelist ? CharacterClassData.GetClass(0).accentColor : new Color(0.2f, 0.2f, 0.2f);

        // Vanguard (1)
        bool isVanguard = (selected == 1);
        if (selectVanguardButtonText != null)
            selectVanguardButtonText.text = isVanguard ? "★ ACTIVE AGENT ★" : "SELECT VANGUARD";
        if (vanguardCardOutline != null)
            vanguardCardOutline.color = isVanguard ? CharacterClassData.GetClass(1).accentColor : new Color(0.2f, 0.2f, 0.2f);

        // Healer (2)
        bool isHealer = (selected == 2);
        if (selectHealerButtonText != null)
            selectHealerButtonText.text = isHealer ? "★ ACTIVE AGENT ★" : "SELECT HEALER";
        if (healerCardOutline != null)
            healerCardOutline.color = isHealer ? CharacterClassData.GetClass(2).accentColor : new Color(0.2f, 0.2f, 0.2f);
    }

    private void UpdateRostersUI()
    {
        if (teamAText != null) teamAText.text = BuildRosterText(1);
        if (teamBText != null) teamBText.text = BuildRosterText(2);
    }

    private string BuildRosterText(int team)
    {
        var nm = selectManager.NetManager;
        if (nm == null || !nm.IsListening) return "";

        string res = "";
        int count = 0;

        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data != null && data.Team.Value == team)
            {
                string pName = data.PlayerName.Value.ToString();
                if (string.IsNullOrEmpty(pName)) pName = $"Client {kvp.Key}";
                string cName = CharacterClassData.GetClass(data.CharacterClass.Value).name;
                string lockTag = data.IsReady.Value ? " <color=#2ECC71>[LOCKED]</color>" : " <color=#BDC3C7>(selecting)</color>";
                res += $"• {pName}\n  [{cName}]{lockTag}\n";
                count++;
            }
        }

        for (int i = count; i < 3; i++)
        {
            res += "• <color=#7F8C8D>[Empty Slot]</color>\n";
        }

        return res.TrimEnd();
    }

    private void UpdateActionButtonsUI()
    {
        var localData = GetLocalPlayerData();

        // Lock in button
        if (lockInButton != null && localData != null)
        {
            bool ready = localData.IsReady.Value;
            if (lockInButtonText != null)
            {
                lockInButtonText.text = ready ? "AGENT LOCKED IN [READY]" : "LOCK IN CHARACTER";
            }
            var colors = lockInButton.colors;
            colors.normalColor = ready ? new Color(0.2f, 0.8f, 0.3f) : Color.white;
            lockInButton.colors = colors;
        }

        // Host launch button
        if (launchMatchButton != null)
        {
            bool isHost = selectManager.IsServer;
            launchMatchButton.gameObject.SetActive(isHost);
            if (isHost)
            {
                bool allReady = AllPlayersReady();
                launchMatchButton.interactable = allReady;
                if (launchMatchButtonText != null)
                {
                    launchMatchButtonText.text = allReady ? "LAUNCH MATCH" : "WAITING FOR AGENTS...";
                }
            }
        }
    }

    private bool AllPlayersReady()
    {
        var nm = selectManager?.NetManager;
        if (nm == null || nm.ConnectedClients.Count == 0) return false;

        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data == null || !data.IsReady.Value) return false;
        }
        return true;
    }

    private NetworkPlayerData GetLocalPlayerData()
    {
        var nm = selectManager?.NetManager;
        if (nm == null || nm.LocalClient == null) return null;
        return nm.LocalClient.PlayerObject?.GetComponent<NetworkPlayerData>();
    }
}
