using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu: Snake3310 > Build Game
///
/// Turns the generated art into real, editable project content:
///   • Prefabs:  Assets/Prefabs/Services, Assets/Prefabs/Pickups/* (one per food / power-up)
///   • Materials: snake body patterns and particle materials (Assets/Art/Materials)
///   • Resources/GameConfig (skins, foods, power-ups, rules)
///   • Scenes/MainMenu and Scenes/Game with every object in the Hierarchy
///   • build settings (MainMenu first) and portrait orientation
///
/// Prefabs, materials and the config are only created when missing, so your
/// edits to them are kept. The two scenes are rebuilt from scratch each time:
/// once you start editing the scenes by hand, stop re-running this.
/// It runs by itself once, the first time the scenes don't exist yet.
/// </summary>
public static class GameBuilder
{
    private const string Art = "Assets/Art/";
    private const string AudioDir = "Assets/Audio/";
    private const string ConfigPath = "Assets/Resources/GameConfig.asset";
    private const string MaterialDir = "Assets/Art/Materials";
    private const string PrefabDir = "Assets/Prefabs";
    private const string PickupDir = "Assets/Prefabs/Pickups";
    private const string ServicesPath = "Assets/Prefabs/Services.prefab";
    /// <summary>
    /// App name under the phone's icon. Kept short so launchers don't cut it off;
    /// the full store title "Noodle Night: Snake Game" is set in the Play Console.
    /// </summary>
    public const string GameTitle = "Noodle Night";

    public const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    public const string GameScenePath = "Assets/Scenes/Game.unity";

    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 Top = new Vector2(0.5f, 1f);
    private static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
    private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
    private static readonly Vector2 TopRight = new Vector2(1f, 1f);
    private static readonly Vector2 Left = new Vector2(0f, 0.5f);
    private static readonly Vector2 Right = new Vector2(1f, 0.5f);

    // ======================================================== MENU ITEMS

    [MenuItem("Snake3310/Build Game (Scenes + Prefabs)", priority = 0)]
    private static void BuildFromMenu() => Build(auto: false);

    public static void Build(bool auto)
    {
        if (!auto && !EditorUtility.DisplayDialog("Build Game",
                "This will create any missing prefabs, materials and GameConfig, then rebuild:\n\n" +
                "• Assets/Scenes/MainMenu.unity\n" +
                "• Assets/Scenes/Game.unity\n\n" +
                "Both scenes are rebuilt from scratch (hand edits in them are lost).",
                "Build", "Cancel"))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        try
        {
            EditorUtility.DisplayProgressBar("Snake3310", "Importing art...", 0.1f);
            ReimportArt();

            EditorUtility.DisplayProgressBar("Snake3310", "Materials and prefabs...", 0.25f);
            EnsureFolder(MaterialDir);
            EnsureFolder(PickupDir);
            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Scenes");

            EditorUtility.DisplayProgressBar("Snake3310", "Game config...", 0.4f);
            GameConfig config = EnsureConfig(false);
            ExtrasArtBuilder.Build();
            GameObject services = EnsureServicesPrefab();
            EnsureLoadingScreen(ServicesPath);

            EditorUtility.DisplayProgressBar("Snake3310", "Main menu scene...", 0.55f);
            BuildMenuScene(config, services);

            EditorUtility.DisplayProgressBar("Snake3310", "Game scene...", 0.8f);
            BuildGameScene(config, services);

            ConfigureProject();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        EditorSceneManager.OpenScene(MenuScenePath);

        const string msg = "MainMenu and Game scenes are in Assets/Scenes, prefabs in Assets/Prefabs.\n\n" +
                           "MainMenu is open now. Set the Game view to a portrait size (e.g. 1080x1920) and press Play.";
        Debug.Log("Snake3310: " + msg);
        if (auto) EditorUtility.DisplayDialog("Snake3310 is ready", msg, "OK");
    }

    [MenuItem("Snake3310/Reset Game Config", priority = 20)]
    private static void ResetConfig()
    {
        if (!EditorUtility.DisplayDialog("Reset Game Config",
                "Overwrite GameConfig with the default skins, foods and power-ups? " +
                "Any tuning you did in it will be lost.", "Reset", "Cancel"))
            return;

        ReimportArt();
        EnsureConfig(true);
    }

    [MenuItem("Snake3310/Testing/Add 500 Coins", priority = 40)]
    private static void AddCoins()
    {
        SaveData.AddCoins(500);
        Debug.Log("Snake3310: coins = " + SaveData.Coins);
    }

    [MenuItem("Snake3310/Testing/Daily Reward - Pretend A Day Passed", priority = 42)]
    private static void DailyNextDay()
    {
        // Moving the last claim one day back makes today the next day of the run.
        if (SaveData.DailyLastDay > 0) SaveData.DailyLastDay -= 1;
        Debug.Log($"Snake3310: daily streak {SaveData.DailyStreak}, can claim: {DailyReward.CanClaim} " +
                  "(reopen the popup or replay the menu to see it)");
    }

    [MenuItem("Snake3310/Testing/Daily Reward - Reset Streak", priority = 43)]
    private static void DailyReset()
    {
        SaveData.DailyStreak = 0;
        SaveData.DailyLastDay = 0;
        Debug.Log("Snake3310: daily reward reset to day 1");
    }

    [MenuItem("Snake3310/Testing/Clear Save Data", priority = 41)]
    private static void ClearSave()
    {
        if (EditorUtility.DisplayDialog("Clear Save Data",
                "Delete high scores, coins, unlocked skins and settings?", "Delete", "Cancel"))
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
        }
    }

    // ======================================================== ASSETS

    private static void ReimportArt()
    {
        const ImportAssetOptions opts = ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate;
        AssetDatabase.ImportAsset("Assets/Art", opts);
        AssetDatabase.ImportAsset("Assets/Audio", opts);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static Sprite S(string rel)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(Art + rel);
        if (s == null) Debug.LogWarning("Snake3310: missing sprite " + Art + rel);
        return s;
    }

    private static Texture2D T(string rel) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + rel);
    private static AudioClip A(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + file);

    private static Shader SpriteShader()
    {
        Shader shader = null;
        if (GraphicsSettings.currentRenderPipeline != null)
            shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        return shader != null ? shader : Shader.Find("Sprites/Default");
    }

    private static Material EnsureMaterial(string name, Texture texture)
    {
        string path = MaterialDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (mat == null)
        {
            mat = new Material(SpriteShader()) { name = name, mainTexture = texture };
            AssetDatabase.CreateAsset(mat, path);
        }

        return mat;
    }

    // ---------- Prefabs ----------

    private static Pickup EnsurePickupPrefab(string name, Sprite sprite, Color color)
    {
        string path = PickupDir + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<Pickup>(path);
        if (existing != null) return existing;

        var root = new GameObject(name);
        var pickup = root.AddComponent<Pickup>();
        root.transform.localScale = Vector3.one * 0.86f;

        var glow = new GameObject("Glow").AddComponent<SpriteRenderer>();
        glow.transform.SetParent(root.transform, false);
        glow.transform.localScale = Vector3.one * 1.7f;
        glow.sprite = S("FX/fx_glow.png");
        glow.color = color.WithAlpha(0.35f);
        glow.sortingOrder = SortOrder.PickupGlow;

        var main = new GameObject("Sprite").AddComponent<SpriteRenderer>();
        main.transform.SetParent(root.transform, false);
        main.sprite = sprite;
        main.sortingOrder = SortOrder.Pickup;

        pickup.main = main;
        pickup.glow = glow;

        GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return asset.GetComponent<Pickup>();
    }

    private static GameObject EnsureServicesPrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(ServicesPath);
        if (existing != null) return existing;

        var root = new GameObject("Services");
        var services = root.AddComponent<Services>();
        var audio = root.AddComponent<AudioManager>();

        var sfx = new GameObject("SFX").AddComponent<AudioSource>();
        sfx.transform.SetParent(root.transform, false);
        sfx.playOnAwake = false;

        var music = new GameObject("Music").AddComponent<AudioSource>();
        music.transform.SetParent(root.transform, false);
        music.playOnAwake = false;
        music.loop = true;

        audio.sfxSource = sfx;
        audio.musicSource = music;
        audio.sounds = DefaultSounds();
        audio.music = A("music_loop.wav");
        services.audioManager = audio;

        // Fade overlay for scene changes.
        var faderGO = new GameObject("Fader", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        faderGO.layer = LayerMask.NameToLayer("UI");
        faderGO.transform.SetParent(root.transform, false);
        var canvas = faderGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        Image black = Img(faderGO.transform, "Black", null, Theme.Background, sliced: false);
        black.rectTransform.Fill();
        black.raycastTarget = true;

        var group = faderGO.GetComponent<CanvasGroup>();
        group.alpha = 0f; // invisible in the editor; Services fades it at runtime
        group.blocksRaycasts = false;
        services.fader = group;

        GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, ServicesPath);
        Object.DestroyImmediate(root);
        return asset;
    }

    /// <summary>
    /// Adds the loading screen to the Services prefab's Fader (once; edits to it
    /// are kept): the logo, a bobbing bead snake, "LOADING" and a progress bar.
    /// </summary>
    private static void EnsureLoadingScreen(string prefabPath)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var services = root.GetComponent<Services>();
            Transform fader = services.fader.transform;
            if (fader.Find("Loading") != null) return;

            var scaler = fader.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            RectTransform loading = Rect("Loading", fader);
            Place(loading, Center, Vector2.zero, new Vector2(900, 900));

            Image logo = Img(loading, "Logo", S("UI/logo.png"), Color.white, sliced: false);
            logo.preserveAspect = true;
            Place(logo.rectTransform, Center, new Vector2(0, 230), new Vector2(760, 267));

            // Bead snake: head + body beads that bob in a wave (Services.Update).
            RectTransform snake = Rect("Snake", loading);
            Place(snake, Center, new Vector2(0, -10), new Vector2(520, 120));
            var beads = new List<RectTransform>();
            for (int i = 0; i < 6; i++)
            {
                float size = Mathf.Lerp(70f, 38f, i / 5f);
                Image bead = Img(snake, i == 0 ? "Head" : "Bead " + i,
                    S(i == 0 ? "Snake/snake_head.png" : "UI/ui_circle.png"),
                    Color.Lerp(Theme.Mint, Theme.Hex(0x23A992), i / 5f), sliced: false);
                Place(bead.rectTransform, Center, new Vector2(150 - i * 62, 0), new Vector2(size, size));
                if (i == 0)
                {
                    Image eyes = Img(bead.transform, "Eyes", S("Snake/snake_eyes.png"), Color.white, sliced: false);
                    eyes.rectTransform.Fill();
                }
                beads.Add(bead.rectTransform);
            }
            Image apple = Img(snake, "Apple", S("Food/food_apple.png"), Color.white, sliced: false);
            apple.preserveAspect = true;
            Place(apple.rectTransform, Center, new Vector2(240, 0), new Vector2(64, 64));
            services.loadingBeads = beads.ToArray();

            TMP_Text label = Txt(loading, "Label", "LOADING", 46, Theme.TextDim, true);
            label.characterSpacing = 12f;
            Place(label.rectTransform, Center, new Vector2(0, -130), new Vector2(700, 70));

            Image track = Img(loading, "BarTrack", S("UI/ui_rounded.png"), Theme.Surface, sliced: true);
            Place(track.rectTransform, Center, new Vector2(0, -215), new Vector2(620, 34));
            track.pixelsPerUnitMultiplier = 2.2f;
            Image fill = Img(track.transform, "Fill", S("UI/ui_rounded.png"), Theme.Mint, sliced: false);
            fill.rectTransform.Fill();
            fill.rectTransform.offsetMin = new Vector2(5, 5);
            fill.rectTransform.offsetMax = new Vector2(-5, -5);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            services.loadingBar = fill;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------- Config ----------

    private static GameConfig EnsureConfig(bool reset)
    {
        var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        bool fresh = config == null || reset;

        if (config == null)
        {
            config = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
        }

        if (config.bodyPlain == null) config.bodyPlain = EnsureMaterial("SnakeBody_Plain", T("Snake/body_plain.png"));
        if (config.bodyStripes == null) config.bodyStripes = EnsureMaterial("SnakeBody_Stripes", T("Snake/body_stripes.png"));
        if (config.bodyDots == null) config.bodyDots = EnsureMaterial("SnakeBody_Dots", T("Snake/body_dots.png"));
        if (config.bodyScales == null) config.bodyScales = EnsureMaterial("SnakeBody_Scales", T("Snake/body_scales.png"));

        if (fresh)
        {
            config.skins = DefaultSkins();
            config.foods = DefaultFoods();
            config.powerUps = DefaultPowerUps();
        }

        // Make sure every food / power-up has its sprite and prefab.
        foreach (FoodData f in config.foods)
        {
            if (f.sprite == null) f.sprite = S("Food/food_" + f.id + ".png");
            if (f.prefab == null) f.prefab = EnsurePickupPrefab(f.displayName, f.sprite, f.color);
        }

        foreach (PowerUpData p in config.powerUps)
        {
            string n = p.type.ToString().ToLowerInvariant();
            if (p.sprite == null) p.sprite = S("PowerUps/pu_" + n + ".png");
            if (p.prefab == null) p.prefab = EnsurePickupPrefab("PowerUp " + p.displayName, p.sprite, p.color);
        }

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        return config;
    }

    private static SkinData Skin(string id, string name, int price, int head, int a, int b, BodyPattern p)
    {
        return new SkinData
        {
            id = id, displayName = name, price = price, pattern = p,
            headColor = Theme.Hex(head), bodyStart = Theme.Hex(a), bodyEnd = Theme.Hex(b)
        };
    }

    private static SkinData[] DefaultSkins() => new[]
    {
        Skin("mint", "Mint", 0, 0x4BE3AC, 0x4BE3AC, 0x23A992, BodyPattern.Plain),
        Skin("ocean", "Ocean", 60, 0x4CC9F0, 0x4CC9F0, 0x3A5FE0, BodyPattern.Stripes),
        Skin("sunset", "Sunset", 120, 0xFFA552, 0xFF9F43, 0xFF5D8F, BodyPattern.Stripes),
        Skin("grape", "Grape", 200, 0xB98CFF, 0x9B5DE5, 0x5B3FC4, BodyPattern.Dots),
        Skin("lemon", "Lemon Lime", 300, 0xFFE066, 0xFFD166, 0x8BD450, BodyPattern.Scales),
        Skin("ruby", "Ruby", 450, 0xFF5C7A, 0xFF4D6D, 0xA4133C, BodyPattern.Scales),
        Skin("phantom", "Phantom", 650, 0xEEF1FF, 0xE3E8FF, 0x7D88C2, BodyPattern.Dots),
        Skin("lava", "Lava", 900, 0xFFB703, 0xFB8500, 0xD00000, BodyPattern.Stripes),
        Skin("neon", "Neon", 1200, 0xF72585, 0xF72585, 0x4CC9F0, BodyPattern.Plain),
    };

    private static FoodData[] DefaultFoods() => new[]
    {
        new FoodData { id = "apple", displayName = "Apple", sprite = S("Food/food_apple.png"),
            points = 1, growth = 1, weight = 6f, color = Theme.Coral },
        new FoodData { id = "cherry", displayName = "Cherries", sprite = S("Food/food_cherry.png"),
            points = 2, growth = 1, weight = 2f, color = Theme.Pink },
        new FoodData { id = "berries", displayName = "Grapes", sprite = S("Food/food_berries.png"),
            points = 3, growth = 2, weight = 1f, color = Theme.Purple },
        new FoodData { id = "golden", displayName = "Golden Apple", sprite = S("Food/food_golden.png"),
            points = 5, growth = 1, weight = 1f, bonus = true, lifetime = 6f, color = Theme.Gold },
    };

    private static PowerUpData[] DefaultPowerUps() => new[]
    {
        new PowerUpData { type = PowerUpType.Ghost, displayName = "Ghost", duration = 8f, color = Theme.Cyan,
            description = "Pass through your own body", sprite = S("PowerUps/pu_ghost.png"), icon = S("Icons/icon_ghost.png") },
        new PowerUpData { type = PowerUpType.Slow, displayName = "Slow-Mo", duration = 8f, color = Theme.Purple,
            description = "Slows the snake down", sprite = S("PowerUps/pu_slow.png"), icon = S("Icons/icon_clock.png") },
        new PowerUpData { type = PowerUpType.Magnet, displayName = "Magnet", duration = 10f, color = Theme.Pink,
            description = "Pulls in nearby food", sprite = S("PowerUps/pu_magnet.png"), icon = S("Icons/icon_magnet.png") },
        new PowerUpData { type = PowerUpType.Double, displayName = "Double", duration = 10f, color = Theme.Orange,
            description = "Double points for every bite", sprite = S("PowerUps/pu_double.png"), icon = S("Icons/icon_x2.png") },
    };

    private static SfxClip[] DefaultSounds()
    {
        var list = new List<SfxClip>();
        void Add(Sfx id, string file, float vol = 1f) => list.Add(new SfxClip { id = id, clip = A(file), volume = vol });

        Add(Sfx.Eat, "sfx_eat.wav");
        Add(Sfx.Bonus, "sfx_bonus.wav");
        Add(Sfx.PowerUp, "sfx_powerup.wav");
        Add(Sfx.PowerDown, "sfx_powerdown.wav", 0.8f);
        Add(Sfx.Die, "sfx_die.wav");
        Add(Sfx.Click, "sfx_click.wav", 0.7f);
        Add(Sfx.Tick, "sfx_tick.wav", 0.8f);
        Add(Sfx.Go, "sfx_go.wav");
        Add(Sfx.Coin, "sfx_coin.wav");
        Add(Sfx.NewBest, "sfx_newbest.wav");
        Add(Sfx.Error, "sfx_error.wav", 0.8f);
        return list.ToArray();
    }

    private static void ConfigureProject()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };

        PlayerSettings.productName = GameTitle;

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToPortrait = true;
    }

    // ======================================================== SCENES (shared)

    private static Scene NewScene()
    {
        return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    private static Camera CreateCamera()
    {
        var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        go.tag = "MainCamera";
        go.transform.position = new Vector3(0f, 0f, -10f);

        var cam = go.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Theme.Background;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 50f;
        return cam;
    }

    private static void CreateEventSystem()
    {
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private static RectTransform CreateCanvas(string name, out RectTransform root)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        // Expand: the canvas is never smaller than 1080x1920 in either direction,
        // so nothing designed for that size is squeezed together on tall phones
        // or tablets; the extra space goes between the top and bottom groups.
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        root = (RectTransform)go.transform;
        return SafeArea(root);
    }

    private static RectTransform SafeArea(Transform parent)
    {
        RectTransform safe = Rect("SafeArea", parent);
        Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();
        return safe;
    }

    private static void Save(Scene scene, string path)
    {
        EditorSceneManager.SaveScene(scene, path);
    }

    private static void PlaceServices(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = "Services";
    }

    /// <summary>
    /// A snake made of real objects: Head (sprite) > Eyes (sprite), and Body
    /// line renderers. Previewed lying to the left of its head.
    /// </summary>
    private static SnakeView BuildSnakeObject(string name, Vector3 position, bool withController, GameConfig config)
    {
        var root = withController
            ? new GameObject(name, typeof(SnakeController), typeof(SnakeView))
            : new GameObject(name, typeof(SnakeView));
        root.transform.position = position;
        var view = root.GetComponent<SnakeView>();

        var head = new GameObject("Head").AddComponent<SpriteRenderer>();
        head.transform.SetParent(root.transform, false);
        head.transform.localScale = Vector3.one * view.headSize;
        head.sprite = S("Snake/snake_head.png");
        head.color = config.skins.Length > 0 ? config.skins[0].headColor : Theme.Mint;
        head.sortingOrder = SortOrder.SnakeHead;

        var eyes = new GameObject("Eyes").AddComponent<SpriteRenderer>();
        eyes.transform.SetParent(head.transform, false);
        eyes.sprite = S("Snake/snake_eyes.png");
        eyes.sortingOrder = SortOrder.SnakeEyes;

        var lines = new LineRenderer[3];
        for (int i = 0; i < lines.Length; i++)
        {
            var lr = new GameObject(i == 0 ? "Body" : "Body (Wrap " + i + ")").AddComponent<LineRenderer>();
            lr.transform.SetParent(root.transform, false);
            lr.useWorldSpace = true;
            lr.sharedMaterial = config.bodyPlain;
            lr.textureMode = LineTextureMode.Tile;
            lr.numCapVertices = 8;
            lr.numCornerVertices = 6;
            lr.alignment = LineAlignment.View;
            lr.sortingOrder = SortOrder.SnakeBody;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.widthCurve = AnimationCurve.Linear(0f, view.bodyWidth, 1f, view.bodyWidth * view.tailWidthRatio);

            if (i == 0 && config.skins.Length > 0)
            {
                // Editor preview: the body trailing off to the left.
                lr.positionCount = 2;
                lr.SetPositions(new[] { position, position + Vector3.left * 3f });
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(config.skins[0].bodyStart, 0f), new GradientColorKey(config.skins[0].bodyEnd, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                lr.colorGradient = g;
            }
            else
            {
                lr.positionCount = 0;
                lr.enabled = false;
            }

            lines[i] = lr;
        }

        view.headRenderer = head;
        view.eyesRenderer = eyes;
        view.bodyLines = lines;
        view.eyesAlive = eyes.sprite;
        view.eyesDead = S("Snake/snake_eyes_dead.png");
        return view;
    }

    private static ParticleSystem BuildParticles(Transform parent, string name, Material mat,
        float lifetime, float minSize, float maxSize, bool ring)
    {
        var go = new GameObject(name, typeof(ParticleSystem));
        go.transform.SetParent(parent, false);
        var ps = go.GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, ring ? 0f : Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false; // FxManager emits on demand

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(ring ? 0.8f : 1f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = fade;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, ring
            ? new AnimationCurve(new Keyframe(0f, 0.3f, 0f, 3f), new Keyframe(1f, 1f, 0f, 0f))
            : AnimationCurve.Linear(0f, 1f, 1f, 0f));

        if (!ring)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 4f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;

            ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        }

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingOrder = SortOrder.Effects;
        return ps;
    }

    // ======================================================== MAIN MENU

    private static void BuildMenuScene(GameConfig config, GameObject services)
    {
        Scene scene = NewScene();
        CreateCamera();
        CreateEventSystem();
        PlaceServices(services);

        // Decorative snake behind the UI.
        SnakeView menuSnake = BuildSnakeObject("Menu Snake", new Vector3(1.5f, 0.85f, 0f), false, config);
        var decor = menuSnake.gameObject.AddComponent<MenuSnakeDecor>();
        decor.transform.position = new Vector3(0f, 0.85f, 0f);

        RectTransform safe = CreateCanvas("MenuCanvas", out RectTransform canvasRoot);
        var ui = canvasRoot.gameObject.AddComponent<MenuUI>();

        // ---------- Main panel ----------
        RectTransform main = Rect("MainPanel", safe);
        Stretch(main);
        ui.mainPanel = main.gameObject.AddComponent<UIPanel>();

        // Player avatar (opens the profile) with the coins beside it.
        ui.profileButton = AvatarButton(main, "ProfileButton", config.skins[0], Theme.Surface,
            TopLeft, new Vector2(40, -40), 130, out ui.profileAvatar);
        ui.coinsText = CoinPill(main, TopLeft, new Vector2(190, -50));
        ui.settingsButton = RoundButton(main, "SettingsButton", S("Icons/icon_settings.png"),
            Theme.Surface, Theme.Text, TopRight, new Vector2(-40, -40), 130);
        ui.helpButton = RoundButton(main, "HelpButton", S("Icons/icon_help.png"),
            Theme.Surface, Theme.Text, TopRight, new Vector2(-190, -40), 130);
        ui.dailyButton = RoundButton(main, "DailyButton", S("Icons/icon_gift.png"),
            Theme.Surface, Theme.Yellow, TopRight, new Vector2(-340, -40), 130);
        Image dailyDot = Img(ui.dailyButton.transform, "Dot", S("UI/ui_circle.png"), Theme.Coral, sliced: false);
        Place(dailyDot.rectTransform, TopRight, new Vector2(4, 4), new Vector2(40, 40));
        ui.dailyDot = dailyDot.gameObject;

        Image logo = Img(main, "Logo", S("UI/logo.png"), Color.white, sliced: false);
        logo.preserveAspect = true;
        Place(logo.rectTransform, Top, new Vector2(0, -230), new Vector2(900, 316));
        logo.rectTransform.pivot = Center;
        logo.rectTransform.anchoredPosition = new Vector2(0, -230 - 158);
        AtHeight(logo.rectTransform, 230 + 158);
        ui.logo = logo.rectTransform;

        RectTransform bestRow = Row(main, "BestRow", Top, new Vector2(0, -600), new Vector2(700, 80));
        Image trophy = Img(bestRow, "Trophy", S("Icons/icon_trophy.png"), Theme.Yellow, sliced: false);
        Layout(trophy.gameObject, 64, 64);
        ui.bestText = Txt(bestRow, "BestText", "BEST  0", 52, Theme.Yellow, true);
        AtHeight(bestRow, 640);

        // Free space for the decorative snake, between the BEST row and the mode
        // card. MenuSnakeDecor keeps the snake inside it on every screen shape.
        RectTransform snakeArea = Rect("SnakeArea", main);
        // Anchored as a share of the height so it grows with tall screens.
        snakeArea.anchorMin = new Vector2(0f, 870f / DesignHeight);
        snakeArea.anchorMax = new Vector2(1f, 1f - 655f / DesignHeight);
        snakeArea.offsetMin = new Vector2(70, 0);
        snakeArea.offsetMax = new Vector2(-70, 0);

        // Mode picker
        RectTransform modeCard = Card(main, "ModeCard", Bottom, new Vector2(0, 630), new Vector2(900, 220));
        ui.prevModeButton = RoundButton(modeCard, "PrevMode", S("Icons/icon_chevron.png"),
            Theme.SurfaceLight, Theme.Text, Left, new Vector2(24, 0), 140);
        ui.prevModeButton.transform.GetChild(0).localScale = new Vector3(-1f, 1f, 1f);
        ui.nextModeButton = RoundButton(modeCard, "NextMode", S("Icons/icon_chevron.png"),
            Theme.SurfaceLight, Theme.Text, Right, new Vector2(-24, 0), 140);
        ui.modeNameText = Txt(modeCard, "ModeName", "CLASSIC", 64, Theme.Pink, true);
        Place(ui.modeNameText.rectTransform, Center, new Vector2(0, 32), new Vector2(560, 90));
        ui.modeDescText = Txt(modeCard, "ModeDesc", "Walls are deadly", 40, Theme.TextDim, false);
        Place(ui.modeDescText.rectTransform, Center, new Vector2(0, -44), new Vector2(560, 60));
        AtHeight(modeCard, DesignHeight - 740);

        ui.playButton = PillButton(main, "PlayButton", "PLAY", S("Icons/icon_play.png"),
            Theme.Mint, Theme.Ink, Bottom, new Vector2(0, 380), new Vector2(640, 200), 88);
        AtHeight((RectTransform)ui.playButton.transform, DesignHeight - 480);

        ui.skinsButton = PillButton(main, "SkinsButton", "SKINS", S("Icons/icon_skins.png"),
            Theme.Purple, Theme.Text, Bottom, new Vector2(-90, 170), new Vector2(460, 160), 60);
        ui.quitButton = RoundButton(main, "QuitButton", S("Icons/icon_quit.png"),
            Theme.Surface, Theme.Coral, Bottom, new Vector2(250, 170), 160);
        AtHeight((RectTransform)ui.skinsButton.transform, DesignHeight - 250);
        AtHeight((RectTransform)ui.quitButton.transform, DesignHeight - 250);
        decor.area = snakeArea;

        // ---------- Popups ----------
        var closeButtons = new List<Button>();

        ui.skinsPanel = BuildSkinsScreen(canvasRoot, config, out SkinShopUI shop, closeButtons);
        ui.shop = shop;
        ui.settingsPanel = BuildSettingsPopup(canvasRoot, closeButtons);
        ui.helpPanel = BuildHelpPopup(canvasRoot, config, closeButtons);
        ui.quitPanel = BuildQuitPopup(canvasRoot, out ui.quitYesButton, out ui.quitNoButton);
        ui.profilePanel = BuildProfilePopup(canvasRoot, config, ui, closeButtons);
        ui.dailyPanel = BuildDailyPopup(canvasRoot, closeButtons);

        ui.closeButtons = closeButtons.ToArray();
        ui.decor = decor;

        Save(scene, MenuScenePath);
    }

    private static UIPanel BuildSkinsScreen(RectTransform canvasRoot, GameConfig config, out SkinShopUI shop, List<Button> closeButtons)
    {
        RectTransform screen = Rect("SkinsScreen", canvasRoot);
        Stretch(screen);
        Img(screen, "Background", null, Theme.Background.WithAlpha(0.97f), sliced: false).rectTransform.Fill();
        UIPanel panel = screen.gameObject.AddComponent<UIPanel>();

        RectTransform safe = SafeArea(screen);
        panel.content = safe;

        closeButtons.Add(RoundButton(safe, "BackButton", S("Icons/icon_back.png"),
            Theme.Surface, Theme.Text, TopLeft, new Vector2(40, -40), 130));

        TMP_Text title = Txt(safe, "Title", "SKINS", 80, Theme.Text, true);
        Place(title.rectTransform, Top, new Vector2(0, -50), new Vector2(500, 110));

        shop = safe.gameObject.AddComponent<SkinShopUI>();
        shop.coinsText = CoinPill(safe, TopRight, new Vector2(-40, -40));

        // Scroll view
        RectTransform scrollRT = Rect("Scroll", safe);
        scrollRT.anchorMin = Vector2.zero;
        scrollRT.anchorMax = Vector2.one;
        scrollRT.offsetMin = new Vector2(30, 30);
        scrollRT.offsetMax = new Vector2(-30, -210);
        var scroll = scrollRT.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;

        RectTransform viewport = Rect("Viewport", scrollRT);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        Img(viewport, "HitArea", null, new Color(0, 0, 0, 0), sliced: false).rectTransform.Fill();

        RectTransform content = Rect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(470, 430);
        grid.spacing = new Vector2(36, 36);
        grid.padding = new RectOffset(10, 10, 20, 40);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.childAlignment = TextAnchor.UpperCenter;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;

        shop.content = content;
        foreach (SkinData skin in config.skins)
            BuildSkinCard(content, skin);

        // Saved hidden like the popups, so the scene opens on the main screen
        // (this full-screen panel would otherwise cover it in the editor).
        screen.gameObject.SetActive(false);
        return panel;
    }

    private static SkinCard BuildSkinCard(RectTransform parent, SkinData skin)
    {
        RectTransform rt = Rect("Skin " + skin.displayName, parent);
        rt.sizeDelta = new Vector2(470, 430);
        Image bg = Img(rt, "Background", S("UI/ui_panel.png"), Theme.Surface, sliced: true);
        bg.rectTransform.Fill();
        bg.pixelsPerUnitMultiplier = 1.6f;

        var card = rt.gameObject.AddComponent<SkinCard>();
        card.background = bg;

        RectTransform preview = Rect("Preview", rt);
        Place(preview, Top, new Vector2(0, -40), new Vector2(400, 120));
        card.preview = BuildSkinPreview(preview, skin);
        card.skinId = skin.id;

        Image lockIcon = Img(rt, "Lock", S("Icons/icon_lock.png"), Theme.TextDim, sliced: false);
        Place(lockIcon.rectTransform, TopRight, new Vector2(-22, -22), new Vector2(56, 56));
        card.lockIcon = lockIcon.gameObject;

        card.nameText = Txt(rt, "Name", skin.displayName.ToUpperInvariant(), 46, Theme.Text, true);
        Place(card.nameText.rectTransform, Top, new Vector2(0, -190), new Vector2(440, 70));

        Button action = Btn(rt, "ActionButton", Theme.Mint, Bottom, new Vector2(0, 30), new Vector2(400, 120));
        RectTransform row = Row(action.transform, "Row", Center, Vector2.zero, new Vector2(380, 100));
        Image coin = Img(row, "Coin", S("Icons/icon_coin.png"), Color.white, sliced: false);
        Layout(coin.gameObject, 58, 58);
        card.coinIcon = coin.gameObject;
        card.actionLabel = Txt(row, "Label", skin.price > 0 ? skin.price.ToString() : "EQUIP", 48, Theme.Ink, true);
        card.actionButton = action;

        return card;
    }

    private static SkinPreview BuildSkinPreview(RectTransform rt, SkinData skin)
    {
        const int segments = 6;
        float w = rt.sizeDelta.x, h = rt.sizeDelta.y;
        float step = (w - h) / (segments + 0.5f);

        var preview = rt.gameObject.AddComponent<SkinPreview>();
        var beads = new Image[segments];

        // Tail first so the beads nearer the head draw on top.
        for (int i = segments - 1; i >= 0; i--)
        {
            float t = i / (float)(segments - 1);
            float size = h * Mathf.Lerp(0.66f, 0.36f, t * t);
            Image bead = Img(rt, "Bead " + (i + 1), S("UI/ui_circle.png"), Color.white, sliced: false);
            Place(bead.rectTransform, Center, new Vector2(w * 0.5f - h * 0.65f - step * (i + 0.6f), 0f), new Vector2(size, size));
            beads[i] = bead;
        }

        Vector2 headPos = new Vector2(w * 0.5f - h * 0.5f, 0f);
        preview.head = Img(rt, "Head", S("Snake/snake_head.png"), Color.white, sliced: false);
        Place(preview.head.rectTransform, Center, headPos, new Vector2(h * 0.9f, h * 0.9f));
        preview.eyes = Img(rt, "Eyes", S("Snake/snake_eyes.png"), Color.white, sliced: false);
        Place(preview.eyes.rectTransform, Center, headPos, new Vector2(h * 0.9f, h * 0.9f));

        preview.beads = beads;
        preview.Show(skin, skin.price > 0);
        return preview;
    }

    private static UIPanel BuildSettingsPopup(RectTransform canvasRoot, List<Button> closeButtons)
    {
        UIPanel panel = Popup(canvasRoot, "SettingsPopup", new Vector2(900, 1100), out RectTransform card);
        Title(card, "SETTINGS");
        closeButtons.Add(CloseButton(card));

        var settings = card.gameObject.AddComponent<SettingsUI>();

        float y = -210f;
        const float step = 150f;

        settings.soundSwitch = Switch(SettingRow(card, "Sound", y), "SoundSwitch"); y -= step;
        settings.musicSwitch = Switch(SettingRow(card, "Music", y), "MusicSwitch"); y -= step;
        settings.vibrationSwitch = Switch(SettingRow(card, "Vibration", y), "VibrationSwitch"); y -= step;
        settings.controls = Segmented(SettingRow(card, "Controls", y), "Controls", 420, "SWIPE", "D-PAD"); y -= step;
        settings.sensitivity = Segmented(SettingRow(card, "Swipe Feel", y), "Sensitivity", 460, "LOW", "MED", "HIGH");

        TMP_Text footer = Txt(card, "Version", "NOODLE NIGHT  v" + Application.version, 34, Theme.TextDim, false);
        Place(footer.rectTransform, Bottom, new Vector2(0, 50), new Vector2(800, 50));
        return panel;
    }

    private static RectTransform SettingRow(RectTransform card, string label, float y)
    {
        RectTransform row = Rect(label + "Row", card);
        Place(row, Top, new Vector2(0, y), new Vector2(800, 120));

        TMP_Text t = Txt(row, "Label", label, 50, Theme.Text, true);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        Place(t.rectTransform, Left, Vector2.zero, new Vector2(360, 100));
        return row;
    }

    private static SwitchToggle Switch(RectTransform row, string name)
    {
        Button b = Btn(row, name, Theme.SurfaceLight, Right, Vector2.zero, new Vector2(190, 100));
        b.image.pixelsPerUnitMultiplier = 0.74f; // fully round ends
        b.transition = Selectable.Transition.None;

        Image knob = Img(b.transform, "Knob", S("UI/ui_circle.png"), Color.white, sliced: false);
        Place(knob.rectTransform, Center, Vector2.zero, new Vector2(80, 80));

        var sw = b.gameObject.AddComponent<SwitchToggle>();
        sw.track = b.image;
        sw.knob = knob.rectTransform;
        return sw;
    }

    private static SegmentedControl Segmented(RectTransform row, string name, float width, params string[] labels)
    {
        RectTransform rt = Rect(name, row);
        Place(rt, Right, Vector2.zero, new Vector2(width, 100));

        var seg = rt.gameObject.AddComponent<SegmentedControl>();
        var buttons = new Button[labels.Length];
        float w = (width - 10f * (labels.Length - 1)) / labels.Length;

        for (int i = 0; i < labels.Length; i++)
        {
            Button b = Btn(rt, labels[i], Theme.SurfaceLight, Left, new Vector2(i * (w + 10f), 0), new Vector2(w, 100));
            b.transition = Selectable.Transition.None;
            TMP_Text t = Txt(b.transform, "Label", labels[i], 38, Theme.Text, true);
            t.rectTransform.Fill();
            buttons[i] = b;
        }

        seg.options = buttons;
        return seg;
    }

    private static UIPanel BuildHelpPopup(RectTransform canvasRoot, GameConfig config, List<Button> closeButtons)
    {
        UIPanel panel = Popup(canvasRoot, "HelpPopup", new Vector2(940, 1600), out RectTransform card);
        Title(card, "HOW TO PLAY");
        closeButtons.Add(CloseButton(card));

        float y = -170f;

        Header(card, "CONTROLS", ref y);
        HelpRow(card, S("Icons/icon_swipe.png"), Theme.Text, "Swipe to turn",
            "Prefer buttons? Turn on the D-pad in Settings", ref y);

        Header(card, "FOOD", ref y);
        foreach (FoodData f in config.foods)
        {
            string desc = f.bonus
                ? "+" + f.points + " points, but it vanishes fast!"
                : "+" + f.points + (f.points == 1 ? " point" : " points") +
                  (f.growth > 1 ? ", grows you by " + f.growth : "");
            HelpRow(card, f.sprite, Color.white, f.displayName, desc, ref y);
        }

        Header(card, "POWER-UPS", ref y);
        foreach (PowerUpData p in config.powerUps)
            HelpRow(card, p.sprite, Color.white, p.displayName, p.description, ref y);

        Button ok = PillButton(card, "GotItButton", "GOT IT", S("Icons/icon_check.png"),
            Theme.Mint, Theme.Ink, Bottom, new Vector2(0, 40), new Vector2(520, 140), 56);
        closeButtons.Add(ok);
        return panel;
    }

    private static void Header(RectTransform card, string text, ref float y)
    {
        TMP_Text t = Txt(card, text + "Header", text, 38, Theme.TextDim, true);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.characterSpacing = 8f;
        Place(t.rectTransform, Top, new Vector2(0, y), new Vector2(820, 56));
        y -= 66f;
    }

    private static void HelpRow(RectTransform card, Sprite icon, Color iconColor, string title, string desc, ref float y)
    {
        RectTransform row = Rect(title + "Row", card);
        Place(row, Top, new Vector2(0, y), new Vector2(820, 100));

        Image img = Img(row, "Icon", icon, iconColor, sliced: false);
        img.preserveAspect = true;
        Place(img.rectTransform, Left, Vector2.zero, new Vector2(88, 88));

        TMP_Text t = Txt(row, "Title", title, 42, Theme.Text, true);
        t.alignment = TextAlignmentOptions.BottomLeft;
        Place(t.rectTransform, Left, new Vector2(115, 26), new Vector2(700, 50));

        TMP_Text d = Txt(row, "Desc", desc, 32, Theme.TextDim, false);
        d.alignment = TextAlignmentOptions.TopLeft;
        Place(d.rectTransform, Left, new Vector2(115, -30), new Vector2(700, 46));

        y -= 112f;
    }

    private static UIPanel BuildQuitPopup(RectTransform canvasRoot, out Button yes, out Button no)
    {
        UIPanel panel = Popup(canvasRoot, "QuitPopup", new Vector2(820, 520), out RectTransform card);
        Title(card, "QUIT GAME?");

        TMP_Text sub = Txt(card, "Sub", "Your progress is saved.", 42, Theme.TextDim, false);
        Place(sub.rectTransform, Top, new Vector2(0, -170), new Vector2(740, 60));

        no = PillButton(card, "NoButton", "STAY", null, Theme.SurfaceLight, Theme.Text,
            Bottom, new Vector2(-185, 50), new Vector2(330, 140), 52);
        yes = PillButton(card, "YesButton", "QUIT", null, Theme.Coral, Theme.Ink,
            Bottom, new Vector2(185, 50), new Vector2(330, 140), 52);
        return panel;
    }

    /// <summary>
    /// Daily reward: days 1-6 in a 3x2 grid, a wide day-7 tile, and a claim button.
    /// Colours and texts are set at runtime by <see cref="DailyRewardUI"/>.
    /// </summary>
    private static UIPanel BuildDailyPopup(RectTransform canvasRoot, List<Button> closeButtons)
    {
        UIPanel panel = Popup(canvasRoot, "DailyPopup", new Vector2(940, 1300), out RectTransform card);
        Title(card, "DAILY REWARD");
        closeButtons.Add(CloseButton(card));
        var ui = panel.gameObject.AddComponent<DailyRewardUI>();

        ui.subtitleText = Txt(card, "Subtitle", "Come back every day for bigger rewards!", 38, Theme.TextDim, false);
        Place(ui.subtitleText.rectTransform, Top, new Vector2(0, -165), new Vector2(840, 60));

        const float tile = 250f, gap = 30f, top = -260f;
        var tiles = new List<DailyRewardUI.DayTile>();
        for (int i = 0; i < DailyReward.Days - 1; i++)
        {
            int col = i % 3, row = i / 3;
            var pos = new Vector2((col - 1) * (tile + gap), top - row * (tile + gap) - tile * 0.5f);
            tiles.Add(DayTile(card, i, pos, new Vector2(tile, tile), false));
        }
        float y7 = top - 2 * (tile + gap) - 100f;
        tiles.Add(DayTile(card, DailyReward.Days - 1, new Vector2(0, y7), new Vector2(3 * tile + 2 * gap, 200), true));
        ui.tiles = tiles.ToArray();

        ui.claimButton = PillButton(card, "ClaimButton", "CLAIM", S("Icons/icon_coin.png"),
            Theme.Mint, Theme.Ink, Bottom, new Vector2(0, 50), new Vector2(640, 150), 60);
        ui.claimButton.transform.Find("Row/Icon").GetComponent<Image>().color = Color.white;
        ui.claimText = ui.claimButton.transform.Find("Row/Label").GetComponent<TMP_Text>();
        return panel;
    }

    private static DailyRewardUI.DayTile DayTile(RectTransform card, int index, Vector2 pos, Vector2 size, bool wide)
    {
        RectTransform rt = Rect("Day " + (index + 1), card);
        Place(rt, Top, Vector2.zero, size);
        rt.pivot = Center;
        rt.anchoredPosition = pos;

        var t = new DailyRewardUI.DayTile { root = rt };
        t.background = Img(rt, "Background", S("UI/ui_panel.png"), Theme.SurfaceLight, sliced: true);
        t.background.rectTransform.Fill();
        t.background.pixelsPerUnitMultiplier = 1.6f;

        float coin = wide ? 110f : 90f;
        t.dayText = Txt(rt, "Day", "DAY " + (index + 1), wide ? 52 : 40, Theme.Text, true);
        t.amountText = Txt(rt, "Amount", DailyReward.Coins[index].ToString(), wide ? 64 : 48, Theme.Yellow, true);
        Image icon = Img(rt, "Coin", S("Icons/icon_coin.png"), Color.white, sliced: false);

        if (wide)
        {
            // Big final day: label on the left, coin and amount on the right.
            Place(t.dayText.rectTransform, Left, new Vector2(50, 0), new Vector2(300, 80));
            t.dayText.alignment = TextAlignmentOptions.MidlineLeft;
            Place(icon.rectTransform, Right, new Vector2(-260, 0), new Vector2(coin, coin));
            Place(t.amountText.rectTransform, Right, new Vector2(-50, 0), new Vector2(200, 90));
            t.amountText.alignment = TextAlignmentOptions.MidlineRight;
        }
        else
        {
            Place(t.dayText.rectTransform, Top, new Vector2(0, -18), new Vector2(size.x, 56));
            Place(icon.rectTransform, Center, new Vector2(0, 4), new Vector2(coin, coin));
            Place(t.amountText.rectTransform, Bottom, new Vector2(0, 14), new Vector2(size.x, 64));
        }

        // Collected: a mint badge with a tick over the corner.
        Image check = Img(rt, "Check", S("UI/ui_circle.png"), Theme.Mint, sliced: false);
        Place(check.rectTransform, TopRight, new Vector2(10, 10), new Vector2(76, 76));
        Image tick = Img(check.transform, "Tick", S("Icons/icon_check.png"), Theme.Ink, sliced: false);
        Place(tick.rectTransform, Center, Vector2.zero, new Vector2(48, 48));
        t.check = check.gameObject;
        check.gameObject.SetActive(false);
        return t;
    }

    /// <summary>
    /// Profile: big avatar, Google Play name and sign-in, and a grid of avatars
    /// (the Google profile picture, then one snake head per skin).
    /// </summary>
    private static UIPanel BuildProfilePopup(RectTransform canvasRoot, GameConfig config, MenuUI ui, List<Button> closeButtons)
    {
        UIPanel panel = Popup(canvasRoot, "ProfilePopup", new Vector2(940, 1340), out RectTransform card);
        Title(card, "PROFILE");
        closeButtons.Add(CloseButton(card));

        RectTransform big = Rect("BigAvatar", card);
        Place(big, Top, new Vector2(0, -180), new Vector2(260, 260));
        Img(big, "Background", S("UI/ui_circle.png"), Theme.SurfaceLight, sliced: false).rectTransform.Fill();
        ui.profileBigAvatar = BuildAvatar(big, 220, config.skins[0]);

        ui.profileNameText = Txt(card, "Name", "GUEST", 64, Theme.Text, true);
        ui.profileNameText.overflowMode = TextOverflowModes.Ellipsis;
        Place(ui.profileNameText.rectTransform, Top, new Vector2(0, -460), new Vector2(820, 90));

        ui.profileStatusText = Txt(card, "Status", "Playing as guest.\nProgress is saved on this phone.",
            36, Theme.TextDim, false);
        Place(ui.profileStatusText.rectTransform, Top, new Vector2(0, -560), new Vector2(820, 100));

        ui.signInButton = PillButton(card, "SignInButton", "GOOGLE PLAY SIGN IN", S("Icons/icon_play.png"),
            Theme.Mint, Theme.Ink, Top, new Vector2(0, -690), new Vector2(760, 130), 44);

        float y = -860f;
        Header(card, "CHOOSE AVATAR", ref y);

        const float tile = 150f;
        RectTransform grid = Rect("AvatarGrid", card);
        Place(grid, Top, new Vector2(0, y - 10), new Vector2(850, tile * 2 + 24));
        var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(tile, tile);
        layout.spacing = new Vector2(24, 24);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 5;
        layout.childAlignment = TextAnchor.UpperCenter;

        var buttons = new List<Button>();
        var ids = new List<string>();

        buttons.Add(AvatarTile(grid, "Google Photo", config.skins[0], tile));
        ids.Add(SaveData.GoogleAvatar);
        foreach (SkinData skin in config.skins)
        {
            buttons.Add(AvatarTile(grid, "Avatar " + skin.displayName, skin, tile));
            ids.Add(skin.id);
        }

        ui.avatarButtons = buttons.ToArray();
        ui.avatarIds = ids.ToArray();
        return panel;
    }

    /// <summary>A round avatar button showing a skin's snake head (or a profile picture).</summary>
    private static Button AvatarButton(Transform parent, string name, SkinData skin, Color color,
        Vector2 anchor, Vector2 pos, float size, out SkinPreview preview)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, new Vector2(size, size));

        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = S("UI/ui_circle.png");
        img.color = color;

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        rt.gameObject.AddComponent<ButtonFeedback>();

        preview = BuildAvatar(rt, size * 0.86f, skin);
        return b;
    }

    /// <summary>
    /// Avatar tile (the button): a mint "Selected" ring behind a round face,
    /// and a "Lock" badge. MenuUI finds both by name.
    /// </summary>
    private static Button AvatarTile(RectTransform grid, string name, SkinData skin, float size)
    {
        RectTransform rt = Rect(name, grid);
        rt.sizeDelta = new Vector2(size, size);

        Image ring = Img(rt, "Selected", S("UI/ui_circle.png"), Theme.Mint, sliced: false);
        ring.rectTransform.Fill();
        ring.gameObject.SetActive(false);

        Image face = Img(rt, "Face", S("UI/ui_circle.png"), Theme.SurfaceLight, sliced: false);
        Place(face.rectTransform, Center, Vector2.zero, new Vector2(size - 18, size - 18));
        face.raycastTarget = true;
        BuildAvatar(face.rectTransform, (size - 18) * 0.86f, skin);

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        rt.gameObject.AddComponent<ButtonFeedback>();

        Image lockIcon = Img(rt, "Lock", S("Icons/icon_lock.png"), Theme.TextDim, sliced: false);
        Place(lockIcon.rectTransform, new Vector2(1f, 0f), new Vector2(-4, 4), new Vector2(48, 48));
        lockIcon.gameObject.SetActive(skin.price > 0);
        return b;
    }

    /// <summary>
    /// A snake head (SkinPreview with no beads) plus a hidden round profile
    /// picture that SkinPreview.ShowPhoto swaps in.
    /// </summary>
    private static SkinPreview BuildAvatar(RectTransform parent, float size, SkinData skin)
    {
        RectTransform rt = Rect("Avatar", parent);
        Place(rt, Center, Vector2.zero, new Vector2(size, size));
        var preview = rt.gameObject.AddComponent<SkinPreview>();

        preview.head = Img(rt, "Head", S("Snake/snake_head.png"), Color.white, sliced: false);
        Place(preview.head.rectTransform, Center, Vector2.zero, new Vector2(size * 0.8f, size * 0.8f));
        preview.eyes = Img(rt, "Eyes", S("Snake/snake_eyes.png"), Color.white, sliced: false);
        Place(preview.eyes.rectTransform, Center, Vector2.zero, new Vector2(size * 0.8f, size * 0.8f));

        Image mask = Img(rt, "PhotoMask", S("UI/ui_circle.png"), Color.white, sliced: false);
        mask.rectTransform.Fill();
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        RectTransform photo = Rect("Photo", mask.transform);
        Stretch(photo);
        preview.photo = photo.gameObject.AddComponent<RawImage>();
        preview.photo.raycastTarget = false;
        mask.gameObject.SetActive(false);

        preview.Show(skin);
        return preview;
    }

    // ======================================================== GAME

    private static void BuildGameScene(GameConfig config, GameObject services)
    {
        Scene scene = NewScene();
        Camera cam = CreateCamera();
        cam.orthographicSize = 14f; // shows the whole board in the editor; resized to fit at runtime
        cam.gameObject.AddComponent<CameraShake>();
        CreateEventSystem();
        PlaceServices(services);

        // ---------- Board ----------
        var board = new GameObject("Board").AddComponent<Board>();
        Vector2 previewSize = new Vector2(board.columns, 22);

        var tiles = new GameObject("Tiles").AddComponent<SpriteRenderer>();
        tiles.transform.SetParent(board.transform, false);
        tiles.sprite = S("Board/board_checker.png");
        tiles.drawMode = SpriteDrawMode.Tiled;
        tiles.size = previewSize;
        tiles.sortingOrder = SortOrder.BoardTiles;

        var frame = new GameObject("Frame").AddComponent<SpriteRenderer>();
        frame.transform.SetParent(board.transform, false);
        frame.sprite = S("Board/board_frame.png");
        frame.drawMode = SpriteDrawMode.Sliced;
        frame.size = previewSize + Vector2.one * board.frameThickness * 2f;
        frame.color = board.classicFrame;
        frame.sortingOrder = SortOrder.BoardFrame;

        var glow = new GameObject("Glow").AddComponent<SpriteRenderer>();
        glow.transform.SetParent(board.transform, false);
        glow.sprite = S("FX/fx_glow.png");
        glow.transform.localScale = new Vector3(previewSize.x * 1.6f, previewSize.y * 1.25f, 1f);
        glow.color = board.classicFrame.WithAlpha(0.16f);
        glow.sortingOrder = SortOrder.BoardShadow;

        board.tiles = tiles;
        board.frame = frame;
        board.glow = glow;

        // ---------- Snake ----------
        SnakeView snakeView = BuildSnakeObject("Snake", new Vector3(0.5f, 0.5f, 0f), true, config);

        // ---------- Systems ----------
        var systems = new GameObject("Game Systems", typeof(PickupManager), typeof(SwipeInput));
        var gm = systems.AddComponent<GameManager>();
        gm.snake = snakeView.GetComponent<SnakeController>();
        gm.snakeView = snakeView;
        gm.pickups = systems.GetComponent<PickupManager>();

        var pickupContainer = new GameObject("Pickups").transform;
        pickupContainer.SetParent(systems.transform, false);
        gm.pickups.container = pickupContainer;

        // ---------- Effects ----------
        var fx = new GameObject("FX").AddComponent<FxManager>();
        fx.dots = BuildParticles(fx.transform, "Dots", EnsureMaterial("FX_Dot", T("FX/fx_dot.png")), 0.55f, 0.15f, 0.28f, false);
        fx.sparks = BuildParticles(fx.transform, "Sparks", EnsureMaterial("FX_Spark", T("FX/fx_spark.png")), 0.5f, 0.3f, 0.45f, false);
        fx.rings = BuildParticles(fx.transform, "Rings", EnsureMaterial("FX_Ring", T("FX/fx_ring.png")), 0.4f, 2f, 2f, true);

        var floatText = new GameObject("FloatingText").AddComponent<TextMeshPro>();
        floatText.transform.SetParent(fx.transform, false);
        floatText.text = "+1";
        floatText.fontSize = 5f;
        floatText.alignment = TextAlignmentOptions.Center;
        floatText.fontStyle = FontStyles.Bold;
        floatText.textWrappingMode = TextWrappingModes.NoWrap;
        floatText.rectTransform.sizeDelta = new Vector2(6f, 1.5f);
        floatText.sortingOrder = SortOrder.FloatingText;
        floatText.outlineWidth = 0.2f;
        floatText.outlineColor = new Color32(16, 20, 38, 255);
        floatText.gameObject.SetActive(false);
        fx.floatingTextTemplate = floatText;

        RectTransform safe = CreateCanvas("GameCanvas", out RectTransform canvasRoot);
        var ui = canvasRoot.gameObject.AddComponent<GameUI>();
        // The board keeps exactly the HUD's and controls' space free (canvas units).
        board.hudScaler = canvasRoot.GetComponent<CanvasScaler>();

        // ---------- HUD ----------
        RectTransform hud = Rect("HUD", safe);
        Stretch(hud);

        ui.scoreText = Txt(hud, "Score", "0", 116, Theme.Text, true);
        ui.scoreText.alignment = TextAlignmentOptions.MidlineLeft;
        Place(ui.scoreText.rectTransform, TopLeft, new Vector2(50, -20), new Vector2(400, 130));
        ui.scoreText.rectTransform.pivot = new Vector2(0.1f, 0.5f);
        ui.scoreText.rectTransform.anchoredPosition = new Vector2(90, -85);

        ui.bestText = Txt(hud, "Best", "BEST 0", 38, Theme.TextDim, true);
        ui.bestText.alignment = TextAlignmentOptions.MidlineLeft;
        Place(ui.bestText.rectTransform, TopLeft, new Vector2(54, -152), new Vector2(400, 50));

        ui.modeText = Txt(hud, "Mode", "CLASSIC", 34, Theme.Pink, true);
        ui.modeText.characterSpacing = 6f;
        Place(ui.modeText.rectTransform, Top, new Vector2(0, -34), new Vector2(400, 50));

        RectTransform puRow = Row(hud, "PowerUps", Top, new Vector2(0, -96), new Vector2(520, 104));
        puRow.GetComponent<HorizontalLayoutGroup>().spacing = 18f;
        ui.powerUpRow = puRow;
        foreach (PowerUpData p in config.powerUps)
            BuildPowerUpIndicator(puRow, p);

        ui.pauseButton = RoundButton(hud, "PauseButton", S("Icons/icon_pause.png"),
            Theme.Surface, Theme.Text, TopRight, new Vector2(-40, -36), 130);

        // ---------- Countdown ----------
        ui.countdownText = Txt(safe, "Countdown", "3", 300, Theme.Text, true);
        Place(ui.countdownText.rectTransform, Center, new Vector2(0, 80), new Vector2(700, 380));
        ui.countdownText.outlineWidth = 0.15f;
        ui.countdownText.outlineColor = Theme.Ink;

        RectTransform hint = Row(safe, "Hint", Center, new Vector2(0, -170), new Vector2(900, 90));
        Image swipe = Img(hint, "Icon", S("Icons/icon_swipe.png"), Theme.Yellow, sliced: false);
        Layout(swipe.gameObject, 80, 80);
        ui.hintText = Txt(hint, "Text", "SWIPE ANYWHERE TO TURN", 46, Theme.Yellow, true);
        ui.hint = hint.gameObject;

        // ---------- D-pad ----------
        RectTransform dpad = Rect("DPad", safe);
        Place(dpad, Bottom, new Vector2(0, 26), new Vector2(500, 500));
        DPadArrow(dpad, "Up", Vector2Int.up, new Vector2(0, 165), 0f);
        DPadArrow(dpad, "Down", Vector2Int.down, new Vector2(0, -165), 180f);
        DPadArrow(dpad, "Left", Vector2Int.left, new Vector2(-165, 0), 90f);
        DPadArrow(dpad, "Right", Vector2Int.right, new Vector2(165, 0), -90f);
        ui.dpad = dpad.gameObject;

        // ---------- Pause ----------
        ui.pausePanel = Popup(canvasRoot, "PausePopup", new Vector2(820, 980), out RectTransform pauseCard);
        Title(pauseCard, "PAUSED");
        ui.resumeButton = PillButton(pauseCard, "ResumeButton", "RESUME", S("Icons/icon_play.png"),
            Theme.Mint, Theme.Ink, Top, new Vector2(0, -200), new Vector2(600, 170), 70);
        ui.pauseRestartButton = PillButton(pauseCard, "RestartButton", "RESTART", S("Icons/icon_restart.png"),
            Theme.SurfaceLight, Theme.Text, Top, new Vector2(-155, -410), new Vector2(290, 140), 44);
        ui.pauseHomeButton = PillButton(pauseCard, "HomeButton", "MENU", S("Icons/icon_home.png"),
            Theme.SurfaceLight, Theme.Text, Top, new Vector2(155, -410), new Vector2(290, 140), 44);

        SettingToggle(pauseCard, SettingIconToggle.Setting.Sound, S("Icons/icon_sound_on.png"),
            S("Icons/icon_sound_off.png"), new Vector2(-170, 70));
        SettingToggle(pauseCard, SettingIconToggle.Setting.Music, S("Icons/icon_music.png"),
            null, new Vector2(0, 70));
        SettingToggle(pauseCard, SettingIconToggle.Setting.Vibration, S("Icons/icon_vibrate.png"),
            null, new Vector2(170, 70));

        // ---------- Game over ----------
        ui.gameOverPanel = Popup(canvasRoot, "GameOverPopup", new Vector2(900, 1180), out RectTransform over);
        ui.resultTitle = Title(over, "GAME OVER");
        ui.resultTitle.color = Theme.Coral;

        TMP_Text scoreLabel = Txt(over, "ScoreLabel", "SCORE", 40, Theme.TextDim, true);
        scoreLabel.characterSpacing = 8f;
        Place(scoreLabel.rectTransform, Top, new Vector2(0, -190), new Vector2(600, 60));

        ui.finalScoreText = Txt(over, "FinalScore", "0", 170, Theme.Text, true);
        Place(ui.finalScoreText.rectTransform, Top, new Vector2(0, -250), new Vector2(700, 190));

        Button badgeBg = Btn(over, "NewBestBadge", Theme.Yellow, Top, new Vector2(0, -455), new Vector2(380, 84));
        badgeBg.interactable = false;
        Object.DestroyImmediate(badgeBg.GetComponent<ButtonFeedback>());
        RectTransform badgeRow = Row(badgeBg.transform, "Row", Center, Vector2.zero, new Vector2(360, 80));
        Image star = Img(badgeRow, "Star", S("Icons/icon_star.png"), Theme.Ink, sliced: false);
        Layout(star.gameObject, 50, 50);
        Txt(badgeRow, "Label", "NEW BEST!", 44, Theme.Ink, true);
        ui.newBestBadge = badgeBg.gameObject;

        ui.finalBestText = Txt(over, "FinalBest", "BEST  0", 44, Theme.TextDim, true);
        Place(ui.finalBestText.rectTransform, Top, new Vector2(0, -560), new Vector2(600, 60));

        RectTransform coinRow = Row(over, "CoinsRow", Top, new Vector2(0, -650), new Vector2(600, 90));
        Image coin = Img(coinRow, "Coin", S("Icons/icon_coin.png"), Color.white, sliced: false);
        Layout(coin.gameObject, 76, 76);
        ui.coinsEarnedText = Txt(coinRow, "CoinsEarned", "+0", 64, Theme.Yellow, true);

        ui.againButton = PillButton(over, "AgainButton", "PLAY AGAIN", S("Icons/icon_restart.png"),
            Theme.Mint, Theme.Ink, Bottom, new Vector2(0, 200), new Vector2(640, 170), 64);
        ui.overHomeButton = PillButton(over, "MenuButton", "MENU", S("Icons/icon_home.png"),
            Theme.SurfaceLight, Theme.Text, Bottom, new Vector2(0, 50), new Vector2(640, 120), 48);

        Save(scene, GameScenePath);
    }

    private static PowerUpIndicator BuildPowerUpIndicator(RectTransform parent, PowerUpData data)
    {
        RectTransform rt = Rect("PowerUp " + data.displayName, parent);
        Layout(rt.gameObject, 104, 104);

        Image bg = Img(rt, "Background", S("UI/ui_circle.png"), Theme.Surface, sliced: false);
        bg.rectTransform.Fill();

        Image ring = Img(rt, "Ring", S("FX/fx_ring.png"), data.color, sliced: false);
        ring.rectTransform.Fill();
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillClockwise = false;

        Image icon = Img(rt, "Icon", data.sprite, Color.white, sliced: false);
        Place(icon.rectTransform, Center, Vector2.zero, new Vector2(76, 76));

        var ind = rt.gameObject.AddComponent<PowerUpIndicator>();
        ind.type = data.type;
        ind.ring = ring;
        ind.icon = icon;
        return ind;
    }

    private static void DPadArrow(RectTransform parent, string name, Vector2Int dir, Vector2 pos, float angle)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, Center, pos, new Vector2(170, 170));

        Image bg = Img(rt, "Background", S("UI/ui_rounded.png"), Theme.Surface.WithAlpha(0.92f), sliced: true);
        bg.rectTransform.Fill();
        bg.raycastTarget = true;

        Image arrow = Img(rt, "Arrow", S("Icons/icon_arrow.png"), Theme.Text, sliced: false);
        Place(arrow.rectTransform, Center, Vector2.zero, new Vector2(90, 90));
        arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

        var b = rt.gameObject.AddComponent<DPadButton>();
        b.direction = dir;
        b.background = bg;
    }

    private static void SettingToggle(RectTransform card, SettingIconToggle.Setting setting,
        Sprite on, Sprite off, Vector2 pos)
    {
        Button b = RoundButton(card, setting + "Toggle", on, Theme.SurfaceLight, Theme.Text, Bottom, pos, 130);
        var t = b.gameObject.AddComponent<SettingIconToggle>();
        t.setting = setting;
        t.icon = b.transform.GetChild(0).GetComponent<Image>();
        t.onSprite = on;
        t.offSprite = off;
        t.background = b.image;
    }

    // ======================================================== UI HELPERS

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static void Fill(this RectTransform rt) => Stretch(rt);

    private const float DesignHeight = 1920f;

    /// <summary>
    /// Re-anchors an element so its centre sits at the same share of the screen
    /// height as it does on the 1080x1920 design (<paramref name="fromTop"/> is
    /// the centre's distance from the top there). On taller screens the menu
    /// then spreads out evenly instead of leaving one big empty gap.
    /// The x anchor and position are kept.
    /// </summary>
    private static void AtHeight(RectTransform rt, float fromTop)
    {
        float y = 1f - fromTop / DesignHeight;
        float x = rt.anchorMin.x;
        float px = rt.anchoredPosition.x;
        rt.anchorMin = rt.anchorMax = new Vector2(x, y);
        rt.pivot = new Vector2(rt.pivot.x, 0.5f);
        rt.anchoredPosition = new Vector2(px, 0f);
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static void Layout(GameObject go, float w, float h)
    {
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = w;
        le.preferredHeight = le.minHeight = h;
        // Rows only drive width, so set the height too; otherwise the icon keeps
        // the default 100-unit height and is squashed into a tall oval.
        ((RectTransform)go.transform).sizeDelta = new Vector2(w, h);
        if (go.TryGetComponent(out Image img)) img.preserveAspect = true;
    }

    private static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced)
    {
        RectTransform rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sliced && sprite != null) img.type = Image.Type.Sliced;
        return img;
    }

    private static TMP_Text Txt(Transform parent, string name, string text, float size, Color color, bool bold)
    {
        RectTransform rt = Rect(name, parent);
        rt.sizeDelta = new Vector2(800, size * 1.3f);

        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    /// <summary>A centred horizontal row that sizes its children (icon + text).</summary>
    private static RectTransform Row(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, size);

        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 16f;
        h.childControlWidth = true;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return rt;
    }

    private static Button Btn(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, size);

        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = S("UI/ui_rounded.png");
        img.type = Image.Type.Sliced;
        img.color = color;

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.disabledColor = Color.white;
        b.colors = cb;

        rt.gameObject.AddComponent<ButtonFeedback>();
        return b;
    }

    private static Button PillButton(Transform parent, string name, string label, Sprite icon,
        Color color, Color textColor, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
    {
        Button b = Btn(parent, name, color, anchor, pos, size);
        b.image.pixelsPerUnitMultiplier = Mathf.Max(0.3f, 72f / size.y); // rounder for small buttons

        RectTransform row = Row(b.transform, "Row", Center, Vector2.zero, size);
        row.GetComponent<HorizontalLayoutGroup>().spacing = fontSize * 0.3f;

        if (icon != null)
        {
            Image i = Img(row, "Icon", icon, textColor, sliced: false);
            Layout(i.gameObject, fontSize * 0.9f, fontSize * 0.9f);
        }

        Txt(row, "Label", label, fontSize, textColor, true);
        return b;
    }

    private static Button RoundButton(Transform parent, string name, Sprite icon, Color color, Color iconColor,
        Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, new Vector2(size, size));

        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = S("UI/ui_circle.png");
        img.color = color;

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        rt.gameObject.AddComponent<ButtonFeedback>();

        Image i = Img(rt, "Icon", icon, iconColor, sliced: false);
        Place(i.rectTransform, Center, Vector2.zero, new Vector2(size * 0.55f, size * 0.55f));
        return b;
    }

    private static TMP_Text CoinPill(Transform parent, Vector2 anchor, Vector2 pos)
    {
        Button pill = Btn(parent, "CoinPill", Theme.Surface, anchor, pos, new Vector2(290, 110));
        pill.interactable = false;
        Object.DestroyImmediate(pill.GetComponent<ButtonFeedback>());
        pill.image.pixelsPerUnitMultiplier = 0.65f;

        Image coin = Img(pill.transform, "Coin", S("Icons/icon_coin.png"), Color.white, sliced: false);
        Place(coin.rectTransform, Left, new Vector2(14, 0), new Vector2(82, 82));

        TMP_Text t = Txt(pill.transform, "Coins", "0", 52, Theme.Yellow, true);
        t.alignment = TextAlignmentOptions.MidlineRight;
        Place(t.rectTransform, Right, new Vector2(-30, 0), new Vector2(170, 90));
        return t;
    }

    private static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Rect(name, parent);
        Place(rt, anchor, pos, size);

        Image shadow = Img(rt, "Shadow", S("UI/ui_shadow.png"), new Color(0, 0, 0, 0.55f), sliced: true);
        shadow.rectTransform.anchorMin = Vector2.zero;
        shadow.rectTransform.anchorMax = Vector2.one;
        shadow.rectTransform.offsetMin = new Vector2(-40, -56);
        shadow.rectTransform.offsetMax = new Vector2(40, 24);

        Image bg = Img(rt, "Background", S("UI/ui_panel.png"), Theme.Surface, sliced: true);
        bg.rectTransform.Fill();
        bg.raycastTarget = true; // swallow taps on the card
        return rt;
    }

    /// <summary>Dimmed full-screen overlay with a centred card that pops in.</summary>
    private static UIPanel Popup(RectTransform canvasRoot, string name, Vector2 cardSize, out RectTransform card)
    {
        RectTransform root = Rect(name, canvasRoot);
        Stretch(root);

        Image overlay = Img(root, "Overlay", null, Theme.Overlay, sliced: false);
        overlay.rectTransform.Fill();
        overlay.raycastTarget = true; // block taps to whatever is behind

        RectTransform safe = SafeArea(root);
        // The holder shrinks the card evenly if the screen is ever too small for
        // it (short phones, split-screen, big notches). The card itself keeps its
        // scale free for UIPanel's pop-in animation.
        RectTransform fit = Rect("Fit", safe);
        Place(fit, Center, Vector2.zero, cardSize);
        fit.gameObject.AddComponent<FitInParent>();
        card = Card(fit, "Card", Center, Vector2.zero, cardSize);

        var panel = root.gameObject.AddComponent<UIPanel>();
        panel.content = card;
        root.gameObject.SetActive(false);
        return panel;
    }

    private static TMP_Text Title(RectTransform card, string text)
    {
        TMP_Text t = Txt(card, "Title", text, 76, Theme.Text, true);
        Place(t.rectTransform, Top, new Vector2(0, -50), new Vector2(card.sizeDelta.x - 220, 100));
        return t;
    }

    private static Button CloseButton(RectTransform card)
    {
        return RoundButton(card, "CloseButton", S("Icons/icon_close.png"),
            Theme.SurfaceLight, Theme.Text, TopRight, new Vector2(-30, -30), 110);
    }
}
