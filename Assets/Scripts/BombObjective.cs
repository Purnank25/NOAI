using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Network-aware cross-platform bomb objective.
/// Supports keyboard (F to plant, 4 to defuse) and mobile on-screen action button.
/// Server authoritative with synced state and countdown timer.
/// </summary>
public class BombObjective : NetworkBehaviour
{
    [Header("References")]
    public Collider siteAArea;
    public Collider siteBArea;
    public GameObject bombPrefab;
    public GameObject explosionPrefab;

    [Header("Settings")]
    public float defuseDistance = 2.5f;
    public float countdownDuration = 25f;

    // ── Networked state ────────────────────────────────────────────────────
    public NetworkVariable<bool> IsPlanted = new NetworkVariable<bool>(false);
    public NetworkVariable<float> TimeRemaining = new NetworkVariable<float>(0f);
    public NetworkVariable<Vector3> BombPosition = new NetworkVariable<Vector3>();

    private GameObject plantedBombVisual;

    // ── Server update ──────────────────────────────────────────────────────

    private void Update()
    {
        SyncBombVisual();

        if (IsServer && IsPlanted.Value)
        {
            TimeRemaining.Value -= Time.deltaTime;
            if (TimeRemaining.Value <= 0f)
            {
                Explode();
            }
        }
    }

    private void SyncBombVisual()
    {
        if (IsPlanted.Value && plantedBombVisual == null && bombPrefab != null)
        {
            plantedBombVisual = Instantiate(bombPrefab, BombPosition.Value, Quaternion.identity);
        }
        else if (!IsPlanted.Value && plantedBombVisual != null)
        {
            Destroy(plantedBombVisual);
            plantedBombVisual = null;
        }
    }

    // ── Cross-Platform Client Input ────────────────────────────────────────

    public void HandleLocalInput(Transform playerTransform)
    {
        if (playerTransform == null) return;

        if (IsPlanted.Value)
        {
            bool canDefuse = plantedBombVisual != null &&
                Vector3.Distance(playerTransform.position, BombPosition.Value) <= defuseDistance;

            MobileTouchOverlay.CanDefuseHere = canDefuse;
            MobileTouchOverlay.CanPlantHere = false;

            if (canDefuse && CrossPlatformInput.DefuseDown)
            {
                RequestDefuseRpc();
            }
        }
        else
        {
            Collider nearbySite = GetNearbySite(playerTransform);
            bool canPlant = nearbySite != null;

            MobileTouchOverlay.CanPlantHere = canPlant;
            MobileTouchOverlay.CanDefuseHere = false;

            if (canPlant && CrossPlatformInput.PlantDown)
            {
                Vector3 pos = new Vector3(playerTransform.position.x, nearbySite.transform.position.y, playerTransform.position.z);
                RequestPlantRpc(pos);
            }
        }
    }

    // ── Server RPCs ───────────────────────────────────────────────────────

    [Rpc(SendTo.Server)]
    private void RequestPlantRpc(Vector3 position)
    {
        if (IsPlanted.Value) return;

        BombPosition.Value = position;
        TimeRemaining.Value = countdownDuration;
        IsPlanted.Value = true;
        Debug.Log("[Server] Bomb planted.");
    }

    [Rpc(SendTo.Server)]
    private void RequestDefuseRpc()
    {
        if (!IsPlanted.Value) return;

        IsPlanted.Value = false;
        Debug.Log("[Server] Bomb defused.");
    }

    private void Explode()
    {
        Vector3 pos = BombPosition.Value;
        IsPlanted.Value = false;

        Debug.Log("[Server] Bomb exploded!");
        ExplodeClientRpc(pos);
    }

    [ClientRpc]
    private void ExplodeClientRpc(Vector3 position)
    {
        if (explosionPrefab != null)
        {
            Instantiate(explosionPrefab, position, Quaternion.identity);
        }
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    public Collider GetNearbySite(Transform playerTransform)
    {
        if (playerTransform == null) return null;
        if (IsPlayerInsideSite(playerTransform, siteAArea)) return siteAArea;
        if (IsPlayerInsideSite(playerTransform, siteBArea)) return siteBArea;
        return null;
    }

    private bool IsPlayerInsideSite(Transform playerTransform, Collider siteArea)
    {
        if (siteArea == null) return false;
        Bounds bounds = siteArea.bounds;
        Vector3 playerPos = new Vector3(playerTransform.position.x, bounds.center.y, playerTransform.position.z);
        return bounds.Contains(playerPos);
    }
}
