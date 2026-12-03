using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages the dedicated Character Selection Scene:
/// 3D character showcases (Duelist, Vanguard, Healer), interactive ability breakdown,
/// networked lock-in / readiness, and host transition to GameScene.
/// </summary>
public class CharacterSelectManager : MonoBehaviour
{
    [Header("Scenes")]
    public string gameplaySceneName = "GameScene";
    public string lobbySceneName = "LobbyScene";

    [Header("3D Showcase Setup")]
    public Transform duelistPodium;
    public Transform vanguardPodium;
    public Transform healerPodium;

    public int selectedClassIndex = 0;
    private bool isLockedIn = false;

    public NetworkManager NetManager => NetworkManager.Singleton != null ? NetworkManager.Singleton : FindFirstObjectByType<NetworkManager>();
    public bool IsServer => NetManager != null && NetManager.IsServer;

    private void Start()
    {
        Screen.orientation = ScreenOrientation.AutoRotation;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Sync initial selection from player data if already set
        var data = GetLocalPlayerData();
        if (data != null)
        {
            selectedClassIndex = data.CharacterClass.Value;
        }

        SpawnShowcasePodiumsIfMissing();
    }

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Slowly rotate showcase podiums
        if (duelistPodium != null) duelistPodium.Rotate(Vector3.up, 20f * Time.deltaTime);
        if (vanguardPodium != null) vanguardPodium.Rotate(Vector3.up, 15f * Time.deltaTime);
        if (healerPodium != null) healerPodium.Rotate(Vector3.up, 25f * Time.deltaTime);
    }

    private void SpawnShowcasePodiumsIfMissing()
    {
        if (duelistPodium != null && vanguardPodium != null && healerPodium != null) return;

        // Create 3 podiums in the scene if not pre-placed
        GameObject container = new GameObject("ShowcasePodiums");

        // 1. Duelist (Left)
        GameObject dObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dObj.name = "Showcase_Duelist";
        dObj.transform.SetParent(container.transform);
        dObj.transform.position = new Vector3(-3.2f, 0.9f, 4f);
        dObj.transform.localScale = new Vector3(1f, 1f, 1f);
        Destroy(dObj.GetComponent<Collider>());
        Renderer dRend = dObj.GetComponent<Renderer>();
        if (dRend != null) dRend.material.color = CharacterClassData.GetClass(0).accentColor;
        duelistPodium = dObj.transform;

        // 2. Vanguard (Center)
        GameObject vObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        vObj.name = "Showcase_Vanguard";
        vObj.transform.SetParent(container.transform);
        vObj.transform.position = new Vector3(0f, 0.95f, 3.5f);
        vObj.transform.localScale = new Vector3(1.2f, 1.05f, 1.2f);
        Destroy(vObj.GetComponent<Collider>());
        Renderer vRend = vObj.GetComponent<Renderer>();
        if (vRend != null) vRend.material.color = CharacterClassData.GetClass(1).accentColor;
        vanguardPodium = vObj.transform;

        // 3. Healer (Right)
        GameObject hObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        hObj.name = "Showcase_Healer";
        hObj.transform.SetParent(container.transform);
        hObj.transform.position = new Vector3(3.2f, 0.9f, 4f);
        hObj.transform.localScale = new Vector3(1f, 1f, 1f);
        Destroy(hObj.GetComponent<Collider>());
        Renderer hRend = hObj.GetComponent<Renderer>();
        if (hRend != null) hRend.material.color = CharacterClassData.GetClass(2).accentColor;
        healerPodium = hObj.transform;
    }

    public void SelectClass(int index)
    {
        if (index < 0 || index >= CharacterClassData.Classes.Length) return;
        selectedClassIndex = index;

        var localData = GetLocalPlayerData();
        if (localData != null)
        {
            localData.RequestCharacterClassServerRpc(index);
        }
    }

    public void ToggleLockIn()
    {
        isLockedIn = !isLockedIn;
        var localData = GetLocalPlayerData();
        if (localData != null)
        {
            localData.SetReadyServerRpc(isLockedIn);
        }
    }

    public void LaunchMatch()
    {
        if (!IsServer) return;
        var nm = NetManager;
        if (nm == null) return;

        Debug.Log($"[CharacterSelect] Launching match -> {gameplaySceneName} across the network...");
        nm.SceneManager.LoadScene(gameplaySceneName, LoadSceneMode.Single);
    }

    public void ReturnToLobby()
    {
        if (IsServer)
        {
            var nm = NetManager;
            if (nm != null)
            {
                nm.SceneManager.LoadScene(lobbySceneName, LoadSceneMode.Single);
            }
        }
        else
        {
            SceneManager.LoadScene(lobbySceneName);
        }
    }

    private NetworkPlayerData GetLocalPlayerData()
    {
        var nm = NetManager;
        if (nm == null || nm.LocalClient == null) return null;
        return nm.LocalClient.PlayerObject?.GetComponent<NetworkPlayerData>();
    }

    private bool AllPlayersReady()
    {
        var nm = NetManager;
        if (nm == null || nm.ConnectedClients.Count == 0) return false;

        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data == null || !data.IsReady.Value) return false;
        }
        return true;
    }

    [Header("UI Mode")]
    public bool useLegacyOnGUI = false;

    private void OnGUI()
    {
        if (!useLegacyOnGUI) return;
        float scale = Mathf.Clamp(Screen.height / 720f, 0.85f, 2.0f);

        var titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.RoundToInt(22 * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };

        var boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(13 * scale),
            padding = new RectOffset(12, 12, 12, 12)
        };

        var labelStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(13 * scale) };
        var btnStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(14 * scale), fontStyle = FontStyle.Bold };

        // 1. Top Header Banner
        float topH = 65 * scale;
        GUI.Box(new Rect(10 * scale, 10 * scale, Screen.width - 20 * scale, topH), "");
        GUI.Label(new Rect(20 * scale, 14 * scale, Screen.width - 40 * scale, 30 * scale), "CHARACTER SELECTION", titleStyle);

        var localData = GetLocalPlayerData();
        string teamStr = localData != null ? (localData.Team.Value == 1 ? "TEAM A (BLUE)" : (localData.Team.Value == 2 ? "TEAM B (RED)" : "NO TEAM")) : "";
        Color teamCol = localData != null && localData.Team.Value == 1 ? new Color(0.35f, 0.7f, 1f) : new Color(1f, 0.45f, 0.35f);
        var subHeaderStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter, normal = { textColor = teamCol }, fontStyle = FontStyle.Bold };
        GUI.Label(new Rect(20 * scale, 42 * scale, Screen.width - 40 * scale, 25 * scale), $"YOUR TEAM: {teamStr}  |  SELECT YOUR AGENT BEFORE MATCH START", subHeaderStyle);

        // 2. Character Class Cards (Bottom-Center)
        float cardAreaW = Mathf.Min(Screen.width * 0.95f, 820 * scale);
        float cardAreaH = 210 * scale;
        float cardAreaY = Screen.height - cardAreaH - 75 * scale;
        float cardAreaX = (Screen.width - cardAreaW) / 2;

        GUILayout.BeginArea(new Rect(cardAreaX, cardAreaY, cardAreaW, cardAreaH), boxStyle);

        GUILayout.BeginHorizontal();
        for (int i = 0; i < CharacterClassData.Classes.Length; i++)
        {
            var info = CharacterClassData.Classes[i];
            bool isSelected = (selectedClassIndex == i);

            Color oldBg = GUI.backgroundColor;
            if (isSelected) GUI.backgroundColor = info.accentColor;

            GUILayout.BeginVertical("box", GUILayout.Width((cardAreaW - 35 * scale) / 3));

            var cNameStyle = new GUIStyle(labelStyle)
            {
                fontSize = Mathf.RoundToInt(16 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = info.accentColor }
            };

            GUILayout.Label(info.name.ToUpper(), cNameStyle);
            GUILayout.Label(info.role, new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic });
            GUILayout.Space(4 * scale);

            // Ability block
            var abHeader = new GUIStyle(labelStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Color.yellow } };
            GUILayout.Label($"Ability: {info.abilityName}", abHeader);
            GUILayout.Label(info.abilityDesc, new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(11 * scale) }, GUILayout.Height(40 * scale));

            GUILayout.Label($"Stats: Spd {info.moveSpeed} | Jump {info.jumpHeight} | Mag {info.magazineSize}",
                new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(11 * scale), normal = { textColor = new Color(0.8f, 0.8f, 0.8f) } });

            GUILayout.Space(6 * scale);

            string selectText = isSelected ? "★ ACTIVE AGENT ★" : $"SELECT {info.name.ToUpper()}";
            if (GUILayout.Button(selectText, btnStyle, GUILayout.Height(30 * scale)))
            {
                SelectClass(i);
            }

            GUILayout.EndVertical();
            GUI.backgroundColor = oldBg;
        }
        GUILayout.EndHorizontal();

        GUILayout.EndArea();

        // 3. Team Rosters (Left & Right Sidebars)
        DrawTeamRoster(1, new Rect(15 * scale, topH + 20 * scale, 210 * scale, 200 * scale), scale, labelStyle);
        DrawTeamRoster(2, new Rect(Screen.width - 225 * scale, topH + 20 * scale, 210 * scale, 200 * scale), scale, labelStyle);

        // 4. Bottom Action Bar (Lock In / Launch Match)
        float bottomBarH = 55 * scale;
        float bottomBarY = Screen.height - bottomBarH - 10 * scale;
        Rect bottomArea = new Rect((Screen.width - 550 * scale) / 2, bottomBarY, 550 * scale, bottomBarH);

        GUILayout.BeginArea(bottomArea);
        GUILayout.BeginHorizontal();

        // Lock in button
        Color lockCol = isLockedIn ? Color.green : Color.white;
        string lockText = isLockedIn ? "AGENT LOCKED IN [READY]" : "LOCK IN CHARACTER";
        GUI.color = lockCol;
        if (GUILayout.Button(lockText, btnStyle, GUILayout.Height(48 * scale)))
        {
            ToggleLockIn();
        }
        GUI.color = Color.white;

        // Launch match button (Host only)
        if (IsServer)
        {
            bool ready = AllPlayersReady();
            GUI.enabled = ready;
            GUI.color = ready ? Color.green : Color.gray;
            if (GUILayout.Button(ready ? "LAUNCH MATCH" : "WAITING FOR AGENTS...", btnStyle, GUILayout.Height(48 * scale)))
            {
                LaunchMatch();
            }
            GUI.color = Color.white;
            GUI.enabled = true;
        }

        // Return button
        if (GUILayout.Button("Back to Lobby", btnStyle, GUILayout.Width(110 * scale), GUILayout.Height(48 * scale)))
        {
            ReturnToLobby();
        }

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    private void DrawTeamRoster(int team, Rect rect, float scale, GUIStyle label)
    {
        var nm = NetManager;
        if (nm == null || !nm.IsListening) return;

        GUI.Box(rect, "");
        GUILayout.BeginArea(rect);
        GUILayout.Space(6 * scale);

        string tName = team == 1 ? "TEAM A (BLUE)" : "TEAM B (RED)";
        Color tColor = team == 1 ? new Color(0.35f, 0.7f, 1f) : new Color(1f, 0.45f, 0.35f);
        var tHeader = new GUIStyle(label)
        {
            fontSize = Mathf.RoundToInt(14 * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = tColor }
        };
        GUILayout.Label(tName, tHeader);
        GUILayout.Space(4 * scale);

        int count = 0;
        foreach (var kvp in nm.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data != null && data.Team.Value == team)
            {
                string pName = data.PlayerName.Value.ToString();
                if (string.IsNullOrEmpty(pName)) pName = $"Client {kvp.Key}";
                string cName = CharacterClassData.GetClass(data.CharacterClass.Value).name;
                string lockMark = data.IsReady.Value ? " [LOCKED]" : "";
                Color itemColor = data.IsReady.Value ? Color.green : Color.white;

                var itemStyle = new GUIStyle(label) { fontSize = Mathf.RoundToInt(11 * scale), normal = { textColor = itemColor } };
                GUILayout.Label($"* {pName}\n  [{cName}]{lockMark}", itemStyle);
                count++;
            }
        }

        for (int i = count; i < 3; i++)
        {
            var emptyStyle = new GUIStyle(label) { fontSize = Mathf.RoundToInt(11 * scale), normal = { textColor = new Color(0.6f, 0.6f, 0.6f) } };
            GUILayout.Label("* [Empty Slot]", emptyStyle);
        }

        GUILayout.EndArea();
    }
}
