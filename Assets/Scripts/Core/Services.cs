using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_ANDROID
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
#endif

/// <summary>
/// The Services prefab (Assets/Prefabs/Services) sits in every scene. The
/// first one loaded survives scene changes and owns audio, the loading
/// screen used at launch and between scenes, and the Google Play Games
/// account; copies in later scenes remove themselves.
///
/// Account: signs in with Google Play Games at launch (Android only, once the
/// game is set up in Window > Google Play Games > Setup). The player's name
/// and profile picture are shown in the menu, and SaveData is kept in Play
/// Games Saved Games so progress follows the Google account. Without a
/// sign-in the game plays as a guest and saves on the phone only.
/// </summary>
[DefaultExecutionOrder(-200)]
public class Services : MonoBehaviour
{
    public const string MenuScene = "MainMenu";
    public const string GameScene = "Game";

    public static Services Instance { get; private set; }

    public AudioManager audioManager;
    [Tooltip("Full-screen loading screen (Services > Fader) faded in between scenes.")]
    public CanvasGroup fader;

    [Header("Loading Screen (children of the Fader)")]
    [Tooltip("Filled image that shows the load progress.")]
    public Image loadingBar;
    [Tooltip("Beads of the little loading snake; they bob one after another.")]
    public RectTransform[] loadingBeads;
    [Tooltip("Shortest time the loading screen stays up, so it never just flickers.")]
    public float minLoadingTime = 0.6f;

    private bool loading;
    private float shownProgress;

    /// <summary>The loading screen is up (launch or a scene change).</summary>
    public static bool IsLoading => Instance != null && Instance.loading;

    // ---------------- ACCOUNT ----------------

    /// <summary>Sign-in state, name or profile picture changed.</summary>
    public static event Action AccountChanged;

    public bool IsSignedIn { get; private set; }
    public string PlayerName { get; private set; } = "";
    /// <summary>Google Play profile picture; null until it has downloaded.</summary>
    public Texture2D Photo { get; private set; }

    private const string SaveName = "snake3310_progress";
    // Not part of SaveData, so never uploaded: whether THIS phone has synced
    // with the cloud at least once.
    private const string SyncedOnceKey = "cloud_synced_once";

    private bool cloudBusy;
    private bool dirty;
    private string pendingImport;
    private string loadingScene; // scene being loaded, null when none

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
        gameObject.AddComponent<Ads>();

        SaveData.Changed += OnSaveChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;

        StartCoroutine(BootRoutine());
        StartSignIn(manual: false);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        SaveData.Changed -= OnSaveChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    // Launch: the first scene is already loaded; show the loading screen
    // filling up briefly, then reveal the menu.
    private IEnumerator BootRoutine()
    {
        loading = true;
        fader.alpha = 1f;
        fader.blocksRaycasts = true;
        SetProgress(0f, true);

        for (float t = 0f; t < minLoadingTime; t += Time.unscaledDeltaTime)
        {
            SetProgress(t / minLoadingTime, false);
            yield return null;
        }

        SetProgress(1f, false);
        yield return Fade(1f, 0f, 0.35f);
        fader.blocksRaycasts = false;
        loading = false;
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
        loadingScene = sceneName;
        fader.blocksRaycasts = true;
        SetProgress(0f, true);

        yield return Fade(fader.alpha, 1f, 0.22f);

        Time.timeScale = 1f;
        float start = Time.unscaledTime;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        op.allowSceneActivation = false;

        // Unity stops at 0.9 until the scene is allowed to activate.
        while (op.progress < 0.9f || Time.unscaledTime - start < minLoadingTime)
        {
            float real = Mathf.Clamp01(op.progress / 0.9f);
            float timed = Mathf.Clamp01((Time.unscaledTime - start) / minLoadingTime);
            SetProgress(Mathf.Min(real, timed) * 0.95f, false);
            yield return null;
        }

        op.allowSceneActivation = true;
        while (!op.isDone)
            yield return null;

        SetProgress(1f, false);
        yield return null;
        yield return Fade(1f, 0f, 0.3f);

        fader.blocksRaycasts = false;
        loading = false;
        loadingScene = null;
    }

    private void SetProgress(float value, bool instant)
    {
        shownProgress = instant ? value : Mathf.Max(shownProgress, value);
        if (loadingBar != null) loadingBar.fillAmount = shownProgress;
    }

    // The loading snake: each bead bobs a little after the one before it.
    private void Update()
    {
        if (loadingBeads == null || fader == null || fader.alpha <= 0f) return;

        float time = Time.unscaledTime * 7f;
        for (int i = 0; i < loadingBeads.Length; i++)
        {
            if (loadingBeads[i] == null) continue;
            Vector2 p = loadingBeads[i].anchoredPosition;
            p.y = Mathf.Sin(time - i * 0.7f) * 16f;
            loadingBeads[i].anchoredPosition = p;
        }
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

    // ======================================================== ACCOUNT

    /// <summary>
    /// True on an Android phone once Play Games is set up for this game
    /// (an app id was saved in Window > Google Play Games > Setup).
    /// </summary>
    public static bool AccountsAvailable
    {
        get
        {
#if UNITY_ANDROID
            if (Application.platform != RuntimePlatform.Android) return false;
            PlayGamesSettings settings = PlayGamesSettings.LoadInstance();
            return settings != null && !string.IsNullOrEmpty(settings.AppId);
#else
            return false;
#endif
        }
    }

    /// <summary>For the "Sign in" button, after automatic sign-in failed or was cancelled.</summary>
    public void SignIn()
    {
        if (!IsSignedIn) StartSignIn(manual: true);
    }

    private void StartSignIn(bool manual)
    {
        if (!AccountsAvailable) return;
#if UNITY_ANDROID
        if (!manual)
        {
            PlayGamesPlatform.Activate();
            PlayGamesPlatform.Instance.Authenticate(OnAuthenticated);
        }
        else
        {
            PlayGamesPlatform.Instance.ManuallyAuthenticate(OnAuthenticated);
        }
#endif
    }

    private void OnSaveChanged() => dirty = true;

    private void OnApplicationPause(bool paused)
    {
        if (paused) UploadIfDirty();
    }

    private void OnApplicationQuit() => UploadIfDirty();

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pendingImport != null && scene.name == MenuScene)
        {
            string json = pendingImport;
            pendingImport = null;
            ApplyCloudSave(json);
            return;
        }

        UploadIfDirty();
    }

    private void UploadIfDirty()
    {
        // A cloud save waiting to be restored must not be overwritten first.
        if (pendingImport != null) return;

        if (dirty && IsSignedIn && PlayerPrefs.GetInt(SyncedOnceKey, 0) == 1)
            Upload();
    }

    private void MarkSynced()
    {
        PlayerPrefs.SetInt(SyncedOnceKey, 1);
        PlayerPrefs.Save();
    }

    // Restores the cloud copy, then reloads the menu so everything shows it.
    private void ApplyCloudSave(string json)
    {
        MarkSynced();
        if (!SaveData.Import(json)) return;
        dirty = false;
        StartCoroutine(ReloadMenuWhenFree());
    }

    private IEnumerator ReloadMenuWhenFree()
    {
        while (loading) yield return null;
        LoadScene(MenuScene);
    }

#if UNITY_ANDROID
    private void OnAuthenticated(SignInStatus status)
    {
        IsSignedIn = status == SignInStatus.Success;

        if (IsSignedIn)
        {
            PlayerName = PlayGamesPlatform.Instance.GetUserDisplayName() ?? "";
            StartCoroutine(LoadPhoto());
            Download();
        }

        AccountChanged?.Invoke();
    }

    // The profile picture downloads after sign-in; wait for it (up to 20 s).
    private IEnumerator LoadPhoto()
    {
        for (float t = 0f; t < 20f; t += Time.unscaledDeltaTime)
        {
            Texture2D image = PlayGamesPlatform.Instance.localUser.image;
            if (image != null)
            {
                // The plugin hands back a black texture when the download failed.
                if (image != Texture2D.blackTexture)
                {
                    Photo = image;
                    AccountChanged?.Invoke();
                }
                yield break;
            }
            yield return null;
        }
    }

    private ISavedGameClient Client => PlayGamesPlatform.Instance.SavedGame;

    private void OpenSave(Action<ISavedGameMetadata> onOpened)
    {
        if (cloudBusy) return;
        cloudBusy = true;

        Client.OpenWithAutomaticConflictResolution(SaveName, DataSource.ReadNetworkOnly,
            ConflictResolutionStrategy.UseMostRecentlySaved, (status, metadata) =>
            {
                if (status != SavedGameRequestStatus.Success)
                {
                    cloudBusy = false;
                    Debug.LogWarning("Services: opening the cloud save failed: " + status);
                    return;
                }

                onOpened(metadata);
            });
    }

    private void Download()
    {
        OpenSave(metadata =>
        {
            Client.ReadBinaryData(metadata, (status, data) =>
            {
                cloudBusy = false;

                if (status != SavedGameRequestStatus.Success)
                {
                    Debug.LogWarning("Services: reading the cloud save failed: " + status);
                    return;
                }

                OnCloudDataRead(data);
            });
        });
    }

    private void OnCloudDataRead(byte[] data)
    {
        bool syncedBefore = PlayerPrefs.GetInt(SyncedOnceKey, 0) == 1;

        // Nothing in the cloud yet: this phone's progress becomes the cloud save.
        if (data == null || data.Length == 0)
        {
            MarkSynced();
            Upload();
            return;
        }

        string json = Encoding.UTF8.GetString(data);
        long cloudTime = SaveData.GetExportModified(json);

        // First sync on this phone (e.g. a reinstall): the cloud always wins,
        // so default settings written at launch can't replace real progress.
        // After that, whichever copy changed last wins.
        bool useCloud = !syncedBefore || cloudTime > SaveData.LastModified;

        if (!useCloud)
        {
            if (SaveData.LastModified > cloudTime) Upload();
            return;
        }

        // Never pull the player out of a game (or one that is just loading);
        // restore on the menu. Only then does this phone count as synced, so if
        // the app is closed before that, the cloud still wins next time.
        bool onMenu = SceneManager.GetActiveScene().name == MenuScene &&
                      (loadingScene == null || loadingScene == MenuScene);
        if (onMenu) ApplyCloudSave(json);
        else
        {
            pendingImport = json;
            PlayerPrefs.SetInt(SyncedOnceKey, 0);
            PlayerPrefs.Save();
        }
    }

    private void Upload()
    {
        // Another cloud request is running: stay dirty and retry on the next
        // pause or scene change.
        if (cloudBusy) return;

        dirty = false;
        byte[] data = Encoding.UTF8.GetBytes(SaveData.Export());

        OpenSave(metadata =>
        {
            SavedGameMetadataUpdate update = new SavedGameMetadataUpdate.Builder()
                .WithUpdatedDescription("Snake3310 progress")
                .Build();

            Client.CommitUpdate(metadata, update, data, (status, _) =>
            {
                cloudBusy = false;

                if (status != SavedGameRequestStatus.Success)
                {
                    dirty = true;
                    Debug.LogWarning("Services: uploading the cloud save failed: " + status);
                }
            });
        });
    }
#else
    private void Upload() { dirty = false; }
#endif
}
