using System;
using UnityEngine;

public enum PowerUpType
{
    Ghost,   // pass through your own body
    Slow,    // slows the snake down
    Magnet,  // pulls in nearby food
    Double   // double points
}

public enum BodyPattern
{
    Plain,
    Stripes,
    Dots,
    Scales
}

[Serializable]
public class SkinData
{
    public string id = "mint";
    public string displayName = "Mint";
    public int price;
    public Color headColor = Color.white;
    public Color bodyStart = Color.white;
    public Color bodyEnd = Color.white;
    public BodyPattern pattern;

    public Color Sample(float t) => Color.Lerp(bodyStart, bodyEnd, t);
}

[Serializable]
public class FoodData
{
    public string id = "apple";
    public string displayName = "Apple";
    [Tooltip("Prefab placed on the board (Assets/Prefabs/Pickups).")]
    public Pickup prefab;
    public Sprite sprite;
    public int points = 1;
    public int growth = 1;

    [Tooltip("Relative chance among foods of the same kind.")]
    public float weight = 1f;

    [Tooltip("Bonus foods appear now and then and vanish after their lifetime.")]
    public bool bonus;
    public float lifetime;

    public Color color = Color.white;
}

[Serializable]
public class PowerUpData
{
    public PowerUpType type;
    public string displayName = "Power";
    [TextArea] public string description = "";
    [Tooltip("Prefab placed on the board (Assets/Prefabs/Pickups).")]
    public Pickup prefab;
    public Sprite sprite;
    public Sprite icon;
    public float duration = 8f;
    public Color color = Color.white;
}

/// <summary>
/// All tunable content in one place: skins, foods, power-ups and rules.
/// Lives at Resources/GameConfig so every scene can reach it. Art lives on
/// the prefabs and scene objects that use it.
/// </summary>
[CreateAssetMenu(menuName = "Snake3310/Game Config", fileName = "GameConfig")]
public class GameConfig : ScriptableObject
{
    private static GameConfig instance;

    public static GameConfig Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<GameConfig>("GameConfig");

            if (instance == null)
                Debug.LogError("Snake3310: Resources/GameConfig is missing. Run Snake3310 > Build Game.");

            return instance;
        }
    }

    [Header("Content")]
    public SkinData[] skins = Array.Empty<SkinData>();
    public FoodData[] foods = Array.Empty<FoodData>();
    public PowerUpData[] powerUps = Array.Empty<PowerUpData>();

    [Header("Rules")]
    [Tooltip("Chance that eating a normal food spawns a bonus food.")]
    [Range(0f, 1f)] public float bonusFoodChance = 0.15f;
    public Vector2 powerUpInterval = new Vector2(12f, 20f);
    public float powerUpLifetime = 9f;
    public float slowFactor = 1.6f;
    public int magnetRadius = 2;
    public int coinsPerPoint = 1;

    [Header("Snake Body Materials")]
    public Material bodyPlain;
    public Material bodyStripes;
    public Material bodyDots;
    public Material bodyScales;

    public Material BodyMaterial(BodyPattern pattern)
    {
        switch (pattern)
        {
            case BodyPattern.Stripes: return bodyStripes;
            case BodyPattern.Dots: return bodyDots;
            case BodyPattern.Scales: return bodyScales;
            default: return bodyPlain;
        }
    }

    public SkinData GetSkin(string id)
    {
        foreach (SkinData s in skins)
            if (s.id == id) return s;

        return skins.Length > 0 ? skins[0] : new SkinData();
    }

    public SkinData SelectedSkin
    {
        get
        {
            SkinData skin = GetSkin(SaveData.SelectedSkin);
            return SaveData.IsUnlocked(skin) ? skin : (skins.Length > 0 ? skins[0] : skin);
        }
    }

    public PowerUpData GetPowerUp(PowerUpType type)
    {
        foreach (PowerUpData p in powerUps)
            if (p.type == type) return p;

        return null;
    }
}
