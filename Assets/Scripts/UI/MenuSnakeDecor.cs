using UnityEngine;

/// <summary>
/// The snake that circles the main menu on an oval loop, wearing the equipped
/// skin. Drives a <see cref="SnakeView"/> with a free-form path.
/// The loop never crosses itself and the snake only covers part of it, so the
/// head never runs over the body. When space is tight the whole snake (loop,
/// body and head) shrinks evenly instead of the loop being squashed flat.
/// </summary>
[RequireComponent(typeof(SnakeView))]
public class MenuSnakeDecor : MonoBehaviour
{
    [Tooltip("Half width of the oval loop, in world units, before fitting.")]
    public float width = 1.8f;
    [Tooltip("Half height of the oval loop, in world units, before fitting.")]
    public float height = 1.0f;
    [Tooltip("Body and head size relative to the in-game snake.")]
    public float size = 0.6f;
    public float speed = 0.8f;
    public int points = 26;
    [Tooltip("Path spacing between body points (radians). points x spacing must stay well " +
             "under 2*PI (one lap) so the head never reaches the tail.")]
    public float spacing = 0.085f;

    [Tooltip("Free space in the menu layout (a RectTransform between the BEST row and the " +
             "mode card). The snake is centred in it and scaled to fit inside, so it never " +
             "slides under the menu on any screen shape. Empty = fixed size.")]
    public RectTransform area;

    private SnakeView view;
    private float phase;
    private float baseWidth, baseHeight, baseBody, baseHead;
    private Vector2Int fittedScreen;

    public SnakeView View => view;

    private void Awake()
    {
        view = GetComponent<SnakeView>();
        baseWidth = width;
        baseHeight = height;
        baseBody = view.bodyWidth * size;
        baseHead = view.headSize * size;
        ApplyScale(1f);
    }

    private void ApplyScale(float k)
    {
        width = baseWidth * k;
        height = baseHeight * k;
        view.bodyWidth = baseBody * k;
        view.headSize = baseHead * k;
    }

    /// <summary>Fit again on the next frame (the area changed size, e.g. for the banner ad).</summary>
    public void Refit() => fittedScreen = default;

    // Centre on the layout area and scale the whole snake to fit inside it.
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

        // Room needed at full size: the loop plus half the head (or body) on each side.
        float margin = Mathf.Max(baseHead, baseBody) * 0.5f;
        float fitX = (max.x - min.x) * 0.5f / (baseWidth + margin);
        float fitY = (max.y - min.y) * 0.5f / (baseHeight + margin);
        ApplyScale(Mathf.Clamp(Mathf.Min(fitX, fitY), 0.2f, 1f));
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

    // An oval, travelled anticlockwise.
    private Vector3 PathAt(float t)
    {
        return transform.position + new Vector3(
            Mathf.Cos(t) * width,
            Mathf.Sin(t) * height,
            0f);
    }
}
