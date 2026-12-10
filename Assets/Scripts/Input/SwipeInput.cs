using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Turns swipes (touch or mouse drag) and arrow/WASD keys into a direction.
/// A single continuous drag can chain several turns: every time the finger
/// travels past the threshold a new direction fires and the start point resets.
/// Touches that begin on a UI element (e.g. the pause button) are ignored.
///
/// Phone gestures: when the system takes a touch over (back swipe from a
/// side, home / app-switch swipe from the bottom, notification shade from
/// the top) the touch arrives as Canceled. That is not the player's swipe,
/// so it never turns the snake. Losing focus forgets any touch in progress.
/// </summary>
public class SwipeInput : MonoBehaviour
{
    public static event Action<Vector2Int> DirectionPressed;

    [Tooltip("Swipe distance for Low / Medium / High sensitivity, as a fraction of the screen's shorter side.")]
    public float[] thresholds = { 0.075f, 0.05f, 0.032f };

    [Tooltip("Fire while the finger is still moving (snappier) instead of only on release.")]
    public bool fireDuringDrag = true;

    [Tooltip("A second turn in the same drag needs this many times the normal distance, so one swipe gives one turn.")]
    public float extraTurnDistance = 1.8f;

    [Tooltip("While dragging, the main direction must be this much stronger than the other before it counts (diagonal drags wait).")]
    public float dragAxisRatio = 1.35f;

    private bool tracking;
    private int fingerId = -1;
    private Vector2 startPos;
    private int turnsThisTouch;

    private float ThresholdPixels
    {
        get
        {
            int i = Mathf.Clamp(SaveData.Sensitivity, 0, thresholds.Length - 1);
            return thresholds[i] * Mathf.Min(Screen.width, Screen.height);
        }
    }

    /// <summary>Lets other controls (the on-screen D-pad) steer the snake.</summary>
    public static void Send(Vector2Int dir) => DirectionPressed?.Invoke(dir);

    private void Update()
    {
        ReadKeyboard();

        if (Input.touchCount > 0)
            ReadTouches();
        else if (!Input.touchSupported)
            ReadMouse();
    }

    private void ReadKeyboard()
    {
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) Send(Vector2Int.up);
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) Send(Vector2Int.down);
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) Send(Vector2Int.left);
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) Send(Vector2Int.right);
    }

    private void ReadTouches()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);

            if (!tracking)
            {
                if (touch.phase == TouchPhase.Began && !IsOverUI(touch.fingerId))
                {
                    tracking = true;
                    fingerId = touch.fingerId;
                    startPos = touch.position;
                    turnsThisTouch = 0;
                }
                continue;
            }

            if (touch.fingerId != fingerId)
                continue;

            switch (touch.phase)
            {
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    if (fireDuringDrag) TrySwipe(touch.position, released: false);
                    break;

                case TouchPhase.Ended:
                    TrySwipe(touch.position, released: true);
                    tracking = false;
                    fingerId = -1;
                    break;

                case TouchPhase.Canceled:
                    // Taken over by a system gesture: not a turn.
                    tracking = false;
                    fingerId = -1;
                    break;
            }
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            tracking = false;
            fingerId = -1;
        }
    }

    private void ReadMouse()
    {
        if (Input.GetMouseButtonDown(0) && !IsOverUI(-1))
        {
            tracking = true;
            startPos = Input.mousePosition;
            turnsThisTouch = 0;
        }
        else if (tracking && Input.GetMouseButton(0))
        {
            if (fireDuringDrag) TrySwipe(Input.mousePosition, released: false);
        }
        else if (tracking && Input.GetMouseButtonUp(0))
        {
            TrySwipe(Input.mousePosition, released: true);
            tracking = false;
        }
    }

    private void TrySwipe(Vector2 position, bool released)
    {
        Vector2 delta = position - startPos;

        // One swipe = one turn: chaining another turn in the same drag
        // takes a clearly longer stroke.
        float needed = ThresholdPixels * (turnsThisTouch == 0 ? 1f : extraTurnDistance);
        if (delta.magnitude < needed)
            return;

        // Mid-drag, wait until a diagonal stroke shows its direction.
        float ax = Mathf.Abs(delta.x), ay = Mathf.Abs(delta.y);
        if (!released && Mathf.Max(ax, ay) < dragAxisRatio * Mathf.Min(ax, ay))
            return;

        Vector2Int dir = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
            ? new Vector2Int(delta.x > 0 ? 1 : -1, 0)
            : new Vector2Int(0, delta.y > 0 ? 1 : -1);

        startPos = position;
        turnsThisTouch++;
        Send(dir);
    }

    private static bool IsOverUI(int pointerId)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;

        return pointerId < 0
            ? es.IsPointerOverGameObject()
            : es.IsPointerOverGameObject(pointerId);
    }
}
