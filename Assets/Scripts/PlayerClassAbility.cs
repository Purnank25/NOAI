using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// Handles character class-specific stats, visual appearances, and unique abilities.
/// Classes:
/// 0 - Duelist: High speed, quick reload, Windblade Dash (C key / Ability button).
/// 1 - Vanguard: Heavy tank, Seismic Slam concussive ground shockwave with heavy repulsion.
/// 2 - Healer: Combat medic, Restoration Pulse replenishing teammates in 8m zone.
/// Features vivid First-Person Particle Systems and ground shockwaves designed to never block the camera view.
/// </summary>
public class PlayerClassAbility : NetworkBehaviour
{
    private NetworkPlayerData playerData;
    private PlayerController playerController;
    private PlayerCombat playerCombat;
    private Renderer[] bodyRenderers;

    // Ability cooldown tracking
    private float cooldownRemaining = 0f;
    private float currentCooldownTotal = 4f;

    // Active First-Person FX timers
    private float dashVignetteTimer = 0f;
    private float healVignetteTimer = 0f;
    private float slamVignetteTimer = 0f;

    public int CurrentClassIndex { get; private set; } = 0;
    public string CurrentClassName => CharacterClassData.GetClass(CurrentClassIndex).name;
    public string CurrentAbilityName => CharacterClassData.GetClass(CurrentClassIndex).abilityName;
    public string CurrentAbilityDesc => CharacterClassData.GetClass(CurrentClassIndex).abilityDesc;
    public float CooldownRemaining => Mathf.Max(0f, cooldownRemaining);
    public float TotalCooldown => currentCooldownTotal;
    public bool IsAbilityReady => cooldownRemaining <= 0f;

    private void Awake()
    {
        playerData = GetComponent<NetworkPlayerData>();
        playerController = GetComponent<PlayerController>();
        playerCombat = GetComponent<PlayerCombat>();
        bodyRenderers = GetComponentsInChildren<Renderer>(true);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (playerData != null)
        {
            playerData.CharacterClass.OnValueChanged += OnClassChanged;
            ApplyClass(playerData.CharacterClass.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (playerData != null)
        {
            playerData.CharacterClass.OnValueChanged -= OnClassChanged;
        }
        base.OnNetworkDespawn();
    }

    private void Start()
    {
        if (playerData != null)
        {
            ApplyClass(playerData.CharacterClass.Value);
        }
    }

    private void OnClassChanged(int oldClass, int newClass)
    {
        ApplyClass(newClass);
    }

    /// <summary>
    /// Applies class stats and visual accents.
    /// </summary>
    public void ApplyClass(int classIndex)
    {
        CurrentClassIndex = classIndex;
        var info = CharacterClassData.GetClass(classIndex);
        currentCooldownTotal = info.abilityCooldown;

        // Apply movement stats
        if (playerController != null)
        {
            playerController.ApplyClassStats(info.moveSpeed, info.jumpHeight, 0f);
        }

        // Apply combat stats
        if (playerCombat != null)
        {
            playerCombat.ApplyClassStats(info.magazineSize, info.reloadDuration);
        }

        // Apply visual styling (tint body / accents)
        ApplyVisuals(info.accentColor, classIndex);
    }

    private void ApplyVisuals(Color accentColor, int classIndex)
    {
        if (bodyRenderers == null) bodyRenderers = GetComponentsInChildren<Renderer>(true);

        foreach (var rend in bodyRenderers)
        {
            if (rend == null) continue;
            // Don't recolor weapons or projectile spawners
            if (rend.gameObject.name.Contains("Sword") || rend.gameObject.name.Contains("Shield")) continue;

            foreach (var mat in rend.materials)
            {
                if (mat != null)
                {
                    mat.color = Color.Lerp(mat.color, accentColor, 0.45f);
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.SetColor("_EmissionColor", accentColor * 0.4f);
                        mat.EnableKeyword("_EMISSION");
                    }
                }
            }
        }

        // Profile adjustments
        if (classIndex == 1) // Vanguard is slightly bulkier
        {
            transform.localScale = new Vector3(1.12f, 1.05f, 1.12f);
        }
        else
        {
            transform.localScale = Vector3.one;
        }
    }

    private void Update()
    {
        // Decrement cooldown
        if (cooldownRemaining > 0f)
        {
            cooldownRemaining -= Time.deltaTime;
            if (cooldownRemaining < 0f) cooldownRemaining = 0f;
        }

        if (dashVignetteTimer > 0f) dashVignetteTimer -= Time.deltaTime;
        if (healVignetteTimer > 0f) healVignetteTimer -= Time.deltaTime;
        if (slamVignetteTimer > 0f) slamVignetteTimer -= Time.deltaTime;

        // Only active during gameplay in GameScene!
        if (!IsOwner) return;
        if (SceneManager.GetActiveScene().name != "GameScene") return;

        if (CrossPlatformInput.AbilityDown && IsAbilityReady)
        {
            TriggerAbility();
        }
    }

    public void TriggerAbility()
    {
        if (!IsAbilityReady) return;
        var info = CharacterClassData.GetClass(CurrentClassIndex);
        cooldownRemaining = info.abilityCooldown;

        switch (CurrentClassIndex)
        {
            case 0:
                // Duelist: Windblade Dash
                ExecuteWindbladeDash();
                break;
            case 1:
                // Vanguard: Seismic Slam (ground shockwave, never blocks camera)
                ExecuteSeismicSlam();
                break;
            case 2:
                // Healer: Restoration Pulse
                ExecuteRestorationPulse();
                break;
        }
    }

    private Camera GetAimCamera()
    {
        if (playerCombat != null && playerCombat.aimCamera != null) return playerCombat.aimCamera;
        return Camera.main;
    }

    private Material GetParticleMaterial(Color col)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        Material m = new Material(s);
        m.color = col;
        return m;
    }

    // ── 1. DUELIST: WINDBLADE DASH ─────────────────────────────────────────

    private void ExecuteWindbladeDash()
    {
        Vector2 input = CrossPlatformInput.MoveInput;
        Camera cam = GetAimCamera();
        Transform camTrans = cam != null ? cam.transform : transform;

        Vector3 forward = Vector3.ProjectOnPlane(camTrans.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(camTrans.right, Vector3.up).normalized;
        Vector3 dashDir = right * input.x + forward * input.y;

        if (dashDir.sqrMagnitude < 0.01f)
        {
            dashDir = transform.forward;
        }
        dashDir.Normalize();

        Vector3 startPos = transform.position;

        if (playerController != null)
        {
            playerController.AddImpulse(dashDir * 28f);
        }

        // First-Person visual feedback for the player themselves
        if (cam != null)
        {
            StartCoroutine(FirstPersonDashFovKick(cam));
            CreateFPDashParticles(cam);
        }
        dashVignetteTimer = 0.35f;

        TriggerDashEffectServerRpc(startPos, dashDir);
    }

    private IEnumerator FirstPersonDashFovKick(Camera cam)
    {
        float originalFov = cam.fieldOfView;
        float targetFov = originalFov + 14f;
        float elapsed = 0f;
        float duration = 0.35f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            if (t < 0.3f)
            {
                cam.fieldOfView = Mathf.Lerp(originalFov, targetFov, t / 0.3f);
            }
            else
            {
                cam.fieldOfView = Mathf.Lerp(targetFov, originalFov, (t - 0.3f) / 0.7f);
            }
            yield return null;
        }
        cam.fieldOfView = originalFov;
    }

    private void CreateFPDashParticles(Camera cam)
    {
        GameObject psObj = new GameObject("FP_DashParticles");
        psObj.transform.SetParent(cam.transform, false);
        psObj.transform.localPosition = new Vector3(0f, 0f, 0.45f);
        psObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.3f, 0.1f, 0.9f), new Color(1f, 0.75f, 0.15f, 0.9f));
        main.startSpeed = 16f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startLifetime = 0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 45) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = 0.35f;

        var rend = psObj.GetComponent<ParticleSystemRenderer>();
        rend.material = GetParticleMaterial(new Color(1f, 0.35f, 0.1f, 0.85f));

        ps.Play();
        Destroy(psObj, 0.6f);

        // Sonic air-compression shockwave ring expanding in front of camera
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ring.GetComponent<Collider>());
        ring.transform.SetParent(cam.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0f, 0.85f);
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.transform.localScale = new Vector3(0.3f, 0.015f, 0.3f);

        Renderer rRend = ring.GetComponent<Renderer>();
        if (rRend != null)
        {
            rRend.material = GetParticleMaterial(new Color(1f, 0.4f, 0.15f, 0.75f));
        }

        StartCoroutine(ExpandAndFadeRing(ring, 0.25f, 2.6f));
    }

    private IEnumerator ExpandAndFadeRing(GameObject ring, float duration, float targetScale)
    {
        if (ring == null) yield break;
        float elapsed = 0f;
        Vector3 initialScale = ring.transform.localScale;
        Vector3 finalScale = new Vector3(targetScale, ring.transform.localScale.y, targetScale);

        Renderer rend = ring.GetComponent<Renderer>();
        Color startCol = rend != null ? rend.material.color : Color.white;

        while (elapsed < duration)
        {
            if (ring == null) yield break;
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            ring.transform.localScale = Vector3.Lerp(initialScale, finalScale, t);
            if (rend != null)
            {
                rend.material.color = Color.Lerp(startCol, new Color(startCol.r, startCol.g, startCol.b, 0f), t);
            }
            yield return null;
        }

        if (ring != null) Destroy(ring);
    }

    [ServerRpc]
    private void TriggerDashEffectServerRpc(Vector3 pos, Vector3 dir)
    {
        PlayDashEffectClientRpc(pos, dir);
    }

    [ClientRpc]
    private void PlayDashEffectClientRpc(Vector3 pos, Vector3 dir)
    {
        GameObject streak = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(streak.GetComponent<Collider>());
        streak.transform.position = pos + Vector3.up * 1f;
        streak.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0);
        streak.transform.localScale = new Vector3(0.5f, 3.5f, 0.5f);

        Renderer rend = streak.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.material = GetParticleMaterial(new Color(1f, 0.32f, 0.15f, 0.8f));
        }

        Destroy(streak, 0.4f);
    }

    // ── 2. VANGUARD: SEISMIC SLAM ──────────────────────────────────────────

    private void ExecuteSeismicSlam()
    {
        Camera cam = GetAimCamera();
        Vector3 forward = transform.forward;
        if (cam != null)
        {
            forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
        }

        Vector3 slamOrigin = transform.position + forward * 0.8f + Vector3.up * 0.08f;

        // 1. Tactile First-Person camera screenshake (downward concussive dip & rebound, never blocks vision)
        if (IsOwner && cam != null)
        {
            StartCoroutine(FirstPersonSlamScreenShake(cam));
            CreateFPSeismicParticles(slamOrigin, forward);
        }
        slamVignetteTimer = 0.3f;

        // 2. Physics concussive repulsion in an 8-meter forward zone
        Collider[] hits = Physics.OverlapSphere(transform.position, 7.5f);
        foreach (var hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;

            Vector3 diff = hit.transform.position - transform.position;
            Vector3 dir = diff.normalized;
            float dist = diff.magnitude;
            float forceMag = Mathf.Lerp(24f, 8f, dist / 7.5f);

            Rigidbody rb = hit.attachedRigidbody;
            if (rb != null && !rb.isKinematic)
            {
                rb.AddForce((dir + Vector3.up * 0.45f).normalized * forceMag, ForceMode.Impulse);
            }

            var targetController = hit.GetComponent<PlayerController>();
            if (targetController != null)
            {
                targetController.AddImpulse((dir + Vector3.up * 0.45f).normalized * forceMag);
            }
        }

        // 3. Networked world ground shockwave & fracture effect
        TriggerSeismicSlamServerRpc(slamOrigin, forward);
    }

    private IEnumerator FirstPersonSlamScreenShake(Camera cam)
    {
        Vector3 originalLocalPos = cam.transform.localPosition;
        float elapsed = 0f;
        float duration = 0.22f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float dip = Mathf.Sin(t * Mathf.PI) * 0.09f;
            cam.transform.localPosition = originalLocalPos - Vector3.up * dip;
            yield return null;
        }
        cam.transform.localPosition = originalLocalPos;
    }

    private void CreateFPSeismicParticles(Vector3 origin, Vector3 forward)
    {
        // Ground-level concussive golden debris and sparks surging forward across the floor
        GameObject psObj = new GameObject("FP_SeismicParticles");
        psObj.transform.position = origin;
        psObj.transform.rotation = Quaternion.LookRotation(forward);

        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.2f, 0.95f), new Color(1f, 0.5f, 0.1f, 0.9f));
        main.startSpeed = 14f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
        main.startLifetime = 0.45f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 45) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 45f;
        shape.radius = 0.5f;

        var rend = psObj.GetComponent<ParticleSystemRenderer>();
        rend.material = GetParticleMaterial(new Color(1f, 0.82f, 0.18f, 0.85f));

        ps.Play();
        Destroy(psObj, 0.8f);

        // Ground fracture shockwave ring expanding along the floor
        GameObject groundRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(groundRing.GetComponent<Collider>());
        groundRing.transform.position = origin;
        groundRing.transform.localScale = new Vector3(0.5f, 0.02f, 0.5f);

        Renderer rRend = groundRing.GetComponent<Renderer>();
        if (rRend != null)
        {
            rRend.material = GetParticleMaterial(new Color(1f, 0.82f, 0.2f, 0.85f));
        }

        StartCoroutine(ExpandAndFadeRing(groundRing, 0.4f, 8.5f));
    }

    [ServerRpc]
    private void TriggerSeismicSlamServerRpc(Vector3 origin, Vector3 forward)
    {
        PlaySeismicSlamClientRpc(origin, forward);
    }

    [ClientRpc]
    private void PlaySeismicSlamClientRpc(Vector3 origin, Vector3 forward)
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ring.GetComponent<Collider>());
        ring.transform.position = origin;
        ring.transform.localScale = new Vector3(0.5f, 0.02f, 0.5f);

        Renderer rend = ring.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.material = GetParticleMaterial(new Color(1f, 0.82f, 0.18f, 0.8f));
        }

        StartCoroutine(ExpandAndFadeRing(ring, 0.45f, 9.0f));
    }

    // ── 3. HEALER: RESTORATION PULSE ───────────────────────────────────────

    private void ExecuteRestorationPulse()
    {
        if (IsOwner)
        {
            Camera cam = GetAimCamera();
            if (cam != null)
            {
                CreateFPHealParticles(cam);
            }
            healVignetteTimer = 0.75f;
        }

        TriggerHealPulseServerRpc(transform.position);
        StartCoroutine(HealAuraRoutine(4.5f));
    }

    private void CreateFPHealParticles(Camera cam)
    {
        GameObject psObj = new GameObject("FP_HealParticles");
        psObj.transform.SetParent(cam.transform, false);
        psObj.transform.localPosition = new Vector3(0f, -0.35f, 0.65f);

        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.15f, 1f, 0.45f, 0.9f), new Color(0.4f, 1f, 0.8f, 0.9f));
        main.startSpeed = 1.8f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startLifetime = 1.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        var emission = ps.emission;
        emission.rateOverTime = 24f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 25) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.2f, 0.25f, 0.6f);

        var rend = psObj.GetComponent<ParticleSystemRenderer>();
        rend.material = GetParticleMaterial(new Color(0.15f, 1f, 0.45f, 0.85f));

        ps.Play();
        Destroy(psObj, 4.5f);

        // Expanding radiant emerald wavefront expanding from chest level
        GameObject waveRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(waveRing.GetComponent<Collider>());
        waveRing.transform.position = transform.position + Vector3.up * 1.1f;
        waveRing.transform.localScale = new Vector3(0.6f, 0.02f, 0.6f);

        Renderer rRend = waveRing.GetComponent<Renderer>();
        if (rRend != null)
        {
            rRend.material = GetParticleMaterial(new Color(0.1f, 0.95f, 0.45f, 0.8f));
        }

        StartCoroutine(ExpandAndFadeRing(waveRing, 0.85f, 9.5f));
    }

    private IEnumerator HealAuraRoutine(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += 0.5f;

            if (playerCombat != null)
            {
                playerCombat.ApplyClassStats(
                    CharacterClassData.GetClass(2).magazineSize,
                    CharacterClassData.GetClass(2).reloadDuration
                );
            }

            Collider[] hits = Physics.OverlapSphere(transform.position, 8f);
            foreach (var hit in hits)
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                var teammateData = hit.GetComponent<NetworkPlayerData>();
                if (teammateData != null && playerData != null && teammateData.Team.Value == playerData.Team.Value)
                {
                    var teammateCombat = hit.GetComponent<PlayerCombat>();
                    if (teammateCombat != null)
                    {
                        teammateCombat.ApplyClassStats(teammateCombat.magazineSize, teammateCombat.reloadDuration);
                    }
                }
            }

            yield return new WaitForSeconds(0.5f);
        }
    }

    [ServerRpc]
    private void TriggerHealPulseServerRpc(Vector3 pos)
    {
        PlayHealPulseClientRpc(pos);
    }

    [ClientRpc]
    private void PlayHealPulseClientRpc(Vector3 pos)
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ring.GetComponent<Collider>());
        ring.transform.position = pos + Vector3.up * 1.0f;
        ring.transform.localScale = new Vector3(0.5f, 0.03f, 0.5f);

        Renderer rend = ring.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.material = GetParticleMaterial(new Color(0.1f, 0.95f, 0.45f, 0.75f));
        }

        GrowingSphere grower = ring.AddComponent<GrowingSphere>();
        Destroy(ring, 1.4f);
    }

    // ── First-Person Ability Screen FX (OnGUI) ──────────────────────────────

    private void OnGUI()
    {
        if (!IsOwner) return;

        // 1. Dash speed vignette
        if (dashVignetteTimer > 0f)
        {
            float alpha = Mathf.Clamp01(dashVignetteTimer / 0.35f) * 0.35f;
            GUI.color = new Color(1f, 0.28f, 0.1f, alpha);
            DrawScreenBorder(8f);
            GUI.color = Color.white;
        }

        // 2. Vanguard seismic impact flash
        if (slamVignetteTimer > 0f)
        {
            float alpha = Mathf.Clamp01(slamVignetteTimer / 0.3f) * 0.3f;
            GUI.color = new Color(1f, 0.8f, 0.15f, alpha);
            DrawScreenBorder(6f);
            GUI.color = Color.white;
        }

        // 3. Healer restorative pulse glow
        if (healVignetteTimer > 0f)
        {
            float alpha = Mathf.Clamp01(healVignetteTimer / 0.75f) * 0.32f;
            GUI.color = new Color(0.1f, 0.95f, 0.45f, alpha);
            DrawScreenBorder(8f);
            GUI.color = Color.white;
        }
    }

    private void DrawScreenBorder(float thickness)
    {
        GUI.DrawTexture(new Rect(0, 0, Screen.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, Screen.height - thickness, Screen.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, 0, thickness, Screen.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(Screen.width - thickness, 0, thickness, Screen.height), Texture2D.whiteTexture);
    }
}
