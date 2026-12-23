using System;
using System.Collections.Generic;
using UnityEngine;

public static class WeaponUnlockManager
{
    public sealed class WeaponUnlockDef
    {
        public int weaponIndex;
        public int slotNumber;
        public string displayName;
        public string subtitle;
        public string description;
        public int requiredKills;
        public string iconResourcePath;
    }

    public static readonly WeaponUnlockDef[] UnlockableWeapons = new WeaponUnlockDef[]
    {
        new WeaponUnlockDef
        {
            weaponIndex = 2,
            slotNumber = 3,
            displayName = "KATANA",
            subtitle = "Slot [3] · Eastern Blade",
            description = "Swift razor-edged katana with lethal reach. Reach 20 kills to unlock.",
            requiredKills = 20,
            iconResourcePath = "WeaponIcons/weapon_3_katana"
        },
        new WeaponUnlockDef
        {
            weaponIndex = 3,
            slotNumber = 4,
            displayName = "IRONCLEAVER",
            subtitle = "Slot [4] · Double Waraxe",
            description = "Heavy waraxe built to shatter shields. Reach 50 kills to unlock.",
            requiredKills = 50,
            iconResourcePath = "WeaponIcons/weapon_4_ironcleaver"
        },
        new WeaponUnlockDef
        {
            weaponIndex = 4,
            slotNumber = 5,
            displayName = "LIONSLAYER",
            subtitle = "Slot [5] · Colossal Greatsword",
            description = "Colossal greatsword of unmatched power. Reach 100 kills to unlock.",
            requiredKills = 100,
            iconResourcePath = "WeaponIcons/weapon_5_dragonslayer"
        }
    };

    // Future Ads SDK hook: subscribe here to trigger a real rewarded video ad
    // and invoke the onRewarded callback when the player finishes watching.
    public static Action<int, Action> OnWatchAdRequested;

    static readonly HashSet<int> adUnlockedWeapons = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        adUnlockedWeapons.Clear();
    }

    public static int GetCurrentKills()
    {
        return ScoreManager.Instance != null ? ScoreManager.Instance.KillCount : 0;
    }

    public static WeaponUnlockDef GetDefinition(int weaponIndex)
    {
        for (int i = 0; i < UnlockableWeapons.Length; i++)
        {
            if (UnlockableWeapons[i].weaponIndex == weaponIndex)
                return UnlockableWeapons[i];
        }
        return null;
    }

    public static bool IsWeaponUnlocked(int weaponIndex)
    {
        WeaponUnlockDef def = GetDefinition(weaponIndex);
        if (def == null) return true; // Starter weapons (Sword, Bow) are always unlocked
        if (adUnlockedWeapons.Contains(weaponIndex)) return true;
        return GetCurrentKills() >= def.requiredKills;
    }

    public static bool IsUnlockedByAd(int weaponIndex)
    {
        return adUnlockedWeapons.Contains(weaponIndex);
    }

    public static void UnlockViaAd(int weaponIndex)
    {
        adUnlockedWeapons.Add(weaponIndex);
    }
}
