using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unity Canvas UI controller for the Multiplayer Lobby (LobbyScene).
/// Replaces legacy OnGUI with fully editable Canvas GameObjects.
/// </summary>
public class LobbyCanvasUI : MonoBehaviour
{
    [Header("Lobby Manager Reference")]
    public LobbyManager lobbyManager;

    [Header("Main Menu Panel")]
    public GameObject mainMenuPanel;
    public TMP_InputField playerNameInput;
    public TMP_Text hostLanText;
    public TMP_InputField hostPortInput;
    public Button hostGameButton;
    public TMP_InputField joinAddressInput;
    public Button joinGameButton;
    public TMP_Text statusMessageText;

    [Header("In-Lobby Panel")]
    public GameObject inLobbyPanel;
    public TMP_Text lobbySubtitleText;
    public TMP_Text teamATitle;
    public TMP_Text teamAList;
    public Button joinTeamAButton;
    public TMP_Text teamBTitle;
    public TMP_Text teamBList;
    public Button joinTeamBButton;
    public Button readyButton;
    public TMP_Text readyButtonText;
    public Button startMatchButton;
    public TMP_Text startMatchButtonText;
    public Button disconnectButton;

    private void Awake()
    {
        if (lobbyManager == null)
        {
            lobbyManager = FindFirstObjectByType<LobbyManager>();
        }
    }

    private void Start()
    {
        BindEvents();
        SyncInitialValues();
    }

    private void BindEvents()
    {
        if (hostGameButton != null)
        {
            hostGameButton.onClick.RemoveAllListeners();
            hostGameButton.onClick.AddListener(OnHostClicked);
        }

        if (joinGameButton != null)
        {
            joinGameButton.onClick.RemoveAllListeners();
            joinGameButton.onClick.AddListener(OnJoinClicked);
        }

        if (joinTeamAButton != null)
        {
            joinTeamAButton.onClick.RemoveAllListeners();
            joinTeamAButton.onClick.AddListener(() => OnJoinTeamClicked(1));
        }

        if (joinTeamBButton != null)
        {
            joinTeamBButton.onClick.RemoveAllListeners();
            joinTeamBButton.onClick.AddListener(() => OnJoinTeamClicked(2));
        }

        if (readyButton != null)
        {
            readyButton.onClick.RemoveAllListeners();
            readyButton.onClick.AddListener(OnReadyClicked);
        }

        if (startMatchButton != null)
        {
            startMatchButton.onClick.RemoveAllListeners();
            startMatchButton.onClick.AddListener(OnStartMatchClicked);
        }

        if (disconnectButton != null)
        {
            disconnectButton.onClick.RemoveAllListeners();
            disconnectButton.onClick.AddListener(OnDisconnectClicked);
        }

        if (playerNameInput != null)
        {
            playerNameInput.onValueChanged.AddListener(OnPlayerNameChanged);
        }

        if (hostPortInput != null)
        {
            hostPortInput.onValueChanged.AddListener(OnPortChanged);
        }

        if (joinAddressInput != null)
        {
            joinAddressInput.onValueChanged.AddListener(OnJoinAddressChanged);
        }
    }

    private void SyncInitialValues()
    {
        if (lobbyManager == null) return;

        if (playerNameInput != null) playerNameInput.text = lobbyManager.playerName;
        if (hostPortInput != null) hostPortInput.text = lobbyManager.port.ToString();
        if (hostLanText != null) hostLanText.text = $"{lobbyManager.hostIP}:{lobbyManager.port}";
        if (joinAddressInput != null) joinAddressInput.text = lobbyManager.joinIP;
    }

    private void Update()
    {
        if (lobbyManager == null) return;

        bool isMainMenu = (lobbyManager.state == LobbyManager.LobbyState.MainMenu);

        if (mainMenuPanel != null && mainMenuPanel.activeSelf != isMainMenu)
        {
            mainMenuPanel.SetActive(isMainMenu);
        }

        if (inLobbyPanel != null && inLobbyPanel.activeSelf != !isMainMenu)
        {
            inLobbyPanel.SetActive(!isMainMenu);
        }

        if (isMainMenu)
        {
            UpdateMainMenuUI();
        }
        else
        {
            UpdateInLobbyUI();
        }
    }

    private void UpdateMainMenuUI()
    {
        if (statusMessageText != null)
        {
            statusMessageText.text = lobbyManager.statusMessage;
        }

        if (hostLanText != null)
        {
            hostLanText.text = $"{lobbyManager.hostIP}:{lobbyManager.port}";
        }
    }

    private void UpdateInLobbyUI()
    {
        var nm = lobbyManager.NetManager;
        int count = nm != null ? nm.ConnectedClients.Count : 0;

        if (lobbySubtitleText != null)
        {
            lobbySubtitleText.text = $"Connected: {count} / {LobbyManager.MaxPlayers}  |  Host: {lobbyManager.hostIP}:{lobbyManager.port}";
        }

        var localData = GetLocalPlayerData();

        // Team A UI
        int teamACount = lobbyManager.CountPlayersInTeam(1);
        if (teamATitle != null) teamATitle.text = $"TEAM A ({teamACount}/{LobbyManager.MaxPerTeam})";
        if (teamAList != null) teamAList.text = BuildTeamListText(1);
        if (joinTeamAButton != null)
        {
            bool canJoinA = (localData != null && localData.Team.Value != 1 && teamACount < LobbyManager.MaxPerTeam);
            joinTeamAButton.interactable = canJoinA;
        }

        // Team B UI
        int teamBCount = lobbyManager.CountPlayersInTeam(2);
        if (teamBTitle != null) teamBTitle.text = $"TEAM B ({teamBCount}/{LobbyManager.MaxPerTeam})";
        if (teamBList != null) teamBList.text = BuildTeamListText(2);
        if (joinTeamBButton != null)
        {
            bool canJoinB = (localData != null && localData.Team.Value != 2 && teamBCount < LobbyManager.MaxPerTeam);
            joinTeamBButton.interactable = canJoinB;
        }

        // Ready Button UI
        if (readyButton != null && localData != null)
        {
            bool hasTeam = localData.Team.Value != 0;
            readyButton.interactable = hasTeam;
            if (readyButtonText != null)
            {
                readyButtonText.text = localData.IsReady.Value ? "CANCEL READY" : "READY UP";
            }
            var colors = readyButton.colors;
            colors.normalColor = localData.IsReady.Value ? new Color(0.2f, 0.8f, 0.3f) : Color.white;
            readyButton.colors = colors;
        }

        // Host Start Button UI
        if (startMatchButton != null)
        {
            bool isHost = lobbyManager.IsServer;
            startMatchButton.gameObject.SetActive(isHost);
            if (isHost)
            {
                bool allReady = lobbyManager.AllPlayersReady();
                startMatchButton.interactable = allReady;
                if (startMatchButtonText != null)
                {
                    startMatchButtonText.text = allReady ? "CONTINUE TO CHARACTER SELECT" : "WAITING FOR TEAMS TO READY UP...";
                }
            }
        }
    }

    private string BuildTeamListText(int team)
    {
        var nm = lobbyManager.NetManager;
        if (nm == null || !nm.IsListening) return "";

        string result = "";
        int count = 0;

        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data != null && data.Team.Value == team)
            {
                string pName = data.PlayerName.Value.ToString();
                if (string.IsNullOrEmpty(pName)) pName = $"Client {kvp.Key}";
                string readyTag = data.IsReady.Value ? " <color=#2ECC71>[READY]</color>" : " <color=#BDC3C7>(waiting)</color>";
                result += $"• {pName}{readyTag}\n";
                count++;
            }
        }

        for (int i = count; i < LobbyManager.MaxPerTeam; i++)
        {
            result += "• <color=#7F8C8D>[Empty Slot]</color>\n";
        }

        return result.TrimEnd();
    }

    private NetworkPlayerData GetLocalPlayerData()
    {
        var nm = lobbyManager?.NetManager;
        if (nm == null || nm.LocalClient == null) return null;
        return nm.LocalClient.PlayerObject?.GetComponent<NetworkPlayerData>();
    }

    // ── Input & Button Handlers ───────────────────────────────────────────

    private void OnPlayerNameChanged(string newName)
    {
        if (lobbyManager != null) lobbyManager.playerName = newName;
    }

    private void OnPortChanged(string newPort)
    {
        if (lobbyManager != null && ushort.TryParse(newPort, out ushort parsed))
        {
            lobbyManager.port = parsed;
        }
    }

    private void OnJoinAddressChanged(string newAddress)
    {
        if (lobbyManager != null) lobbyManager.joinIP = newAddress;
    }

    private void OnHostClicked()
    {
        if (lobbyManager != null) lobbyManager.HostGame();
    }

    private void OnJoinClicked()
    {
        if (lobbyManager != null) lobbyManager.JoinGame();
    }

    private void OnJoinTeamClicked(int team)
    {
        var localData = GetLocalPlayerData();
        localData?.RequestTeamServerRpc(team);
    }

    private void OnReadyClicked()
    {
        var localData = GetLocalPlayerData();
        if (localData != null && localData.Team.Value != 0)
        {
            localData.SetReadyServerRpc(!localData.IsReady.Value);
        }
    }

    private void OnStartMatchClicked()
    {
        if (lobbyManager != null) lobbyManager.StartGame();
    }

    private void OnDisconnectClicked()
    {
        if (lobbyManager != null) lobbyManager.Disconnect();
    }
}
