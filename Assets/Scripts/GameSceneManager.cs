using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages the gameplay scene lifecycle: spawn point assignment, in-game cross-platform HUD,
/// camera binding, and exit/disconnect back to the lobby scene.
/// </summary>
public class GameSceneManager : MonoBehaviour
{
    public static GameSceneManager Instance { get; private set; }

    [Header("Spawn Points")]
    public Transform[] teamASpawnPoints = new Transform[3];
    public Transform[] teamBSpawnPoints = new Transform[3];

    private BombObjective bombObjective;

    public bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        bombObjective = FindFirstObjectByType<BombObjective>();

        // Auto-find spawn points if not pre-assigned in inspector
        if (teamASpawnPoints == null || teamASpawnPoints.Length == 0 || teamASpawnPoints[0] == null)
        {
            var a1 = GameObject.Find("TeamA_Spawn1")?.transform;
            var a2 = GameObject.Find("TeamA_Spawn2")?.transform;
            var a3 = GameObject.Find("TeamA_Spawn3")?.transform;
            teamASpawnPoints = new Transform[] { a1, a2, a3 };
        }

        if (teamBSpawnPoints == null || teamBSpawnPoints.Length == 0 || teamBSpawnPoints[0] == null)
        {
            var b1 = GameObject.Find("TeamB_Spawn1")?.transform;
            var b2 = GameObject.Find("TeamB_Spawn2")?.transform;
            var b3 = GameObject.Find("TeamB_Spawn3")?.transform;
            teamBSpawnPoints = new Transform[] { b1, b2, b3 };
        }

        // On server, teleport players to their team spawn points
        if (IsServer)
        {
            TeleportAllPlayersToSpawns();
        }

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        }

        // Bind local camera
        Invoke(nameof(BindLocalCamera), 0.1f);
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
        }
    }

    public void BindLocalCamera()
    {
        var localPlayer = NetworkManager.Singleton?.LocalClient?.PlayerObject;
        if (localPlayer != null)
        {
            var ocs = localPlayer.GetComponent<OwnerCameraSetup>();
            if (ocs != null) ocs.BindCamera();
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        Invoke(nameof(TeleportAllPlayersToSpawns), 0.3f);
    }

    public void TeleportAllPlayersToSpawns()
    {
        if (!IsServer || NetworkManager.Singleton == null) return;

        int teamAIdx = 0;
        int teamBIdx = 0;

        foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
        {
            var playerObj = kvp.Value.PlayerObject;
            if (playerObj == null) continue;

            var data = playerObj.GetComponent<NetworkPlayerData>();
            if (data == null) continue;

            Transform targetSpawn = null;
            if (data.Team.Value == 1 && teamAIdx < teamASpawnPoints.Length)
            {
                targetSpawn = teamASpawnPoints[teamAIdx++];
            }
            else if (data.Team.Value == 2 && teamBIdx < teamBSpawnPoints.Length)
            {
                targetSpawn = teamBSpawnPoints[teamBIdx++];
            }

            if (targetSpawn != null)
            {
                var cc = playerObj.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                playerObj.transform.SetPositionAndRotation(targetSpawn.position, targetSpawn.rotation);
                if (cc != null) cc.enabled = true;
            }
        }
    }

    public void DisconnectToLobby()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.Shutdown();
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("LobbyScene");
    }

    [Header("UI Mode")]
    public bool useLegacyOnGUI = false;

    private void OnGUI()
    {
        if (!useLegacyOnGUI) return;
        float scale = Mathf.Clamp(Screen.height / 720f, 0.85f, 2.2f);
        var labelStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * scale), fontStyle = FontStyle.Bold };
        var btnStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(13 * scale), fontStyle = FontStyle.Bold };

        // 1. Team badge
        var localPlayer = NetworkManager.Singleton?.LocalClient?.PlayerObject;
        var data = localPlayer != null ? localPlayer.GetComponent<NetworkPlayerData>() : null;

        if (data != null)
        {
            string teamName = data.Team.Value == 1 ? "TEAM A (BLUE)" : (data.Team.Value == 2 ? "TEAM B (RED)" : "SPECTATOR");
            Color teamColor = data.Team.Value == 1 ? new Color(0.35f, 0.7f, 1f) : new Color(1f, 0.45f, 0.35f);

            string className = CharacterClassData.GetClass(data.CharacterClass.Value).name;
            var teamStyle = new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(17 * scale), normal = { textColor = teamColor } };
            GUI.Label(new Rect(20 * scale, 15 * scale, 380 * scale, 28 * scale), $"{teamName}  •  {className.ToUpper()}", teamStyle);
        }

        // 2. Ammo display
        var combat = localPlayer != null ? localPlayer.GetComponent<PlayerCombat>() : null;
        if (combat != null)
        {
            string ammoText = combat.IsReloading ? "RELOADING..." : $"AMMO: {combat.ShotsRemaining} / {combat.magazineSize}";
            Color ammoColor = combat.IsReloading ? Color.yellow : Color.white;
            var ammoStyle = new GUIStyle(labelStyle) { normal = { textColor = ammoColor } };
            GUI.Label(new Rect(20 * scale, 45 * scale, 250 * scale, 25 * scale), ammoText, ammoStyle);
        }

        // 3. Class Ability HUD
        var classAbility = localPlayer != null ? localPlayer.GetComponent<PlayerClassAbility>() : null;
        if (classAbility != null)
        {
            string keyHint = CrossPlatformInput.IsMobilePlatform ? "[ABILITY]" : "[C]";
            string statusStr;
            Color statusColor;

            if (classAbility.CooldownRemaining > 0f)
            {
                statusStr = $"{classAbility.CurrentAbilityName.ToUpper()}: {classAbility.CooldownRemaining:F1}s";
                statusColor = new Color(0.75f, 0.75f, 0.75f);
            }
            else
            {
                statusStr = $"{classAbility.CurrentAbilityName.ToUpper()} {keyHint}: READY";
                var classInfo = CharacterClassData.GetClass(classAbility.CurrentClassIndex);
                statusColor = classInfo.accentColor;
            }

            var abStyle = new GUIStyle(labelStyle) { normal = { textColor = statusColor } };
            GUI.Label(new Rect(20 * scale, 72 * scale, 350 * scale, 25 * scale), statusStr, abStyle);
        }

        // 4. Bomb Objective HUD
        if (bombObjective != null)
        {
            if (bombObjective.IsPlanted.Value)
            {
                int secs = Mathf.CeilToInt(bombObjective.TimeRemaining.Value);
                Color bombColor = secs <= 5 ? Color.red : new Color(1f, 0.85f, 0.2f);
                var bStyle = new GUIStyle(labelStyle)
                {
                    fontSize = Mathf.RoundToInt(20 * scale),
                    alignment = TextAnchor.UpperCenter,
                    normal = { textColor = bombColor }
                };
                GUI.Label(new Rect((Screen.width - 300 * scale) / 2, 20 * scale, 300 * scale, 35 * scale), $"BOMB: {secs}s", bStyle);
            }
            else if (localPlayer != null)
            {
                Collider site = bombObjective.GetNearbySite(localPlayer.transform);
                if (site != null && !CrossPlatformInput.IsMobilePlatform)
                {
                    var siteStyle = new GUIStyle(labelStyle)
                    {
                        alignment = TextAnchor.UpperCenter,
                        normal = { textColor = Color.cyan }
                    };
                    GUI.Label(new Rect((Screen.width - 400 * scale) / 2, 20 * scale, 400 * scale, 30 * scale), $"Press [F] to plant at {site.name}", siteStyle);
                }
            }
        }

        // 5. First-Person Reticle / Crosshair (Center screen)
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        float reticleLen = 7f * scale;
        float reticleThick = 2f * scale;
        float reticleGap = 4f * scale;
        Color reticleColor = new Color(1f, 1f, 1f, 0.85f);

        GUI.color = reticleColor;
        GUI.DrawTexture(new Rect(cx - 1.5f * scale, cy - 1.5f * scale, 3f * scale, 3f * scale), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - reticleGap - reticleLen, cy - reticleThick * 0.5f, reticleLen, reticleThick), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx + reticleGap, cy - reticleThick * 0.5f, reticleLen, reticleThick), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - reticleThick * 0.5f, cy - reticleGap - reticleLen, reticleThick, reticleLen), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - reticleThick * 0.5f, cy + reticleGap, reticleThick, reticleLen), Texture2D.whiteTexture);
        GUI.color = Color.white;

        // 6. Exit / Disconnect Button (Top-Right)
        float exitW = 110 * scale;
        float exitH = 34 * scale;
        Rect exitRect = new Rect(Screen.width - exitW - 15 * scale, 15 * scale, exitW, exitH);
        if (GUI.Button(exitRect, "EXIT LOBBY", btnStyle))
        {
            DisconnectToLobby();
        }
    }
}
