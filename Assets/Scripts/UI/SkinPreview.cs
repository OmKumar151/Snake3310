using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A small UI drawing of a skin: a row of body beads and a head. Also used
/// for player avatars (a head only), which can show the Google Play profile
/// picture instead.
/// </summary>
public class SkinPreview : MonoBehaviour
{
    [Tooltip("Body beads from head to tail.")]
    public Image[] beads = new Image[0];
    public Image head;
    public Image eyes;
    [Tooltip("Optional: round profile picture shown by ShowPhoto (avatars only).")]
    public RawImage photo;

    public void Show(SkinData skin, bool locked = false)
    {
        SetPhoto(null);
        float dim = locked ? 0.45f : 1f;

        for (int i = 0; i < beads.Length; i++)
        {
            float t = beads.Length > 1 ? i / (float)(beads.Length - 1) : 0f;
            Color c = skin.Sample(t);

            if (skin.pattern == BodyPattern.Stripes && i % 2 == 1) c *= 0.75f;
            if (skin.pattern == BodyPattern.Dots && i % 2 == 1) c *= 0.85f;

            c.a = 1f;
            beads[i].color = Color.Lerp(Theme.Surface, c, dim);
        }

        if (head != null) head.color = Color.Lerp(Theme.Surface, skin.headColor, dim);
        if (eyes != null) eyes.color = new Color(1f, 1f, 1f, locked ? 0.5f : 1f);
    }

    /// <summary>Shows a profile picture in place of the snake head.</summary>
    public void ShowPhoto(Texture texture)
    {
        SetPhoto(texture);
    }

    private void SetPhoto(Texture texture)
    {
        bool show = texture != null && photo != null;

        if (photo != null)
        {
            photo.texture = texture;
            // The photo sits under a round mask; toggle the mask object.
            Transform mask = photo.transform.parent;
            (mask != transform ? mask.gameObject : photo.gameObject).SetActive(show);
        }

        if (head != null) head.enabled = !show;
        if (eyes != null) eyes.enabled = !show;
        foreach (Image bead in beads)
            if (bead != null) bead.enabled = !show;
    }
}
