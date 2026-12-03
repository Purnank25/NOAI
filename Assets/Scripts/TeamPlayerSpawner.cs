using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Network-aware team spawner.
/// Reads the player's team from NetworkPlayerData and teleports to the correct spawn point.
/// </summary>
public class TeamPlayerSpawner : NetworkBehaviour
{
    public Transform teamASpawnPoint;
    public Transform teamBSpawnPoint;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        var data = GetComponent<NetworkPlayerData>();
        if (data == null) return;

        // Subscribe so we teleport when the team value changes (e.g. lobby → game start).
        data.Team.OnValueChanged += OnTeamChanged;

        // If a team is already set (late join), teleport now.
        if (data.Team.Value != 0)
        {
            TeleportToTeamSpawn(data.Team.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        var data = GetComponent<NetworkPlayerData>();
        if (data != null)
        {
            data.Team.OnValueChanged -= OnTeamChanged;
        }
        base.OnNetworkDespawn();
    }

    private void OnTeamChanged(int oldTeam, int newTeam)
    {
        // Only teleport on transition into the game, not during lobby selection.
        // The LobbyManager handles the actual teleport at game start.
    }

    public void TeleportToTeamSpawn(int team)
    {
        Transform spawnPoint = team == 1 ? teamASpawnPoint : teamBSpawnPoint;
        if (spawnPoint == null)
        {
            Debug.LogWarning($"Spawn point for team {team} is not assigned.", this);
            return;
        }

        transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
    }
}
