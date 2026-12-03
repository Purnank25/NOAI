using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

/// <summary>
/// Manages the full lobby lifecycle in LobbyScene: LAN connection, team selection UI (A vs B, max 3 each, max 6 total),
/// ready checks, and network scene transition to GameScene.
/// </summary>
public class LobbyManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] public GameObject playerPrefab;

    [Header("Network Settings")]
    [SerializeField] public ushort port = 7777;
    [SerializeField] public string characterSelectSceneName = "CharacterSelectScene";
    [SerializeField] public string gameplaySceneName = "GameScene";

    // ── State ──────────────────────────────────────────────────────────────
    public const int MaxPlayers = 6;
    public const int MaxPerTeam = 3;

    public enum LobbyState { MainMenu, InLobby }
    public LobbyState state = LobbyState.MainMenu;

    public string hostIP = "127.0.0.1";
    public string joinIP = "127.0.0.1";
    public string playerName = "Player";
    public string statusMessage = "";

    public NetworkManager NetManager => NetworkManager.Singleton != null ? NetworkManager.Singleton : GetComponent<NetworkManager>();
    public bool IsServer => NetManager != null && NetManager.IsServer;

    // ── Unity callbacks ────────────────────────────────────────────────────

    private void Start()
    {
        hostIP = GetLocalIPAddress();
        port = GetFirstAvailablePort(port);
        joinIP = $"{hostIP}:{port}";
        playerName = "Player_" + Random.Range(100, 999);

        Screen.orientation = ScreenOrientation.AutoRotation;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        EnsureTransportSelected();

        var nm = NetManager;
        if (nm != null)
        {
            nm.ConnectionApprovalCallback = OnConnectionApproval;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    private void EnsureTransportSelected()
    {
        var nm = NetManager;
        if (nm != null)
        {
            var transport = nm.GetComponent<UnityTransport>();
            if (transport == null)
            {
                transport = nm.gameObject.AddComponent<UnityTransport>();
            }

            if (nm.NetworkConfig != null && nm.NetworkConfig.NetworkTransport == null)
            {
                nm.NetworkConfig.NetworkTransport = transport;
            }
        }
    }

    private void Update()
    {
        // In LobbyScene, ensure cursor is free and visible
        if (SceneManager.GetActiveScene().name == "LobbyScene")
        {
            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }

    private void OnApplicationQuit()
    {
        Disconnect();
    }

    private void OnDestroy()
    {
        var nm = NetManager;
        if (nm != null)
        {
            if (nm.ConnectionApprovalCallback == OnConnectionApproval)
            {
                nm.ConnectionApprovalCallback = null;
            }
            nm.OnClientConnectedCallback -= OnClientConnected;
            nm.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    // ── Connection approval (server-side: max 6 players) ───────────────────

    private void OnConnectionApproval(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        var nm = NetManager;
        int currentCount = nm != null ? nm.ConnectedClientsIds.Count : 0;
        if (currentCount >= MaxPlayers)
        {
            response.Approved = false;
            response.Reason = "Server is full (max 6 players).";
            Debug.Log("[Server] Rejected connection – lobby full (max 6).");
            return;
        }

        response.Approved = true;
        response.CreatePlayerObject = true;
        response.PlayerPrefabHash = null;
    }

    private void OnClientConnected(ulong clientId)
    {
        Debug.Log($"[Lobby] Client {clientId} connected.");
        if (IsServer)
        {
            var nm = NetManager;
            if (nm != null && nm.ConnectedClients.ContainsKey(clientId))
            {
                var obj = nm.ConnectedClients[clientId].PlayerObject;
                if (obj != null)
                {
                    var data = obj.GetComponent<NetworkPlayerData>();
                    if (data != null && clientId == nm.LocalClientId)
                    {
                        data.SetPlayerNameServerRpc(playerName);
                    }
                }
            }
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        Debug.Log($"[Lobby] Client {clientId} disconnected.");
        var nm = NetManager;
        if (nm != null && clientId == nm.LocalClientId)
        {
            state = LobbyState.MainMenu;
            statusMessage = "Disconnected from host.";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    // ── Host / Join helpers ────────────────────────────────────────────────

    public void HostGame()
    {
        Debug.Log("[Lobby] Starting Host...");
        var nm = NetManager;
        if (nm == null)
        {
            statusMessage = "Error: NetworkManager is missing!";
            Debug.LogError(statusMessage);
            return;
        }

        if (nm.IsListening || nm.IsHost || nm.IsServer)
        {
            state = LobbyState.InLobby;
            return;
        }

        EnsureTransportSelected();

        // Ensure we bind to an available port
        port = GetFirstAvailablePort(port);

        var transport = nm.GetComponent<UnityTransport>();
        transport.SetConnectionData("0.0.0.0", port, "0.0.0.0");
        nm.NetworkConfig.ConnectionApproval = true;
        nm.NetworkConfig.EnableSceneManagement = true;

        if (playerPrefab != null)
        {
            nm.NetworkConfig.PlayerPrefab = playerPrefab;
        }

        bool started = nm.StartHost();
        if (started)
        {
            state = LobbyState.InLobby;
            statusMessage = $"Hosting on LAN: {hostIP}:{port}";
            Debug.Log($"[Lobby] Host started successfully on {hostIP}:{port}");
            Invoke(nameof(SetLocalPlayerName), 0.2f);
        }
        else
        {
            statusMessage = $"Failed to start Host on port {port}.";
            Debug.LogError($"[Lobby] NetworkManager.StartHost() returned false on port {port}.");
        }
    }

    public void JoinGame()
    {
        if (string.IsNullOrWhiteSpace(joinIP))
        {
            statusMessage = "Enter the host's IP address.";
            return;
        }

        string raw = joinIP.Trim();
        string targetIP = raw;
        ushort targetPort = port;

        if (raw.Contains(":"))
        {
            string[] parts = raw.Split(':');
            targetIP = parts[0];
            if (parts.Length > 1 && ushort.TryParse(parts[1], out ushort parsedPort))
            {
                targetPort = parsedPort;
            }
        }

        Debug.Log($"[Lobby] Joining host at {targetIP}:{targetPort}...");
        var nm = NetManager;
        if (nm == null)
        {
            statusMessage = "Error: NetworkManager is missing!";
            Debug.LogError(statusMessage);
            return;
        }

        EnsureTransportSelected();

        var transport = nm.GetComponent<UnityTransport>();
        transport.SetConnectionData(targetIP, targetPort);
        nm.NetworkConfig.ConnectionApproval = true;
        nm.NetworkConfig.EnableSceneManagement = true;

        if (playerPrefab != null)
        {
            nm.NetworkConfig.PlayerPrefab = playerPrefab;
        }

        bool started = nm.StartClient();
        if (started)
        {
            state = LobbyState.InLobby;
            statusMessage = $"Connecting to {targetIP}:{targetPort}...";
            Debug.Log($"[Lobby] Client connecting to {targetIP}:{targetPort}...");
            Invoke(nameof(SetLocalPlayerName), 0.5f);
        }
        else
        {
            statusMessage = $"Failed to connect to {targetIP}:{targetPort}.";
            Debug.LogError("[Lobby] NetworkManager.StartClient() returned false.");
        }
    }

    private void SetLocalPlayerName()
    {
        var nm = NetManager;
        var localPlayer = nm?.LocalClient?.PlayerObject;
        if (localPlayer != null)
        {
            var data = localPlayer.GetComponent<NetworkPlayerData>();
            data?.SetPlayerNameServerRpc(playerName);
        }
    }

    public void Disconnect()
    {
        var nm = NetManager;
        if (nm != null)
        {
            if (nm.IsListening || nm.IsHost || nm.IsServer || nm.IsClient)
            {
                nm.Shutdown();
            }
        }
        state = LobbyState.MainMenu;
        statusMessage = "Disconnected.";
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // ── Game start (Network Scene Loading) ─────────────────────────────────

    public bool AllPlayersReady()
    {
        var nm = NetManager;
        if (nm == null || nm.ConnectedClients.Count == 0)
            return false;

        int teamACount = 0;
        int teamBCount = 0;

        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data == null || !data.IsReady.Value || data.Team.Value == 0)
                return false;

            if (data.Team.Value == 1) teamACount++;
            if (data.Team.Value == 2) teamBCount++;
        }

        return (teamACount > 0 && teamBCount > 0) || nm.ConnectedClients.Count == 1;
    }

    public void StartGame()
    {
        if (!IsServer) return;

        var nm = NetManager;
        if (nm == null) return;

        Debug.Log($"[Lobby] Proceeding to {characterSelectSceneName} across the network for all clients...");
        nm.SceneManager.LoadScene(characterSelectSceneName, LoadSceneMode.Single);
    }

    [Header("UI Mode")]
    public bool useLegacyOnGUI = false;

    private void OnGUI()
    {
        if (!useLegacyOnGUI) return;
        // Only render the Lobby UI while in the LobbyScene!
        if (SceneManager.GetActiveScene().name != "LobbyScene") return;

        float scale = Mathf.Clamp(Screen.height / 720f, 0.85f, 2.0f);

        var boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(14 * scale),
            alignment = TextAnchor.UpperCenter,
            padding = new RectOffset(Mathf.RoundToInt(15 * scale), Mathf.RoundToInt(15 * scale), Mathf.RoundToInt(15 * scale), Mathf.RoundToInt(15 * scale))
        };
        var labelStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(14 * scale) };
        var buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(14 * scale) };
        var fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(14 * scale) };
        var titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.RoundToInt(22 * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };

        switch (state)
        {
            case LobbyState.MainMenu:
                DrawMainMenu(boxStyle, titleStyle, labelStyle, buttonStyle, fieldStyle, scale);
                break;
            case LobbyState.InLobby:
                DrawLobby(boxStyle, titleStyle, labelStyle, buttonStyle, scale);
                break;
        }
    }

    // ── Main Menu ──────────────────────────────────────────────────────────

    private void DrawMainMenu(GUIStyle box, GUIStyle title, GUIStyle label, GUIStyle button, GUIStyle field, float scale)
    {
        float w = Mathf.Min(Screen.width * 0.9f, 480f * scale);
        float h = Mathf.Min(Screen.height * 0.9f, 380f * scale);
        Rect area = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);

        GUILayout.BeginArea(area, box);
        GUILayout.Space(10 * scale);
        GUILayout.Label("MULTIPLAYER LOBBY", title);
        GUILayout.Label("Max 6 Players | Team A vs Team B (3 vs 3)", new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
        GUILayout.Space(12 * scale);

        GUILayout.BeginHorizontal();
        GUILayout.Label("Your Name:", label, GUILayout.Width(95 * scale));
        playerName = GUILayout.TextField(playerName, 20, field, GUILayout.Height(30 * scale));
        GUILayout.EndHorizontal();
        GUILayout.Space(5 * scale);

        GUILayout.BeginHorizontal();
        GUILayout.Label("Your LAN IP:", label, GUILayout.Width(95 * scale));
        GUILayout.Label($"{hostIP}:{port}", new GUIStyle(label) { fontStyle = FontStyle.Bold });
        GUILayout.EndHorizontal();
        GUILayout.Space(5 * scale);

        GUILayout.BeginHorizontal();
        GUILayout.Label("Host Port:", label, GUILayout.Width(95 * scale));
        string portText = GUILayout.TextField(port.ToString(), 6, field, GUILayout.Height(30 * scale));
        if (ushort.TryParse(portText, out ushort parsedPort) && parsedPort > 1024)
        {
            port = parsedPort;
        }
        GUILayout.EndHorizontal();
        GUILayout.Space(10 * scale);

        if (GUILayout.Button("HOST GAME (Create Server)", button, GUILayout.Height(42 * scale)))
        {
            HostGame();
        }

        GUILayout.Space(10 * scale);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Host IP:", label, GUILayout.Width(75 * scale));
        joinIP = GUILayout.TextField(joinIP, 45, field, GUILayout.Height(30 * scale));
        GUILayout.EndHorizontal();

        if (GUILayout.Button("JOIN GAME (Connect to Host)", button, GUILayout.Height(42 * scale)))
        {
            JoinGame();
        }

        GUILayout.Space(8 * scale);
        if (!string.IsNullOrEmpty(statusMessage))
        {
            var msgStyle = new GUIStyle(label) { normal = { textColor = Color.yellow }, alignment = TextAnchor.MiddleCenter };
            GUILayout.Label(statusMessage, msgStyle);
        }

        GUILayout.EndArea();
    }

    // ── Lobby ──────────────────────────────────────────────────────

    private void DrawLobby(GUIStyle box, GUIStyle title, GUIStyle label, GUIStyle button, float scale)
    {
        float w = Mathf.Min(Screen.width * 0.95f, 720f * scale);
        float h = Mathf.Min(Screen.height * 0.95f, 620f * scale);
        Rect area = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);

        var localData = GetLocalPlayerData();

        GUILayout.BeginArea(area, box);
        GUILayout.Space(8 * scale);
        GUILayout.Label("MULTIPLAYER LOBBY", title);

        int totalCount = NetworkManager.Singleton != null ? NetworkManager.Singleton.ConnectedClients.Count : 0;
        GUILayout.Label($"Connected Players: {totalCount} / {MaxPlayers}   |   Host: {hostIP}:{port}",
            new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });

        if (!string.IsNullOrEmpty(statusMessage))
        {
            var msgStyle = new GUIStyle(label) { normal = { textColor = Color.cyan }, alignment = TextAnchor.MiddleCenter };
            GUILayout.Label(statusMessage, msgStyle);
        }

        GUILayout.Space(8 * scale);

        // ── Team Selection (Team A vs Team B) ──
        GUILayout.BeginHorizontal();

        float colW = (w - (40 * scale)) / 2f;

        // ── Team A column ──
        GUILayout.BeginVertical("box", GUILayout.Width(colW));
        var teamATitle = new GUIStyle(label)
        {
            fontSize = Mathf.RoundToInt(15 * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.35f, 0.7f, 1f) }
        };
        int teamACount = CountPlayersInTeam(1);
        GUILayout.Label($"TEAM A ({teamACount}/{MaxPerTeam})", teamATitle);
        GUILayout.Space(3 * scale);

        DrawTeamMembers(1, label);
        GUILayout.Space(6 * scale);

        bool canJoinA = localData != null && localData.Team.Value != 1 && teamACount < MaxPerTeam;
        GUI.enabled = canJoinA;
        if (GUILayout.Button(localData != null && localData.Team.Value == 1 ? "Selected Team A" : "Join Team A", button, GUILayout.Height(30 * scale)))
        {
            localData?.RequestTeamServerRpc(1);
        }
        GUI.enabled = true;
        GUILayout.EndVertical();

        GUILayout.Space(10 * scale);

        // ── Team B column ──
        GUILayout.BeginVertical("box", GUILayout.Width(colW));
        var teamBTitle = new GUIStyle(label)
        {
            fontSize = Mathf.RoundToInt(15 * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, 0.45f, 0.35f) }
        };
        int teamBCount = CountPlayersInTeam(2);
        GUILayout.Label($"TEAM B ({teamBCount}/{MaxPerTeam})", teamBTitle);
        GUILayout.Space(3 * scale);

        DrawTeamMembers(2, label);
        GUILayout.Space(6 * scale);

        bool canJoinB = localData != null && localData.Team.Value != 2 && teamBCount < MaxPerTeam;
        GUI.enabled = canJoinB;
        if (GUILayout.Button(localData != null && localData.Team.Value == 2 ? "Selected Team B" : "Join Team B", button, GUILayout.Height(30 * scale)))
        {
            localData?.RequestTeamServerRpc(2);
        }
        GUI.enabled = true;
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();

        GUILayout.Space(8 * scale);

        // Ready / Start buttons
        if (localData != null && localData.Team.Value != 0)
        {
            string readyLabel = localData.IsReady.Value ? "CANCEL READY" : "READY UP";
            Color readyColor = localData.IsReady.Value ? Color.green : Color.white;
            var readyBtnStyle = new GUIStyle(button) { fontSize = Mathf.RoundToInt(15 * scale), fontStyle = FontStyle.Bold };

            GUI.color = readyColor;
            if (GUILayout.Button(readyLabel, readyBtnStyle, GUILayout.Height(36 * scale)))
            {
                localData.SetReadyServerRpc(!localData.IsReady.Value);
            }
            GUI.color = Color.white;
        }
        else
        {
            var warnStyle = new GUIStyle(label) { normal = { textColor = Color.yellow }, alignment = TextAnchor.MiddleCenter };
            GUILayout.Label("Select a team above before readying up.", warnStyle);
        }

        if (IsServer)
        {
            bool ready = AllPlayersReady();
            GUILayout.Space(4 * scale);
            var startBtn = new GUIStyle(button) { fontSize = Mathf.RoundToInt(15 * scale), fontStyle = FontStyle.Bold };
            GUI.enabled = ready;
            GUI.color = ready ? Color.green : Color.gray;
            if (GUILayout.Button(ready ? "CONTINUE TO CHARACTER SELECT" : "WAITING FOR TEAMS TO READY UP...", startBtn, GUILayout.Height(38 * scale)))
            {
                StartGame();
            }
            GUI.color = Color.white;
            GUI.enabled = true;
        }

        GUILayout.Space(6 * scale);
        if (GUILayout.Button("Disconnect", button, GUILayout.Height(26 * scale)))
        {
            Disconnect();
        }

        GUILayout.EndArea();
    }

    public int CountPlayersInTeam(int team)
    {
        var nm = NetManager;
        if (nm == null || !nm.IsListening) return 0;
        int count = 0;
        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data != null && data.Team.Value == team) count++;
        }
        return count;
    }

    private void DrawTeamMembers(int team, GUIStyle label)
    {
        var nm = NetManager;
        if (nm == null || !nm.IsListening)
            return;

        int count = 0;
        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data != null && data.Team.Value == team)
            {
                string readyMark = data.IsReady.Value ? " [READY]" : " (not ready)";
                Color nameColor = data.IsReady.Value ? Color.green : Color.white;

                string pName = data.PlayerName.Value.ToString();
                if (string.IsNullOrEmpty(pName)) pName = $"Client {kvp.Key}";

                var itemStyle = new GUIStyle(label) { normal = { textColor = nameColor } };
                GUILayout.Label($"  * {pName}{readyMark}", itemStyle);
                count++;
            }
        }

        for (int i = count; i < MaxPerTeam; i++)
        {
            var emptyStyle = new GUIStyle(label) { normal = { textColor = new Color(0.6f, 0.6f, 0.6f) } };
            GUILayout.Label("  * [Empty Slot]", emptyStyle);
        }
    }

    // ── Utilities ─────────────────────────────────────────────────────────

    private NetworkPlayerData GetLocalPlayerData()
    {
        var nm = NetManager;
        if (nm == null || nm.LocalClient == null)
            return null;
        return nm.LocalClient.PlayerObject?.GetComponent<NetworkPlayerData>();
    }

    private static string GetLocalIPAddress()
    {
        try
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    string s = ip.ToString();
                    if (!s.StartsWith("127."))
                        return s;
                }
            }
        }
        catch { }
        return "127.0.0.1";
    }

    public static bool IsPortAvailable(ushort checkPort)
    {
        try
        {
            using (var udp = new UdpClient(new IPEndPoint(IPAddress.Any, checkPort)))
            {
                udp.Close();
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    public static ushort GetFirstAvailablePort(ushort startingPort = 7777)
    {
        for (ushort p = startingPort; p < startingPort + 50; p++)
        {
            if (IsPortAvailable(p))
                return p;
        }
        return startingPort;
    }
}
