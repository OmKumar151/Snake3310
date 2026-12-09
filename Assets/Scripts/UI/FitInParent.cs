using UnityEngine;

/// <summary>
/// Scales this RectTransform evenly so it (plus a margin) always fits inside
/// its parent. A popup card designed for 1080x1920 then still fits on a short
/// screen, in split-screen or under a large notch, without being squashed.
/// It never grows past <see cref="maxScale"/>.
/// Put it on a holder around the content: <see cref="UIPanel"/> animates the
/// content's own scale, so the two must not share a transform.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class FitInParent : MonoBehaviour
{
    [Tooltip("Space kept free around the content, in canvas units.")]
    public Vector2 margin = new Vector2(40f, 60f);
    public float maxScale = 1f;

    private RectTransform rt;
    private Vector2 lastParent, lastSize;

    private void OnEnable()
    {
        rt = (RectTransform)transform;
        lastParent = lastSize = Vector2.zero;
        Fit();
    }

    private void LateUpdate() => Fit();

    private void Fit()
    {
        var parent = rt.parent as RectTransform;
        if (parent == null) return;

        Vector2 room = parent.rect.size;
        Vector2 size = rt.sizeDelta;
        if (room == lastParent && size == lastSize) return;
        lastParent = room;
        lastSize = size;
        if (room.x <= 0f || room.y <= 0f || size.x <= 0f || size.y <= 0f) return;

        float k = Mathf.Min((room.x - margin.x * 2f) / size.x, (room.y - margin.y * 2f) / size.y);
        k = Mathf.Clamp(k, 0.3f, maxScale);
        rt.localScale = new Vector3(k, k, 1f);
    }
}
