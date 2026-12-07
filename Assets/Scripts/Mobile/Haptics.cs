using UnityEngine;

/// <summary>
/// Short vibrations. Android gets precise durations through the Vibrator
/// service; iOS only supports the long default buzz, so short "tick"
/// vibrations can be restricted to Android. Respects the Vibration setting.
/// </summary>
public static class Haptics
{
#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator;
    private static int sdkInt = -1;
#endif

    public static void Vibrate(int milliseconds, bool androidOnly = false)
    {
        if (!SaveData.Vibration || milliseconds <= 0)
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (vibrator == null)
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }

                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    sdkInt = version.GetStatic<int>("SDK_INT");
                }
            }

            if (sdkInt >= 26)
            {
                using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var effect = effectClass.CallStatic<AndroidJavaObject>(
                           "createOneShot", (long)milliseconds, -1))
                {
                    vibrator.Call("vibrate", effect);
                }
            }
            else
            {
                vibrator.Call("vibrate", (long)milliseconds);
            }
        }
        catch
        {
            // Referencing Handheld.Vibrate also makes Unity add the VIBRATE permission.
            Handheld.Vibrate();
        }
#elif UNITY_IOS && !UNITY_EDITOR
        if (!androidOnly)
            Handheld.Vibrate();
#endif
    }
}
