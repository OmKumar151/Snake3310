using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds UI in code at runtime with the same look as the scenes made by
/// GameBuilder (same shapes, sizes and colours). Used by the screens added
/// on top of the built scenes: levels, achievements, board themes, victory.
/// </summary>
public static class UiKit
{
    public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    public static readonly Vector2 Top = new Vector2(0.5f, 1f);
    public static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
    public static readonly Vector2 Left = new Vector2(0f, 0.5f);
    public static readonly Vector2 Right = new Vector2(1f, 0.5f);
    public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
    public static readonly Vector2 TopRight = new Vector2(1f, 1f);
    public static readonly Vector2 BottomRight = new Vector2(1f, 0f);

    private static ExtrasArt Art => ExtrasArt.Instance;

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
    {
        RectTransform rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sliced && sprite != null) img.type = Image.Type.Sliced;
        return img;
    }

    public static Image Icon(Transform parent, string name, Sprite sprite, Color color,
        Vector2 anchor, Vector2 pos, float size)
    {
        Image i = Img(parent, name, sprite, color);
        i.preserveAspect = true;
        Place(i.rectTransform, anchor, pos, new Vector2(size, size));
        return i;
    }

    public static TMP_Text Txt(Transform parent, string name, string text, float size, Color color, bool bold)
    {
        RectTransform rt = Rect(name, parent);
        rt.sizeDelta = new Vector2(800, size * 1.3f);

        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    public static TMP_Text Txt(Transform parent, string name, string text, float size, Color color, bool bold,
        Vector2 anchor, Vector2 pos, Vector2 box)
    {
        TMP_Text t = Txt(parent, name, text, size, color, bold);
        Place(t.rectTransform, anchor, pos, box);
        return t;
    }

    /// <summary>A centred horizontal row that sizes its children (icon + text).</summary>
    public static RectTransform Row(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float spacing = 16f)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, size);

        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = spacing;
        h.childControlWidth = true;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return rt;
    }

    public static void Layout(GameObject go, float w, float h)
    {
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = w;
        le.preferredHeight = le.minHeight = h;
        ((RectTransform)go.transform).sizeDelta = new Vector2(w, h);
        if (go.TryGetComponent(out Image img)) img.preserveAspect = true;
    }

    public static Button Btn(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, size);

        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = Art.rounded;
        img.type = Image.Type.Sliced;
        img.color = color;

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.disabledColor = Color.white;
        b.colors = cb;

        rt.gameObject.AddComponent<ButtonFeedback>();
        return b;
    }

    public static Button PillButton(Transform parent, string name, string label, Sprite icon,
        Color color, Color textColor, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
    {
        Button b = Btn(parent, name, color, anchor, pos, size);
        b.image.pixelsPerUnitMultiplier = Mathf.Max(0.3f, 72f / size.y);

        RectTransform row = Row(b.transform, "Row", Center, Vector2.zero, size);
        row.GetComponent<HorizontalLayoutGroup>().spacing = fontSize * 0.3f;

        if (icon != null)
        {
            Image i = Img(row, "Icon", icon, textColor);
            Layout(i.gameObject, fontSize * 0.9f, fontSize * 0.9f);
        }

        Txt(row, "Label", label, fontSize, textColor, true);
        return b;
    }

    public static Button RoundButton(Transform parent, string name, Sprite icon, Color color, Color iconColor,
        Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, new Vector2(size, size));

        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = Art.circle;
        img.color = color;

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        rt.gameObject.AddComponent<ButtonFeedback>();

        Image i = Img(rt, "Icon", icon, iconColor);
        i.preserveAspect = true;
        Place(i.rectTransform, Center, Vector2.zero, new Vector2(size * 0.55f, size * 0.55f));
        return b;
    }

    public static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
        Color? color = null)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, size);

        Image shadow = Img(rt, "Shadow", Art.shadow, new Color(0, 0, 0, 0.55f), sliced: true);
        shadow.rectTransform.anchorMin = Vector2.zero;
        shadow.rectTransform.anchorMax = Vector2.one;
        shadow.rectTransform.offsetMin = new Vector2(-40, -56);
        shadow.rectTransform.offsetMax = new Vector2(40, 24);

        Image bg = Img(rt, "Background", Art.panel, color ?? Theme.Surface, sliced: true);
        Stretch(bg.rectTransform);
        bg.raycastTarget = true; // swallow taps on the card
        return rt;
    }

    /// <summary>A flat rounded tile (list rows, level tiles).</summary>
    public static Image Tile(Transform parent, string name, Color color, Vector2 size)
    {
        Image img = Img(parent, name, Art.rounded, color, sliced: true);
        img.rectTransform.sizeDelta = size;
        img.pixelsPerUnitMultiplier = Mathf.Max(0.5f, 72f / Mathf.Min(size.x, size.y));
        return img;
    }

    /// <summary>A full-screen canvas like the scenes' (1080x1920, Expand) with a safe-area child.</summary>
    public static RectTransform MakeCanvas(string name, int sortingOrder, out RectTransform root, bool persistent = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");
        if (persistent) Object.DontDestroyOnLoad(go);

        var canvas = go.GetComponent<UnityEngine.Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        root = (RectTransform)go.transform;
        return SafeArea(root);
    }

    public static RectTransform SafeArea(Transform parent)
    {
        RectTransform safe = Rect("SafeArea", parent);
        Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();
        return safe;
    }

    /// <summary>Dimmed full-screen overlay with a centred card that pops in (hidden at first).</summary>
    public static UIPanel Popup(RectTransform canvasRoot, string name, Vector2 cardSize, out RectTransform card)
    {
        RectTransform root = Rect(name, canvasRoot);
        Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();

        Image overlay = Img(root, "Overlay", null, Theme.Overlay);
        Stretch(overlay.rectTransform);
        overlay.raycastTarget = true; // block taps to whatever is behind

        RectTransform safe = SafeArea(root);
        RectTransform fit = Rect("Fit", safe);
        Place(fit, Center, Vector2.zero, cardSize);
        fit.gameObject.AddComponent<FitInParent>();
        card = Card(fit, "Card", Center, Vector2.zero, cardSize);

        var panel = root.gameObject.AddComponent<UIPanel>();
        panel.content = card;
        panel.Hide(true);
        return panel;
    }

    // Kept clear of the close button (30 inset + 110 wide + 16 gap, each side);
    // a long title shrinks a little to fit.
    public static TMP_Text Title(RectTransform card, string text)
    {
        TMP_Text t = Txt(card, "Title", text, 76, Theme.Text, true,
            Top, new Vector2(0, -50), new Vector2(card.sizeDelta.x - 312, 100));
        t.enableAutoSizing = true;
        t.fontSizeMax = 76;
        t.fontSizeMin = 54;
        return t;
    }

    public static Button CloseButton(RectTransform card)
    {
        Button b = RoundButton(card, "CloseButton", Art.close,
            Theme.SurfaceLight, Theme.Text, TopRight, new Vector2(-30, -30), 110);
        // The X image has a wide transparent border: a larger image makes a bolder X.
        ((RectTransform)b.transform.Find("Icon")).sizeDelta = new Vector2(94, 94);
        return b;
    }

    /// <summary>A vertical scrolling list filling a card below its title.</summary>
    public static RectTransform ScrollList(RectTransform card, float top, float bottom, float spacing)
    {
        RectTransform view = Rect("List", card);
        view.anchorMin = Vector2.zero;
        view.anchorMax = Vector2.one;
        view.offsetMin = new Vector2(40, bottom);
        view.offsetMax = new Vector2(-40, -top);
        view.gameObject.AddComponent<RectMask2D>();
        Image catcher = view.gameObject.AddComponent<Image>();
        catcher.color = Color.clear; // catches drags between rows

        RectTransform content = Rect("Content", view);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;

        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = false;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        v.padding = new RectOffset(0, 0, 6, 24);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
        return content;
    }

    /// <summary>A coin icon and amount, e.g. for prices and rewards.</summary>
    public static TMP_Text CoinAmount(Transform parent, string name, int amount, float size,
        Vector2 anchor, Vector2 pos)
    {
        RectTransform row = Row(parent, name, anchor, pos, new Vector2(size * 5f, size * 1.2f), size * 0.2f);
        Image coin = Img(row, "Coin", Art.coin, Color.white);
        Layout(coin.gameObject, size * 1.05f, size * 1.05f);
        return Txt(row, "Amount", amount.ToString(), size, Theme.Yellow, true);
    }
}
