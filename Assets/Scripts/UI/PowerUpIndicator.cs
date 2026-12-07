using UnityEngine;
using UnityEngine.UI;

/// <summary>HUD badge for an active power-up with a draining ring.</summary>
public class PowerUpIndicator : MonoBehaviour
{
    public PowerUpType type;
    public Image ring;
    public Image icon;

    public PowerUpType Type => type;

    public void SetFraction(float f)
    {
        bool on = f > 0f;
        if (gameObject.activeSelf != on) gameObject.SetActive(on);
        if (!on) return;

        ring.fillAmount = f;

        // Blink in the last 20% so the player knows it's ending.
        float a = f < 0.2f && Mathf.Sin(Time.unscaledTime * 18f) < 0f ? 0.35f : 1f;
        icon.color = new Color(1f, 1f, 1f, a);
    }
}
