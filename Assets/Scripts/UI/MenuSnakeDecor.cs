using UnityEngine;

/// <summary>
/// The snake that slithers around the main menu in a figure-eight, wearing
/// the equipped skin. Drives a <see cref="SnakeView"/> with a free-form path.
/// </summary>
[RequireComponent(typeof(SnakeView))]
public class MenuSnakeDecor : MonoBehaviour
{
    public float width = 2.1f;
    public float height = 1.3f;
    [Tooltip("Body and head size relative to the in-game snake. Smaller leaves the loop " +
             "room to read as round curves instead of a squashed blob.")]
    public float size = 0.6f;
    public float speed = 0.8f;
    public int points = 26;
    public float spacing = 0.085f;

    [Tooltip("Free space in the menu layout (a RectTransform between the BEST row and the " +
             "mode card). The snake is centred in it and its loop is shrunk to fit inside, " +
             "so it never slides under the menu on any screen shape. Empty = fixed size.")]
    public RectTransform area;

    private SnakeView view;
    private float phase;
    private float baseWidth, baseHeight;
    private Vector2Int fittedScreen;

    public SnakeView View => view;

    private void Awake()
    {
        view = GetComponent<SnakeView>();
        view.bodyWidth *= size;
        view.headSize *= size;
        baseWidth = width;
        baseHeight = height;
    }

    // Centre on the layout area and fit the figure-eight inside it.
    private void FitToArea()
    {
        Camera cam = Camera.main;
        if (area == null || cam == null) return;

        // The Game view can briefly have zero size (first frame, hidden or minimised
        // tab). Converting points with an empty camera rect logs "Screen position out
        // of view frustum", so wait for a real screen and fit then.
        if (cam.pixelWidth <= 0 || cam.pixelHeight <= 0) return;

        var screen = new Vector2Int(Screen.width, Screen.height);
        if (screen == fittedScreen) return;
        Canvas.ForceUpdateCanvases();

        var corners = new Vector3[4];
        area.GetWorldCorners(corners);
        Canvas canvas = area.GetComponentInParent<Canvas>();
        Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        float depth = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector2 p0 = RectTransformUtility.WorldToScreenPoint(uiCam, corners[0]);
        Vector2 p1 = RectTransformUtility.WorldToScreenPoint(uiCam, corners[2]);

        // Layout not built yet: try again next frame rather than keep a bad fit.
        if (p1.x - p0.x < 1f || p1.y - p0.y < 1f) return;
        fittedScreen = screen;

        Vector3 min = cam.ScreenToWorldPoint(new Vector3(p0.x, p0.y, depth));
        Vector3 max = cam.ScreenToWorldPoint(new Vector3(p1.x, p1.y, depth));

        transform.position = new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, transform.position.z);

        // Keep the head and body (not just the path) inside the area.
        float margin = Mathf.Max(view.headSize, view.bodyWidth) * 0.5f;
        width = Mathf.Clamp((max.x - min.x) * 0.5f - margin, 0.2f, baseWidth);
        height = Mathf.Clamp((max.y - min.y) * 0.5f - margin, 0.05f, baseHeight);
    }

    private void LateUpdate()
    {
        FitToArea();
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
