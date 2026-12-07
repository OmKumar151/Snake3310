using UnityEngine;

/// <summary>Small screen shake for crashes and big pickups.</summary>
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    private Vector3 basePosition;
    private float strength;
    private float duration;
    private float timeLeft;

    private void Awake() => Instance = this;

    private void Start() => basePosition = transform.localPosition;

    public static void Shake(float amount, float time)
    {
        if (Instance == null) return;

        Instance.strength = Mathf.Max(Instance.strength * (Instance.timeLeft / Mathf.Max(0.0001f, Instance.duration)), amount);
        Instance.duration = time;
        Instance.timeLeft = time;
    }

    private void LateUpdate()
    {
        if (timeLeft <= 0f)
        {
            transform.localPosition = basePosition;
            return;
        }

        timeLeft -= Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(timeLeft / duration);
        Vector2 offset = Random.insideUnitCircle * strength * k * k;
        transform.localPosition = basePosition + (Vector3)offset;
    }
}
