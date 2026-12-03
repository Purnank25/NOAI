using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Binds the scene camera and controls to this player when spawned or when GameScene loads.
/// Runs only on the owning client.
/// Sets up First Person POV, hiding the local body mesh to prevent camera obstruction
/// while maintaining real-time ground shadow casting.
/// </summary>
public class OwnerCameraSetup : NetworkBehaviour
{
    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsOwner && scene.name == "GameScene")
        {
            BindCamera();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsOwner)
        {
            BindCamera();
        }
    }

    public void BindCamera()
    {
        // 1. Find the first-person camera controller and bind to this player
        var fpCam = FindFirstObjectByType<FirstPersonCamera>();
        if (fpCam != null)
        {
            fpCam.SetTarget(transform);
        }
        else
        {
            var tpCam = FindFirstObjectByType<ThirdPersonCamera>();
            if (tpCam != null)
            {
                tpCam.SetTarget(transform);
            }
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            var controller = GetComponent<PlayerController>();
            if (controller != null)
            {
                controller.cameraTransform = mainCam.transform;
            }

            var combat = GetComponent<PlayerCombat>();
            if (combat != null)
            {
                combat.aimCamera = mainCam;
            }
        }

        // 2. First Person mesh handling:
        // Set root capsule mesh to ShadowsOnly on the owning client so it never obstructs
        // the first-person camera, while preserving shadow casting on the floor.
        // Other clients over the network still see the player's full body mesh.
        var rootRenderer = GetComponent<MeshRenderer>();
        if (rootRenderer != null)
        {
            rootRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            var fpCam = FindFirstObjectByType<FirstPersonCamera>();
            if (fpCam != null && fpCam.target == transform)
            {
                fpCam.target = null;
                fpCam.lockCursor = false;
                fpCam.UpdateCursorState();
            }
            else
            {
                var tpCam = FindFirstObjectByType<ThirdPersonCamera>();
                if (tpCam != null && tpCam.target == transform)
                {
                    tpCam.target = null;
                    tpCam.lockCursor = false;
                    tpCam.UpdateCursorState();
                }
            }
        }

        base.OnNetworkDespawn();
    }
}