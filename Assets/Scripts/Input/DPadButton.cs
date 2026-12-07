using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One arrow of the on-screen D-pad. Fires on touch-down (not release)
/// so turns feel instant.
/// </summary>
public class DPadButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public Vector2Int direction = Vector2Int.up;
    public Image background;

    private Color idleColor;
    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;
        if (background != null) idleColor = background.color;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        SwipeInput.Send(direction);
        Haptics.Vibrate(8, androidOnly: true);

        transform.localScale = baseScale * 0.9f;
        if (background != null) background.color = Color.Lerp(idleColor, Color.white, 0.25f);
    }

    public void OnPointerUp(PointerEventData eventData) => ResetLook();

    // A system gesture or leaving the app can swallow the finger's release.
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ResetLook();
    }

    private void OnDisable() => ResetLook();

    private void ResetLook()
    {
        if (baseScale == Vector3.zero) return; // before Awake
        transform.localScale = baseScale;
        if (background != null) background.color = idleColor;
    }
}
