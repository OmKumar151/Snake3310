using System;
using UnityEngine;

/// <summary>
/// Bottom banner ad on the main menu. Added in code by MenuUI.
///
/// The menu's lowest buttons sit near the bottom of the screen, so once a
/// banner has loaded they slide up just enough to clear it plus a gap (no
/// accidental taps on the ad); the decorative snake's area above them gets
/// that much shorter. No banner = the menu stays exactly as built. The banner
/// hides while any popup is open.
/// </summary>
public class MenuBanner : MonoBehaviour
{
    private const float Gap = 40f;        // canvas units between the banner and the buttons
    private const float SlideTime = 0.3f;

    private RectTransform panel;
    private RectTransform[] lifted;       // the bottom group that moves up
    private Vector2[] basePos;
    private RectTransform area;           // decorative snake's area; its bottom moves up
    private Vector2 areaBaseMin;
    private MenuSnakeDecor decor;
    private Func<bool> popupOpen;

    private float lift, liftTarget = -1f; // -1 = no banner yet
    private bool shown;

    public void Init(RectTransform panel, RectTransform[] lifted, MenuSnakeDecor decor, Func<bool> popupOpen)
    {
        this.panel = panel;
        this.lifted = Array.FindAll(lifted, r => r != null);
        this.decor = decor;
        this.popupOpen = popupOpen;
        area = decor != null ? decor.area : null;

        basePos = new Vector2[this.lifted.Length];
        for (int i = 0; i < this.lifted.Length; i++) basePos[i] = this.lifted[i].anchoredPosition;
        if (area != null) areaBaseMin = area.offsetMin;
    }

    private void Update()
    {
        if (panel == null) return;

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
                : Mathf.MoveTowards(lift, liftTarget, liftTarget / SlideTime * Time.unscaledDeltaTime);
            ApplyLift();
        }

        bool want = lift >= liftTarget && !popupOpen() && !Services.IsLoading;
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
            if (!rt.gameObject.activeInHierarchy) continue;
            rt.GetWorldCorners(corners);
            lowest = Mathf.Min(lowest, panel.InverseTransformPoint(corners[0]).y);
        }
        if (lowest == float.MaxValue) return 0f;

        float clearance = lowest - panel.rect.yMin;
        return Mathf.Max(0f, bannerUnits + Gap - clearance);
    }

    private void ApplyLift()
    {
        for (int i = 0; i < lifted.Length; i++)
            lifted[i].anchoredPosition = basePos[i] + new Vector2(0f, lift);

        if (area != null)
        {
            area.offsetMin = areaBaseMin + new Vector2(0f, lift);
            if (decor != null) decor.Refit();
        }
    }
}
