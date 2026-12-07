using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Services prefab (Assets/Prefabs/Services) sits in every scene. The
/// first one loaded survives scene changes and owns audio and the fade used
/// between scenes; copies in later scenes remove themselves.
/// </summary>
[DefaultExecutionOrder(-200)]
public class Services : MonoBehaviour
{
    public const string MenuScene = "MainMenu";
    public const string GameScene = "Game";

    public static Services Instance { get; private set; }

    public AudioManager audioManager;
    [Tooltip("Full-screen fade used between scenes.")]
    public CanvasGroup fader;

    private bool loading;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Already have one from an earlier scene.
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        Application.targetFrameRate = 60;
        Input.multiTouchEnabled = true;

        if (audioManager != null) audioManager.Init();

        fader.alpha = 1f;
        fader.blocksRaycasts = false;
        StartCoroutine(Fade(1f, 0f, 0.35f));
    }

    public static void LoadScene(string sceneName)
    {
        if (Instance == null)
        {
            SceneManager.LoadScene(sceneName);
            return;
        }

        if (!Instance.loading)
            Instance.StartCoroutine(Instance.LoadRoutine(sceneName));
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        loading = true;
        fader.blocksRaycasts = true;

        yield return Fade(fader.alpha, 1f, 0.22f);

        Time.timeScale = 1f;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        while (!op.isDone)
            yield return null;

        yield return Fade(1f, 0f, 0.3f);

        fader.blocksRaycasts = false;
        loading = false;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            fader.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }

        fader.alpha = to;
    }
}
