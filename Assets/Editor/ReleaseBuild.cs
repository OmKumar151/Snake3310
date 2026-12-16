using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Google Play release setup for Noodle Night: menu "Snake3310 > Android: ...".
///
///   Set Up Build Settings   publisher, package id, version, IL2CPP + ARM64,
///                           app icon (with Android adaptive layers), splash
///                           screen and the upload key.
///   Build Test APK          debug-signed .apk to install on a phone.
///   Build Release AAB       signed .aab for the Play Console; each one gets
///                           the next version code.
///
/// Art comes from Tools/generate_assets.py (Assets/Art/AppIcon). Builds go to
/// Builds/Android (not committed).
/// </summary>
public static class ReleaseBuild
{
    // The app's permanent id on Google Play. It can NEVER change after the first upload.
    private const string PackageName = "com.odamtechnologies.noodlenight";
    private const string CompanyName = "ODAM Technologies";
    // Version shown to players. The version code goes up by itself with every release build.
    private const string VersionName = "1.0.0";
    // Google Play requires new apps to target Android 16 (API 36) since Aug 2026.
    private const int TargetApi = 36;

    // One upload key for every ODAM game. Unity never saves the passwords, so
    // they are asked for once per Unity session. Back this file up: without it
    // (and its passwords) the app can never be updated.
    private const string KeystorePath = "C:/Users/omman/Documents/ODAM/keys/odam-upload.keystore";
    private const string KeyAlias = "odam";

    private const string IconDir = "Assets/Art/AppIcon/";
    private const string TestApkPath = "Builds/Android/NoodleNight-test.apk";
    private const string ReleaseDir = "Builds/Android/Release/";

    private static readonly string[] Scenes = { GameBuilder.MenuScenePath, GameBuilder.GameScenePath };

    // Matches Theme.Background, so the splash blends into the loading screen.
    private static readonly Color SplashBackground = new Color32(0x10, 0x14, 0x26, 0xFF);

    [MenuItem("Snake3310/Android: Set Up Build Settings", priority = 60)]
    public static void SetupAndroidBuild()
    {
        NamedBuildTarget android = NamedBuildTarget.Android;

        PlayerSettings.companyName = CompanyName;
        PlayerSettings.productName = GameBuilder.GameTitle;
        PlayerSettings.SetApplicationIdentifier(android, PackageName);
        PlayerSettings.bundleVersion = VersionName;
        if (PlayerSettings.Android.bundleVersionCode < 1) PlayerSettings.Android.bundleVersionCode = 1;

        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetApi;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // what Google Play requires
        PlayerSettings.Android.renderOutsideSafeArea = true;  // SafeArea keeps the UI clear of notches
        PlayerSettings.Android.optimizedFramePacing = true;

        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = KeystorePath;
        PlayerSettings.Android.keyaliasName = KeyAlias;

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(Scenes[0], true),
            new EditorBuildSettingsScene(Scenes[1], true),
        };

        SetAppIcon();
        SetSplash();

        AssetDatabase.SaveAssets();
        Debug.Log("Noodle Night: Android build settings ready (" + PackageName + ", v" + VersionName + ", API " + TargetApi + ").");
    }

    [MenuItem("Snake3310/Android: Build Test APK", priority = 61)]
    public static void BuildTestApk()
    {
        if (!ReadyForAndroid("Android: Build Test APK")) return;
        SetupAndroidBuild();
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.development = true;

        // Test builds use Unity's debug key, so no passwords are needed.
        PlayerSettings.Android.useCustomKeystore = false;
        try { Build(TestApkPath, BuildOptions.Development); }
        finally { PlayerSettings.Android.useCustomKeystore = true; }
    }

    [MenuItem("Snake3310/Android: Build Release AAB (Google Play)", priority = 62)]
    public static void BuildReleaseAab()
    {
        if (!ReadyForAndroid("Android: Build Release AAB (Google Play)")) return;
        SetupAndroidBuild();
        if (!KeystoreReady()) return;

        EditorUserBuildSettings.buildAppBundle = true;
        EditorUserBuildSettings.development = false;

        int code = PlayerSettings.Android.bundleVersionCode + 1;
        PlayerSettings.Android.bundleVersionCode = code;
        AssetDatabase.SaveAssets();

        string path = ReleaseDir + "NoodleNight-" + VersionName + "-" + code + ".aab";
        if (!Build(path, BuildOptions.None))
        {
            PlayerSettings.Android.bundleVersionCode = code - 1; // failed: don't use up the number
            AssetDatabase.SaveAssets();
        }
    }

    // Switching platform reloads every script; building in the same step can
    // freeze, so the first click only switches.
    private static bool ReadyForAndroid(string menuName)
    {
        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) return true;

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog(GameBuilder.GameTitle,
                "Switched to Android. Wait for Unity to finish loading, then click\n" +
                "Snake3310 > " + menuName + " again.", "OK");
        return false;
    }

    private static bool KeystoreReady()
    {
        if (!System.IO.File.Exists(KeystorePath))
        {
            Fail("Upload key not found at\n" + KeystorePath +
                 "\n\nRestore it from your backup, or change KeystorePath in Assets/Editor/ReleaseBuild.cs.");
            return false;
        }

        bool hasPasswords = !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) &&
                            !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass);
        if (hasPasswords) return true;

        if (Application.isBatchMode)
        {
            Fail("Release builds need the keystore passwords; run this from the Unity menu.");
            return false;
        }

        SigningPasswordsWindow.Open(GameBuilder.GameTitle, BuildReleaseAab);
        return false;
    }

    private static bool Build(string path, BuildOptions options)
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = path,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = options,
        });

        bool ok = report.summary.result == BuildResult.Succeeded;
        if (ok)
        {
            Debug.Log("Noodle Night: built " + path + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(path);
        }
        else Debug.LogError("Noodle Night: Android build failed (" + report.summary.totalErrors + " errors), see the Console.");

        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        return ok;
    }

    private static void Fail(string message)
    {
        Debug.LogError("Noodle Night: " + message);
        if (!Application.isBatchMode) EditorUtility.DisplayDialog(GameBuilder.GameTitle, message, "OK");
    }

    // app_icon.png everywhere; on Android 8+ the adaptive icon uses the two
    // layers so the phone can crop it to its own shape.
    private static void SetAppIcon()
    {
        Texture2D full = Load<Texture2D>("app_icon");
        Texture2D back = Load<Texture2D>("app_icon_bg");
        Texture2D front = Load<Texture2D>("app_icon_fg");
        if (full == null)
        {
            Debug.LogWarning("Noodle Night: no app icon in " + IconDir + "; run Tools/generate_assets.py.");
            return;
        }

        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
        foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
        {
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (PlatformIcon icon in icons)
            {
                if (icon.maxLayerCount >= 2 && back != null && front != null) icon.SetTextures(back, front);
                else icon.SetTexture(full);
            }
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }
    }

    // Game icon with the ODAM Technologies logo under it, on the night-blue
    // background, then straight into the game's own loading screen.
    private static void SetSplash()
    {
        Sprite logo = Load<Sprite>("splash_combined");

        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = SplashBackground;
        PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
        PlayerSettings.SplashScreen.overlayOpacity = 0f;
        PlayerSettings.SplashScreen.logos = logo != null
            ? new[] { PlayerSettings.SplashScreenLogo.Create(2f, logo) }
            : new PlayerSettings.SplashScreenLogo[0];
    }

    private static T Load<T>(string name) where T : Object
    {
        string path = IconDir + name + ".png";
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }
}

/// <summary>Asks for the upload key's passwords, then builds.</summary>
public class SigningPasswordsWindow : EditorWindow
{
    private string keystorePassword = "", keyPassword = "";
    private System.Action onReady;

    public static void Open(string title, System.Action build)
    {
        var window = GetWindow<SigningPasswordsWindow>(true, title + ": signing passwords");
        window.onReady = build;
        window.minSize = window.maxSize = new Vector2(460f, 230f);
    }

    private void OnGUI()
    {
        GUILayout.Space(8f);
        EditorGUILayout.LabelField("Keystore", System.IO.Path.GetFileName(PlayerSettings.Android.keystoreName));
        EditorGUILayout.LabelField("Key alias", PlayerSettings.Android.keyaliasName);
        GUILayout.Space(6f);
        keystorePassword = EditorGUILayout.PasswordField("Keystore password", keystorePassword);
        keyPassword = EditorGUILayout.PasswordField("Key password", keyPassword);
        EditorGUILayout.HelpBox("The passwords chosen when the keystore was created. " +
                                "If one password was used for both, type it in both boxes.", MessageType.Info);

        GUI.enabled = keystorePassword != "" && keyPassword != "";
        if (GUILayout.Button("Build Release AAB", GUILayout.Height(32f)))
        {
            PlayerSettings.Android.keystorePass = keystorePassword;
            PlayerSettings.Android.keyaliasPass = keyPassword;
            System.Action build = onReady;
            Close();
            if (build != null) EditorApplication.delayCall += () => build(); // after this window closes
        }
        GUI.enabled = true;
    }
}
