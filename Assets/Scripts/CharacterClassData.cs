using UnityEngine;

/// <summary>
/// Defines the 3 playable character classes: Duelist, Vanguard, and Healer.
/// Includes stats, unique abilities, roles, and visual accent colors.
/// </summary>
public static class CharacterClassData
{
    public enum ClassType
    {
        Duelist = 0,
        Vanguard = 1,
        Healer = 2
    }

    public struct ClassInfo
    {
        public string name;
        public string role;
        public string abilityName;
        public string abilityDesc;
        public float abilityCooldown;
        public float moveSpeed;
        public float jumpHeight;
        public float flightSpeed;
        public int magazineSize;
        public float reloadDuration;
        public Color accentColor;
    }

    public static readonly ClassInfo[] Classes = new ClassInfo[]
    {
        // 0: Duelist
        new ClassInfo
        {
            name = "Duelist",
            role = "Agile Skirmisher & Assassin",
            abilityName = "Windblade Dash",
            abilityDesc = "Instant supersonic forward warp burst with extreme acceleration to flank, dodge, or chase targets.",
            abilityCooldown = 4.0f,
            moveSpeed = 7.6f,
            jumpHeight = 2.2f,
            flightSpeed = 8.5f,
            magazineSize = 18,
            reloadDuration = 1.0f,
            accentColor = new Color(1f, 0.28f, 0.15f) // Crimson / Fire Orange
        },

        // 1: Vanguard
        new ClassInfo
        {
            name = "Vanguard",
            role = "Armored Heavy Guardian",
            abilityName = "Seismic Slam",
            abilityDesc = "Slam the ground with concussive kinetic force, launching an outward shockwave that repels and staggers foes without obstructing line of sight.",
            abilityCooldown = 6.5f,
            moveSpeed = 5.6f,
            jumpHeight = 1.9f,
            flightSpeed = 0f,
            magazineSize = 10,
            reloadDuration = 1.8f,
            accentColor = new Color(1f, 0.78f, 0.15f) // Radiant Gold / Amber
        },

        // 2: Healer
        new ClassInfo
        {
            name = "Healer",
            role = "Combat Medic & Support Anchor",
            abilityName = "Restoration Pulse",
            abilityDesc = "Release an expanding therapeutic aura pulse that revitalizes shields and restores nearby teammates in an 8m zone.",
            abilityCooldown = 7.0f,
            moveSpeed = 6.6f,
            jumpHeight = 2.2f,
            flightSpeed = 9.5f,
            magazineSize = 14,
            reloadDuration = 1.2f,
            accentColor = new Color(0.1f, 0.95f, 0.45f) // Emerald / Bright Mint
        }
    };

    public static ClassInfo GetClass(int index)
    {
        if (index < 0 || index >= Classes.Length) return Classes[0];
        return Classes[index];
    }
}
