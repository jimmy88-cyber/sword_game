using UnityEngine;

// Persistent gold + owned item storage for the death shop.
public static class PlayerWallet
{
    public const string GoldKey = "gold";
    public const string OwnedKey = "ownedWeapons";

    public const int GoldPerKill = 50;
    public const int HeadshotBonus = 25;

    static int cachedGold = 0;

    public static int Gold
    {
        get
        {
            if (cachedGold < 0) cachedGold = 0;
            return cachedGold;
        }
    }

    public static void Add(int amount)
    {
        if (amount == 0) return;
        SetGold(Gold + amount);
    }

    public static void SetGold(int amount)
    {
        cachedGold = Mathf.Max(0, amount);
        PlayerPrefs.SetInt(GoldKey, cachedGold);
        PlayerPrefs.Save();
    }

    public static bool Spend(int amount)
    {
        if (amount <= 0) return true;
        if (Gold < amount) return false;
        SetGold(Gold - amount);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnGameStart()
    {
        ResetToZero();
    }

    public static void ResetToZero()
    {
        cachedGold = 0;
        PlayerPrefs.SetInt(GoldKey, 0);
        PlayerPrefs.Save();
    }

    public static void ResetRunProgress()
    {
        // Keep accumulating gold across runs within the same game session without resetting
        if (cachedGold < 0)
            cachedGold = 0;
        PlayerPrefs.SetInt(GoldKey, cachedGold);
        PlayerPrefs.Save();
    }

    static string LoadOwned()
    {
        return PlayerPrefs.GetString(OwnedKey, string.Empty);
    }

    public static bool IsOwned(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        string owned = LoadOwned();
        if (owned.Length == 0) return false;
        string[] parts = owned.Split('|');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == itemId) return true;
        }
        return false;
    }

    public static void MarkOwned(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || IsOwned(itemId)) return;
        string owned = LoadOwned();
        owned = owned.Length == 0 ? itemId : owned + "|" + itemId;
        PlayerPrefs.SetString(OwnedKey, owned);
        PlayerPrefs.Save();
    }
}
