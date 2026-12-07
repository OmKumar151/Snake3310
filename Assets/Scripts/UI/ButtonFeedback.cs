using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Gives every button the same feel: squash on press, a click sound and a
/// tiny haptic tick on release.
/// </summary>
[RequireComponent(typeof(Button))]
public class ButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float pressedScale = 0.92f;
    public bool playClick = true;

    private Vector3 baseScale = Vector3.one;
    private bool pressed;
    private Button button;

    private void Awake()
    {
        baseScale = transform.localScale;
        button = GetComponent<Button>();
        button.onClick.AddListener(OnClick);
    }

    private void OnDisable()
    {
        pressed = false;
        transform.localScale = baseScale;
    }

    private void OnClick()
    {
        if (playClick) AudioManager.Play(Sfx.Click);
        Haptics.Vibrate(6, androidOnly: true);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!button.interactable) return;
        pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData) => pressed = false;
    public void OnPointerExit(PointerEventData eventData) => pressed = false;

    private void Update()
    {
        Vector3 target = pressed ? baseScale * pressedScale : baseScale;
        transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime));
    }
}
