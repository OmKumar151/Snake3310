using UnityEngine;

/// <summary>
/// The snake that slithers around the main menu in a figure-eight, wearing
/// the equipped skin. Drives a <see cref="SnakeView"/> with a free-form path.
/// </summary>
[RequireComponent(typeof(SnakeView))]
public class MenuSnakeDecor : MonoBehaviour
{
    public float width = 2.1f;
    public float height = 0.9f;
    public float speed = 0.8f;
    public int points = 26;
    public float spacing = 0.085f;

    private SnakeView view;
    private float phase;

    public SnakeView View => view;

    private void Awake()
    {
        view = GetComponent<SnakeView>();
    }

    private void LateUpdate()
    {
        phase += Time.deltaTime * speed;

        view.BeginPath();
        for (int i = 0; i < points; i++)
        {
            float u = i / (float)(points - 1);
            view.AddPoint(PathAt(phase - i * spacing), u);
        }

        Vector3 head = PathAt(phase);
        Vector3 dir = PathAt(phase + 0.01f) - head;
        view.EndPath(head, dir);
    }

    private Vector3 PathAt(float t)
    {
        return transform.position + new Vector3(
            Mathf.Sin(t) * width,
            Mathf.Sin(t * 2f) * height,
            0f);
    }
}
