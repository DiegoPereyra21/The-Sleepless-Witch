using UnityEditor;
using UnityEngine;

// Atajos para probar la partida desde el Editor, solo en Play
public static class DebugMenu
{
    private const string GoldPath = "Tools/Debug/Dar 100 de oro";

    [MenuItem(GoldPath)]
    private static void GiveGold()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        progress.AddMoney(100);
        progress.Save();
        Debug.Log($"[Debug] +100 de oro. Total: {progress.Money}");
    }

    [MenuItem(GoldPath, true)]
    private static bool CanGiveGold() => Application.isPlaying && GameProgressManager.Instance != null;

    private const string SleepPotionPath = "Tools/Debug/Dar poción de sueño profundo";

    // Queda en el almacén de pociones hechas, listo para acostarse y ver el final.
    // No se guarda: si se corta el Play, desaparece y la partida queda como estaba
    [MenuItem(SleepPotionPath)]
    private static void GiveSleepPotion()
    {
        PotionData potion = GameDatabase.Instance.SleepPotion;
        if (HomeStorage.Instance.HasCraftedPotion(potion))
        {
            Debug.Log("[Debug] Ya tenés la poción de sueño profundo.");
            return;
        }

        HomeStorage.Instance.AddCraftedPotion(potion);
        Debug.Log($"[Debug] Poción '{potion.name}' agregada. Acostate en la cama para ver el final.");
    }

    [MenuItem(SleepPotionPath, true)]
    private static bool CanGiveSleepPotion() =>
        Application.isPlaying && HomeStorage.Instance != null && GameDatabase.Instance != null && GameDatabase.Instance.SleepPotion != null;
}
