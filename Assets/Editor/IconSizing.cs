using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor helpers that resize button icons ON THE SCENE OBJECTS (used by
/// Snake3310 > Apply UI Updates To Scenes). Every change is recorded for Undo
/// and saved with the scene; icons only ever grow, so running it again
/// changes nothing.
///
/// The icon images have wide transparent borders (the symbol fills only about
/// 50-60% of the 128 px file), so sizes here are for the VISIBLE symbol,
/// measured from the sprite's tight outline.
///
///   Pill buttons (icon + label): symbol as tall as the label's font size.
///   Round icon buttons: symbol about half the circle.
///   Popup close (X) buttons: bolder X; the popup title kept clear of it.
/// </summary>
internal static class IconSizing
{
    public const float PillOfFont = 0.95f;   // symbol height vs the label's font size
    public const float PillMaxOfHeight = 0.5f;
    public const float RoundOfButton = 0.5f;
    public const float CloseOfButton = 0.4f;

    /// <summary>Names of every object changed, for the summary dialog.</summary>
    public static readonly List<string> Changed = new List<string>();

    public static void Pill(Component button)
    {
        if (button == null) return;
        var rt = (RectTransform)button.transform;
        var icon = (rt.Find("Row/Icon") ?? rt.Find("Icon")) as RectTransform;
        if (icon == null) return;

        // Next to text the symbol's HEIGHT matters (wide symbols such as the
        // restart arrow or the palette would otherwise look short).
        TMP_Text label = rt.GetComponentInChildren<TMP_Text>(true);
        float visible = label != null ? label.fontSize * PillOfFont : rt.rect.height * 0.4f;
        visible = Mathf.Min(visible, rt.rect.height * PillMaxOfHeight);
        SetVisible(button.name, icon, visible, byHeight: true);
    }

    public static void Round(Component button, float ofButton = RoundOfButton)
    {
        if (button == null) return;
        var rt = (RectTransform)button.transform;
        var icon = rt.Find("Icon") as RectTransform;
        if (icon == null) return;

        SetVisible(button.name, icon, Mathf.Min(rt.rect.width, rt.rect.height) * ofButton);
    }

    public static void Close(Component button)
    {
        if (button == null) return;
        Round(button, CloseOfButton);
        KeepTitleClear((RectTransform)button.transform);
    }

    /// <summary>Every object with this name under root (including hidden ones).</summary>
    public static void ForEachNamed(Transform root, string name, System.Action<Transform> action)
    {
        if (root == null) return;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) action(t);
    }

    public static void Note(string what) => Changed.Add(what);

    // ---------------------------------------------------------------

    private static void SetVisible(string owner, RectTransform icon, float visible, bool byHeight = false)
    {
        var image = icon.GetComponent<Image>();
        Vector2 frac = VisibleFraction(image);
        float size = visible / (byHeight ? frac.y : Mathf.Max(frac.x, frac.y));
        float old = icon.sizeDelta.y;
        if (size <= old + 0.5f) return; // only grow; already done

        Undo.RecordObject(icon, "Bigger icon");
        icon.sizeDelta = new Vector2(size, size);

        var le = icon.GetComponent<LayoutElement>();
        if (le != null)
        {
            Undo.RecordObject(le, "Bigger icon");
            le.minWidth = le.preferredWidth = le.minHeight = le.preferredHeight = size;

            // The bigger transparent border would push the label away; pull it
            // back by the border added on the icon's label side.
            var row = icon.parent.GetComponent<HorizontalLayoutGroup>();
            if (row != null)
            {
                Undo.RecordObject(row, "Bigger icon");
                row.spacing = Mathf.Max(4f, row.spacing - (size - old) * (1f - frac.x) * 0.5f);
            }
        }
        Note($"{owner}: icon {Mathf.RoundToInt(old)} -> {Mathf.RoundToInt(size)}");
    }

    // Share of the image's width (x) and height (y) the symbol covers, from
    // the sprite's tight outline (icons use Mesh Type "Tight"). 1 when unknown.
    // Measured against the image's longer side, as Preserve Aspect draws it.
    private static Vector2 VisibleFraction(Image image)
    {
        Sprite s = image != null ? image.sprite : null;
        if (s == null || s.vertices == null || s.vertices.Length == 0) return Vector2.one;

        Vector2 min = s.vertices[0], max = s.vertices[0];
        foreach (Vector2 v in s.vertices) { min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
        Vector2 content = (max - min) * s.pixelsPerUnit;
        float full = Mathf.Max(s.rect.width, s.rect.height);
        return new Vector2(Mathf.Clamp(content.x / full, 0.3f, 1f), Mathf.Clamp(content.y / full, 0.3f, 1f));
    }

    // A title beside the close button: narrow it so it can't run under the
    // button, and let its text shrink a little to fit.
    private static void KeepTitleClear(RectTransform close)
    {
        var card = close.parent as RectTransform;
        if (card == null) return;
        var title = card.Find("Title") as RectTransform;
        TMP_Text text = title != null ? title.GetComponent<TMP_Text>() : null;
        if (text == null) return;

        float fromEdge = Mathf.Abs(close.anchoredPosition.x) + close.rect.width + 16f;
        float maxWidth = card.rect.width - 2f * fromEdge;
        if (maxWidth <= 0f || title.rect.width <= maxWidth + 0.5f) return;

        Undo.RecordObject(title, "Title clear of close button");
        Undo.RecordObject(text, "Title clear of close button");
        title.sizeDelta = new Vector2(title.sizeDelta.x - (title.rect.width - maxWidth), title.sizeDelta.y);
        text.enableAutoSizing = true;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * 0.7f;
        Note($"{(card.parent != null && card.parent.parent != null ? card.parent.parent.name : card.name)}: title narrowed to clear the X");
    }
}
