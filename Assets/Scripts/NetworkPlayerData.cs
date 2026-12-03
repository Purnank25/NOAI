using Unity.Netcode;
using UnityEngine;
using Unity.Collections;

/// <summary>
/// Syncs a player's chosen team across the network.
/// Attach to the Player prefab alongside NetworkObject.
/// </summary>
public class NetworkPlayerData : NetworkBehaviour
{
    /// <summary>Networked team value: 0 = Unassigned, 1 = TeamA, 2 = TeamB.</summary>
    public NetworkVariable<int> Team = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Networked display name.</summary>
    public NetworkVariable<FixedString64Bytes> PlayerName = new NetworkVariable<FixedString64Bytes>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>True once the player has locked in a team and is ready to play.</summary>
    public NetworkVariable<bool> IsReady = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Networked character class index: 0 = Assault, 1 = Vanguard, 2 = Aerial.</summary>
    public NetworkVariable<int> CharacterClass = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ── Server RPCs (called by clients, executed on server) ──────────────

    [ServerRpc]
    public void RequestCharacterClassServerRpc(int classIndex, ServerRpcParams rpcParams = default)
    {
        if (classIndex < 0 || classIndex > 2) return;
        CharacterClass.Value = classIndex;
        Debug.Log($"[Server] Client {OwnerClientId} switched to Character Class {classIndex}.");
    }

    [ServerRpc]
    public void RequestTeamServerRpc(int team, ServerRpcParams rpcParams = default)
    {
        if (team < 1 || team > 2) return;

        // Count how many players are already on the requested team.
        int count = 0;
        foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
        {
            var data = kvp.Value.PlayerObject?.GetComponent<NetworkPlayerData>();
            if (data != null && data.Team.Value == team)
                count++;
        }

        if (count >= 3)
        {
            Debug.Log($"[Server] Team {team} is full (3/3). Rejecting request from client {OwnerClientId}.");
            return;
        }

        Team.Value = team;
        Debug.Log($"[Server] Client {OwnerClientId} joined Team {(team == 1 ? "A" : "B")}.");
    }

    [ServerRpc]
    public void SetReadyServerRpc(bool ready, ServerRpcParams rpcParams = default)
    {
        if (Team.Value == 0)
        {
            Debug.Log($"[Server] Client {OwnerClientId} tried to ready up without a team.");
            return;
        }
        IsReady.Value = ready;
    }

    [ServerRpc]
    public void SetPlayerNameServerRpc(FixedString64Bytes name, ServerRpcParams rpcParams = default)
    {
        PlayerName.Value = name;
    }
}
