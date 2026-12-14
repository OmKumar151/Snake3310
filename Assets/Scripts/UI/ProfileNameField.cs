using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The name box in the profile popup: tap it and type a name. Left empty, it
/// shows the Google Play name (or GUEST). Built in code by MenuUI in place of
/// the plain name text. The name is kept on this phone only (SaveData.ProfileName).
/// </summary>
public class ProfileNameField : MonoBehaviour
{
    private TMP_InputField input;
    private TMP_Text placeholder;
    private GameObject editLabel;

    /// <summary>Builds the box where <paramref name="nameText"/> is, and hides that text.</summary>
    public static ProfileNameField Build(TMP_Text nameText, Action changed)
    {
        ExtrasArt art = ExtrasArt.Instance;
        if (art == null || nameText == null) return null;

        RectTransform old = nameText.rectTransform;
        Image box = UiKit.Tile(old.parent, "NameField", Theme.SurfaceLight, old.sizeDelta);
        // Set up while inactive, so the input field starts with all its parts.
        box.gameObject.SetActive(false);
        box.raycastTarget = true;
        RectTransform rt = box.rectTransform;
        rt.SetSiblingIndex(old.GetSiblingIndex());
        rt.anchorMin = old.anchorMin;
        rt.anchorMax = old.anchorMax;
        rt.pivot = old.pivot;
        rt.anchoredPosition = old.anchoredPosition;

        // Same margin both sides (room for EDIT on the right) keeps the name centred.
        RectTransform area = UiKit.Rect("Text Area", rt);
        UiKit.Stretch(area);
        area.offsetMin = new Vector2(140f, 0f);
        area.offsetMax = new Vector2(-140f, 0f);
        area.gameObject.AddComponent<RectMask2D>();

        TMP_Text hint = UiKit.Txt(area, "Placeholder", "", 52, Theme.Text, true);
        UiKit.Stretch(hint.rectTransform);
        hint.richText = false;
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 30;
        hint.fontSizeMax = 52;
        hint.overflowMode = TextOverflowModes.Ellipsis;

        TMP_Text text = UiKit.Txt(area, "Text", "", 52, Theme.Text, true);
        UiKit.Stretch(text.rectTransform);

        TMP_Text edit = UiKit.Txt(rt, "Edit", "EDIT", 32, Theme.Mint, true,
            UiKit.Right, new Vector2(-30f, 0f), new Vector2(100f, 60f));

        var field = box.gameObject.AddComponent<ProfileNameField>();
        var input = box.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = box;
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = hint;
        input.fontAsset = text.font;
        input.pointSize = 52;
        input.richText = false;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.characterLimit = SaveData.MaxNameLength;
        input.customCaretColor = true;
        input.caretColor = Theme.Mint;
        input.caretWidth = 4;
        input.selectionColor = Theme.Mint.WithAlpha(0.35f);
        input.onValidateInput = (_, __, c) => CanShow(text.font, c) ? c : '\0';

        field.input = input;
        field.placeholder = hint;
        field.editLabel = edit.gameObject;

        input.onSelect.AddListener(_ => field.editLabel.SetActive(false));
        input.onEndEdit.AddListener(value =>
        {
            SaveData.ProfileName = value;
            input.SetTextWithoutNotify(SaveData.ProfileName);
            field.editLabel.SetActive(true);
            changed?.Invoke();
        });

        nameText.gameObject.SetActive(false);
        box.gameObject.SetActive(true);
        return field;
    }

    /// <summary>Shows the saved name, or <paramref name="fallback"/> when there is none.</summary>
    public void Refresh(string fallback)
    {
        placeholder.text = fallback;
        // Never replace what the player is typing (e.g. when sign-in finishes).
        if (!input.isFocused) input.SetTextWithoutNotify(SaveData.ProfileName);
    }

    // Letters the game's font can't draw (e.g. emoji) would show as empty boxes.
    private static bool CanShow(TMP_FontAsset font, char c)
    {
        if (char.IsControl(c) || char.IsSurrogate(c)) return false;
        return c == ' ' || font.HasCharacter(c, searchFallbacks: true, tryAddCharacter: true);
    }
}
