using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Board themes: colour sets for the play board (tiles, frame, maze walls
/// and background), bought with coins in the menu's Themes window. The
/// first one is free. Owned and equipped themes travel with the cloud save.
/// </summary>
public static class BoardThemes
{
    public class BoardTheme
    {
        public string id, name;
        public int price;
        public Color tileA, tileB, frame, wrapFrame, wall, background;
    }

    public static readonly BoardTheme[] All =
    {
        T("midnight", "Midnight", 0, 0x18203B, 0x1D2645, 0xFF6B9A, 0x4CC9F0, 0x9B5DE5, 0x101426),
        T("forest", "Forest", 300, 0x173326, 0x1B3B2C, 0xFFD166, 0x4BE3AC, 0x8A6A45, 0x0D1D15),
        T("ocean", "Deep Sea", 450, 0x0F2A47, 0x123152, 0x4CC9F0, 0x4BE3AC, 0x2F6FB8, 0x081626),
        T("sunset", "Sunset", 600, 0x351A2F, 0x3F2038, 0xFF9F43, 0xFFD166, 0xC0446A, 0x1B0C18),
        T("candy", "Candy", 800, 0x33254A, 0x3B2B55, 0xFF6B9A, 0x9B5DE5, 0xF58FB8, 0x1A1329),
        T("arcade", "Arcade", 1000, 0x141414, 0x1B1B1B, 0x39FF14, 0x00E5FF, 0x3D3D3D, 0x080808),
    };

    public static event Action Changed;

    private const string SelectedKey = "theme_selected";
    private const string OwnedKey = "themes_owned";

    /// <summary>Cloud-saved (string) keys used by themes.</summary>
    public static IEnumerable<string> SaveKeys
    {
        get
        {
            yield return SelectedKey;
            yield return OwnedKey;
        }
    }

    public static BoardTheme Get(string id)
    {
        foreach (BoardTheme t in All)
            if (t.id == id) return t;
        return All[0];
    }

    public static BoardTheme Selected
    {
        get
        {
            BoardTheme t = Get(PlayerPrefs.GetString(SelectedKey, ""));
            return IsOwned(t) ? t : All[0];
        }
    }

    public static bool IsOwned(BoardTheme t) => t.price <= 0 || ReadOwned().Contains(t.id);

    public static void Equip(BoardTheme t)
    {
        if (!IsOwned(t)) return;
        SaveData.SetSyncedString(SelectedKey, t.id);
        Changed?.Invoke();
    }

    /// <summary>Buys (if affordable) and equips. Returns false if there are not enough coins.</summary>
    public static bool TryBuy(BoardTheme t)
    {
        if (IsOwned(t))
        {
            Equip(t);
            return true;
        }

        if (!SaveData.TrySpend(t.price)) return false;

        HashSet<string> owned = ReadOwned();
        owned.Add(t.id);
        SaveData.SetSyncedString(OwnedKey, string.Join(",", owned));
        Equip(t);
        Achievements.RecordThemeBought();
        return true;
    }

    /// <summary>Colours the board (and the camera behind it) with the equipped theme.</summary>
    public static void Apply(Board board, Camera cam)
    {
        BoardTheme t = Selected;
        board.tileA = t.tileA;
        board.tileB = t.tileB;
        board.classicFrame = t.frame;
        board.wrapFrame = t.wrapFrame;
        board.wallColor = t.wall;
        if (cam != null) cam.backgroundColor = t.background;
    }

    private static HashSet<string> ReadOwned()
    {
        string raw = PlayerPrefs.GetString(OwnedKey, "");
        return new HashSet<string>(raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
    }

    private static BoardTheme T(string id, string name, int price, int a, int b, int frame, int wrap, int wall, int bg) =>
        new BoardTheme
        {
            id = id, name = name, price = price,
            tileA = Theme.Hex(a), tileB = Theme.Hex(b), frame = Theme.Hex(frame),
            wrapFrame = Theme.Hex(wrap), wall = Theme.Hex(wall), background = Theme.Hex(bg),
        };
}
