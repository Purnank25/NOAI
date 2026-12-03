using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Bridges local player input to the networked BombObjective.
/// Dynamically finds the BombObjective when GameScene loads.
/// </summary>
public class BombInputBridge : NetworkBehaviour
{
    private BombObjective bombObjective;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner) return;
        FindBombObjective();
    }

    private void FindBombObjective()
    {
        bombObjective = FindFirstObjectByType<BombObjective>();
    }

    private void Update()
    {
        if (!IsOwner) return;

        if (bombObjective == null)
        {
            FindBombObjective();
            if (bombObjective == null) return;
        }

        bombObjective.HandleLocalInput(transform);
    }
}
