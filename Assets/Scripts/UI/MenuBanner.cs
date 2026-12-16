using UnityEngine;

/// <summary>
/// Bottom banner ad on the main menu. Lives on the "MenuBanner" object in the
/// MainMenu scene; its references are set in the Inspector.
///
/// The menu's lowest buttons sit near the bottom of the screen, so once a
/// banner has loaded they slide up just enough to clear it plus a gap (no
/// accidental taps on the ad); the decorative snake's area above them gets
/// that much shorter. No banner = the menu stays exactly as laid out. The
/// banner hides while any popup or the loading screen is up.
/// </summary>
public class MenuBanner : MonoBehaviour
{
    [Tooltip("The menu, to know when a popup is open.")]
    public MenuUI menu;
    [Tooltip("Main panel the buttons sit in; its bottom is the safe-area bottom.")]
    public RectTransform panel;
    [Tooltip("The bottom group that moves up above the banner (mode card, Play, Skins, Quit).")]
    public RectTransform[] lifted = new RectTransform[0];
    [Tooltip("Decorative snake; the bottom of its area moves up with the buttons.")]
    public MenuSnakeDecor decor;

    [Tooltip("Canvas units between the top of the banner and the lowest button.")]
    public float gap = 40f;
    [Tooltip("Seconds the buttons take to slide up when the banner loads on this screen.")]
    public float slideTime = 0.3f;

    private Vector2[] basePos;
    private RectTransform area;
    private Vector2 areaBaseMin;

    private float lift, liftTarget = -1f; // -1 = no banner yet
    private bool shown;

    private void Start()
    {
        basePos = new Vector2[lifted.Length];
        for (int i = 0; i < lifted.Length; i++)
            if (lifted[i] != null) basePos[i] = lifted[i].anchoredPosition;

        area = decor != null ? decor.area : null;
        if (area != null) areaBaseMin = area.offsetMin;
    }

    private void Update()
    {
        if (panel == null || basePos == null) return;

        if (liftTarget < 0f)
        {
            float px = Ads.BannerHeight;
            if (px <= 0f) return; // no banner (yet): menu unchanged
            liftTarget = NeededLift(px);
        }

        // Slide the bottom group up (instantly if the banner was ready on arrival).
        if (lift < liftTarget)
        {
            lift = Time.timeSinceLevelLoad < 0.5f ? liftTarget
                : Mathf.MoveTowards(lift, liftTarget, liftTarget / slideTime * Time.unscaledDeltaTime);
            ApplyLift();
        }

        bool want = lift >= liftTarget && (menu == null || !menu.AnyPopupOpen()) && !Services.IsLoading;
        if (want != shown)
        {
            shown = want;
            Ads.ShowBanner(want);
        }
    }

    private void OnDestroy()
    {
        if (shown) Ads.ShowBanner(false);
    }

    // How far the buttons must rise so their lowest edge clears the banner
    // plus the gap. Measured from the safe-area bottom (the panel's bottom),
    // which is the most the banner can cover.
    private float NeededLift(float bannerPx)
    {
        Canvas canvas = panel.GetComponentInParent<Canvas>();
        float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        float bannerUnits = bannerPx / Mathf.Max(0.01f, scale);

        Canvas.ForceUpdateCanvases();
        float lowest = float.MaxValue;
        var corners = new Vector3[4];
        foreach (RectTransform rt in lifted)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) continue;
            rt.GetWorldCorners(corners);
            lowest = Mathf.Min(lowest, panel.InverseTransformPoint(corners[0]).y);
        }
        if (lowest == float.MaxValue) return 0f;

        float clearance = lowest - panel.rect.yMin;
        return Mathf.Max(0f, bannerUnits + gap - clearance);
    }

    private void ApplyLift()
    {
        for (int i = 0; i < lifted.Length; i++)
            if (lifted[i] != null) lifted[i].anchoredPosition = basePos[i] + new Vector2(0f, lift);

        if (area != null)
        {
            area.offsetMin = areaBaseMin + new Vector2(0f, lift);
            if (decor != null) decor.Refit();
        }
    }
}
