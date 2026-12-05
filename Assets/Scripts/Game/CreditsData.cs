using System;
using UnityEngine;

// Retratos de los créditos. Vive en Resources para que se pueda leer desde el menú y desde los finales
[CreateAssetMenu(fileName = "CreditsData", menuName = "Game/Credits Data")]
public class CreditsData : ScriptableObject
{
    [Serializable]
    public class Portrait
    {
        public string key;
        public Sprite sprite;
    }

    public Portrait[] portraits;
    public Texture2D background;

    private static CreditsData cached;

    public static Texture2D Background()
    {
        if (cached == null) cached = Resources.Load<CreditsData>("CreditsData");
        return cached != null ? cached.background : null;
    }

    public static Sprite Find(string key)
    {
        if (cached == null) cached = Resources.Load<CreditsData>("CreditsData");
        if (cached == null || cached.portraits == null) return null;

        foreach (Portrait p in cached.portraits)
            if (p.key == key) return p.sprite;
        return null;
    }
}
