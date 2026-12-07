using System.Collections;
using UnityEngine;

/// <summary>
/// A screen or popup that fades and scales in/out. Uses unscaled time so it
/// animates while the game is paused.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class UIPanel : MonoBehaviour
{
    [Tooltip("Optional child that pops (scales) in; the whole panel fades.")]
    public RectTransform content;

    public float duration = 0.22f;

    public bool IsShown { get; private set; }

    private CanvasGroup group;
    private Coroutine routine;

    private CanvasGroup Group => group != null ? group : (group = GetComponent<CanvasGroup>());

    public void Show(bool instant = false)
    {
        IsShown = true;
        gameObject.SetActive(true);
        Group.interactable = true;
        Group.blocksRaycasts = true;
        Animate(1f, instant);
    }

    public void Hide(bool instant = false)
    {
        IsShown = false;
        Group.interactable = false;
        Group.blocksRaycasts = false;

        if (!gameObject.activeInHierarchy)
        {
            Group.alpha = 0f;
            gameObject.SetActive(false);
            return;
        }

        Animate(0f, instant);
    }

    public void SetShown(bool shown, bool instant = false)
    {
        if (shown) Show(instant);
        else Hide(instant);
    }

    private void Animate(float target, bool instant)
    {
        if (routine != null) StopCoroutine(routine);

        if (instant || !gameObject.activeInHierarchy)
        {
            Apply(target);
            if (target <= 0f) gameObject.SetActive(false);
            return;
        }

        routine = StartCoroutine(AnimateRoutine(target));
    }

    private IEnumerator AnimateRoutine(float target)
    {
        float start = Group.alpha;
        float time = 0f;
        float span = duration * Mathf.Abs(target - start);

        while (time < span)
        {
            time += Time.unscaledDeltaTime;
            float k = Mathf.Lerp(start, target, Mathf.Clamp01(time / span));
            Apply(k);
            yield return null;
        }

        Apply(target);
        routine = null;

        if (target <= 0f) gameObject.SetActive(false);
    }

    private void Apply(float k)
    {
        Group.alpha = k;

        if (content != null)
        {
            // Ease-out-back pop when showing, quick shrink when hiding.
            float s = IsShown ? EaseOutBack(k) : Mathf.Lerp(0.9f, 1f, k);
            content.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, s);
        }
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
