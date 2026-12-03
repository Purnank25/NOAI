using Unity.Netcode;
using UnityEngine;
using System.Collections;
using UnityEngine.Rendering;

/// <summary>
/// Network-aware cross-platform player combat.
/// Supports Windows (Mouse/Keyboard) and Mobile (Touch buttons).
/// Weapon visuals and projectile spawning are synced across all clients.
/// </summary>
public class PlayerCombat : NetworkBehaviour
{
    public Camera aimCamera;
    public Transform projectileSpawnPoint;
    public GameObject projectilePrefab;
    public GameObject sword;
    public GameObject shield;
    public int magazineSize = 12;
    public float reloadDuration = 1.5f;

    private int shotsRemaining;
    private bool isReloading;
    private bool isShieldActive;

    public int ShotsRemaining => shotsRemaining;
    public bool IsReloading => isReloading;

    public void ApplyClassStats(int magSize, float reloadTime)
    {
        magazineSize = magSize;
        reloadDuration = reloadTime;
        if (shotsRemaining > magazineSize || shotsRemaining == 0)
        {
            shotsRemaining = magazineSize;
        }
    }

    private void Start()
    {
        shotsRemaining = magazineSize;
        if (sword != null) sword.SetActive(false);
        if (shield != null)
        {
            Renderer[] shieldRenderers = shield.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer shieldRenderer in shieldRenderers)
            {
                shieldRenderer.enabled = true;
                shieldRenderer.shadowCastingMode = ShadowCastingMode.On;
            }

            shield.SetActive(false);
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        // Combat is only active in GameScene! Never spawn projectiles in LobbyScene or menus.
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "GameScene") return;

        // On desktop, only process combat inputs when cursor is locked into the game (not clicking UI)
        if (!CrossPlatformInput.IsMobilePlatform && Cursor.lockState != CursorLockMode.Locked) return;

        // Sword toggle (Q on PC or SWORD button on Mobile)
        if (CrossPlatformInput.SwordToggleDown && sword != null)
        {
            bool nextState = !sword.activeSelf;
            ToggleSwordServerRpc(nextState);
        }

        // Shield hold (RMB on PC or SHIELD button on Mobile)
        if (shield != null)
        {
            bool shouldBeActive = CrossPlatformInput.ShieldHeld;
            if (shouldBeActive != isShieldActive)
            {
                isShieldActive = shouldBeActive;
                SetShieldServerRpc(isShieldActive);
            }
        }

        // Reload (R on PC or RELOAD button on Mobile)
        if (CrossPlatformInput.ReloadDown)
        {
            StartReload();
        }

        // Fire (LMB on PC or FIRE button on Mobile)
        if (CrossPlatformInput.FireDown)
        {
            FireProjectile();
        }
    }

    private void FireProjectile()
    {
        if (isReloading || shotsRemaining <= 0 || projectilePrefab == null) return;

        Camera cameraToUse = aimCamera != null ? aimCamera : Camera.main;
        Vector3 direction = cameraToUse != null ? cameraToUse.transform.forward : transform.forward;
        Vector3 spawnPos = cameraToUse != null
            ? cameraToUse.transform.position + cameraToUse.transform.forward * 0.85f
            : (projectileSpawnPoint != null ? projectileSpawnPoint.position : transform.position + transform.forward);

        SpawnProjectileServerRpc(spawnPos, direction);

        shotsRemaining--;
        if (shotsRemaining == 0)
        {
            StartReload();
        }
    }

    [ServerRpc]
    private void SpawnProjectileServerRpc(Vector3 position, Vector3 direction)
    {
        SpawnProjectileClientRpc(position, direction);
    }

    [ClientRpc]
    private void SpawnProjectileClientRpc(Vector3 position, Vector3 direction)
    {
        if (projectilePrefab == null) return;
        Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
        GameObject projectile = Instantiate(projectilePrefab, position, rotation);

        Projectile projectileScript = projectile.GetComponent<Projectile>();
        if (projectileScript != null)
        {
            projectileScript.Launch(direction, transform);
        }
    }

    [ServerRpc]
    private void ToggleSwordServerRpc(bool state)
    {
        ToggleSwordClientRpc(state);
    }

    [ClientRpc]
    private void ToggleSwordClientRpc(bool state)
    {
        if (sword != null) sword.SetActive(state);
    }

    [ServerRpc]
    private void SetShieldServerRpc(bool state)
    {
        SetShieldClientRpc(state);
    }

    [ClientRpc]
    private void SetShieldClientRpc(bool state)
    {
        if (shield != null) shield.SetActive(state);
    }

    private void StartReload()
    {
        if (!isReloading && shotsRemaining < magazineSize)
        {
            StartCoroutine(Reload());
        }
    }

    private IEnumerator Reload()
    {
        isReloading = true;
        yield return new WaitForSeconds(reloadDuration);
        shotsRemaining = magazineSize;
        isReloading = false;
    }
}
