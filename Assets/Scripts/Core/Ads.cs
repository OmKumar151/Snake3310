using System;
using System.Collections;
using System.Collections.Concurrent;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

/// <summary>
/// Google AdMob ads. Added to the Services object, so it lives for the whole
/// session.
///
///   Rewarded        the player chooses to watch: continue after a crash, or
///                   double the round's coins.
///   Between rounds  a full-screen ad when leaving the result screen, at most
///                   once every few rounds and never during play.
///   Banner          a strip at the bottom of the screen during play, in
///                   swipe mode only (the D-pad sits where it would go). The
///                   board leaves room for it, so it never covers the game.
///
/// Google's consent form (needed in the UK and EU) is shown first when it is
/// required. Without consent, internet or a loaded ad the game simply carries
/// on without ads.
/// </summary>
public class Ads : MonoBehaviour
{
    // Ad unit ids from admob.google.com. While one is empty, Google's sample
    // ad is shown instead. The AdMob APP id goes in Unity under
    // Assets > Google Mobile Ads > Settings.
    private const string RewardedId = "ca-app-pub-4662587833395933/1483804066";
    private const string BetweenRoundsId = "ca-app-pub-4662587833395933/7905742188";

    // Banner unit (type "Banner" in AdMob). While empty, test builds show
    // Google's sample banner and release builds show no banner at all.
    private const string BannerId = "";

    private const string SampleRewardedId = "ca-app-pub-3940256099942544/5224354917";
    private const string SampleBetweenRoundsId = "ca-app-pub-3940256099942544/1033173712";
    private const string SampleBannerId = "ca-app-pub-3940256099942544/9214589741";

    private const int RoundsPerAd = 3;
    private const float MinSecondsBetweenAds = 90f;
    private const float AdLifetime = 55f * 60f; // Google's ads expire after an hour

    private static Ads instance;

    // Google's callbacks can arrive on another thread; they run in Update.
    private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();

    private RewardedAd rewarded;
    private InterstitialAd betweenRounds;
    private float rewardedLoadedAt, betweenRoundsLoadedAt;
    private int rewardedFails, betweenRoundsFails;

    private BannerView banner;
    private bool bannerLoaded, bannerWanted;
    private int bannerFails;

    private bool started, showing, earned;
    private int roundsSinceAd;
    private float lastAdTime;

    // ---------------- API ----------------

    /// <summary>An ad the player can choose to watch is loaded.</summary>
    public static bool RewardedReady => instance != null && !instance.showing && instance.rewarded != null
        && instance.rewarded.CanShowAd() && Time.realtimeSinceStartup - instance.rewardedLoadedAt < AdLifetime;

    /// <summary>Shows a rewarded ad, then reports whether the reward was earned.</summary>
    public static void ShowRewarded(Action<bool> done)
    {
        if (RewardedReady) instance.PlayRewarded(done);
        else done(false);
    }

    /// <summary>
    /// Call when the player leaves the result screen: shows a full-screen ad
    /// if one is due, then carries on with <paramref name="next"/>.
    /// </summary>
    public static void BetweenRounds(Action next)
    {
        if (instance == null) next();
        else instance.PlayBetweenRounds(next);
    }

    /// <summary>
    /// Height of the bottom banner in screen pixels; 0 while none has loaded.
    /// The board reads it when a round's scene opens and leaves room for it.
    /// </summary>
    public static float BannerHeight =>
        instance != null && instance.bannerLoaded ? instance.banner.GetHeightInPixels() : 0f;

    /// <summary>Shows or hides the bottom banner (it stays loaded either way).</summary>
    public static void ShowBanner(bool show)
    {
        if (instance == null) return;
        instance.bannerWanted = show;
        instance.ApplyBanner();
    }

    /// <summary>Players in some countries must be able to change their ad choices later.</summary>
    public static bool PrivacyOptionsRequired => instance != null &&
        ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

    public static void ShowPrivacyOptions()
    {
        if (instance == null) return;
        ConsentForm.ShowPrivacyOptionsForm(error =>
        {
            if (error != null) Debug.LogWarning("Ads: privacy options: " + error.Message);
            instance.mainThread.Enqueue(instance.StartAdsIfAllowed);
        });
    }

    // ---------------- START ----------------

    private void Start()
    {
        if (!Application.isEditor && Application.platform != RuntimePlatform.Android)
        {
            enabled = false;
            return;
        }

        instance = this;
        lastAdTime = Time.realtimeSinceStartup;

        ConsentInformation.Update(new ConsentRequestParameters(), error => mainThread.Enqueue(() =>
        {
            if (error != null)
            {
                // E.g. offline: a choice made in an earlier session still counts.
                Debug.LogWarning("Ads: consent check failed: " + error.Message);
                StartAdsIfAllowed();
                return;
            }

            ConsentForm.LoadAndShowConsentFormIfRequired(formError => mainThread.Enqueue(() =>
            {
                if (formError != null) Debug.LogWarning("Ads: consent form: " + formError.Message);
                StartAdsIfAllowed();
            }));
        }));
    }

    private void OnDestroy()
    {
        // Only happens when the game closes, which frees the ads too. (Destroying
        // them here makes the editor's placeholder ads leave an object behind.)
        if (instance == this) instance = null;
    }

    private void Update()
    {
        while (mainThread.TryDequeue(out Action action)) action();
    }

    private void StartAdsIfAllowed()
    {
        if (started || !ConsentInformation.CanRequestAds()) return;
        started = true;

        // Only ads suitable for everyone, to match the game's age rating.
        MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.G });
        MobileAds.Initialize(_ => mainThread.Enqueue(() =>
        {
            LoadRewarded();
            LoadBetweenRounds();
            LoadBanner();
        }));
    }

    // Test builds always use the sample ads: viewing or tapping your own real
    // ads can get an AdMob account suspended.
    private static string UnitId(string real, string sample) =>
        string.IsNullOrEmpty(real) || Debug.isDebugBuild ? sample : real;

    // 15 s, 30 s, 60 s ... up to 4 minutes after failed loads (e.g. offline).
    private static float RetryDelay(int fails) => 15f * Mathf.Pow(2f, Mathf.Min(fails - 1, 4));

    private IEnumerator After(float seconds, Action action)
    {
        yield return new WaitForSecondsRealtime(seconds);
        action();
    }

    // ---------------- REWARDED ----------------

    private void LoadRewarded()
    {
        rewarded?.Destroy();
        rewarded = null;

        RewardedAd.Load(UnitId(RewardedId, SampleRewardedId), new AdRequest(), (ad, error) => mainThread.Enqueue(() =>
        {
            if (error != null || ad == null)
            {
                StartCoroutine(After(RetryDelay(++rewardedFails), LoadRewarded));
                return;
            }

            rewardedFails = 0;
            rewarded = ad;
            rewardedLoadedAt = Time.realtimeSinceStartup;
            StartCoroutine(After(AdLifetime, () => { if (rewarded == ad && !showing) LoadRewarded(); }));
        }));
    }

    private void PlayRewarded(Action<bool> done)
    {
        showing = true;
        earned = false;

        rewarded.OnAdFullScreenContentClosed += () => mainThread.Enqueue(() => StartCoroutine(FinishRewarded(done)));
        rewarded.OnAdFullScreenContentFailed += _ => mainThread.Enqueue(() => StartCoroutine(FinishRewarded(done)));
        rewarded.Show(_ => mainThread.Enqueue(() => earned = true));
    }

    private IEnumerator FinishRewarded(Action<bool> done)
    {
        // The reward is occasionally reported just after the ad closes.
        for (float t = 0f; t < 0.5f && !earned; t += Time.unscaledDeltaTime)
            yield return null;

        AdFinished();
        LoadRewarded();
        done(earned);
    }

    // ---------------- BETWEEN ROUNDS ----------------

    private void LoadBetweenRounds()
    {
        betweenRounds?.Destroy();
        betweenRounds = null;

        InterstitialAd.Load(UnitId(BetweenRoundsId, SampleBetweenRoundsId), new AdRequest(), (ad, error) => mainThread.Enqueue(() =>
        {
            if (error != null || ad == null)
            {
                StartCoroutine(After(RetryDelay(++betweenRoundsFails), LoadBetweenRounds));
                return;
            }

            betweenRoundsFails = 0;
            betweenRounds = ad;
            betweenRoundsLoadedAt = Time.realtimeSinceStartup;
            StartCoroutine(After(AdLifetime, () => { if (betweenRounds == ad && !showing) LoadBetweenRounds(); }));
        }));
    }

    private void PlayBetweenRounds(Action next)
    {
        if (showing) return; // a second tap while the ad opens

        float now = Time.realtimeSinceStartup;
        roundsSinceAd++;
        if (roundsSinceAd < RoundsPerAd || now - lastAdTime < MinSecondsBetweenAds ||
            betweenRounds == null || !betweenRounds.CanShowAd() || now - betweenRoundsLoadedAt >= AdLifetime)
        {
            next();
            return;
        }

        showing = true;
        void Finish()
        {
            AdFinished();
            LoadBetweenRounds();
            next();
        }
        betweenRounds.OnAdFullScreenContentClosed += () => mainThread.Enqueue(Finish);
        betweenRounds.OnAdFullScreenContentFailed += _ => mainThread.Enqueue(Finish);
        betweenRounds.Show();
    }

    // ---------------- BANNER ----------------

    private void LoadBanner()
    {
        // Never ship Google's sample banner in a release build.
        if (string.IsNullOrEmpty(BannerId) && !Debug.isDebugBuild) return;

        if (banner == null)
        {
            // Full screen width; Google picks the best height for the phone.
            AdSize size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
            banner = new BannerView(UnitId(BannerId, SampleBannerId), size, AdPosition.Bottom);
            banner.OnBannerAdLoaded += () => mainThread.Enqueue(() =>
            {
                bannerFails = 0;
                bannerLoaded = true;
                ApplyBanner();
            });
            // After the first ad, Google refreshes the banner by itself; a failed
            // refresh keeps the old ad, so only the first load is retried.
            banner.OnBannerAdLoadFailed += _ => mainThread.Enqueue(() =>
            {
                if (!bannerLoaded) StartCoroutine(After(RetryDelay(++bannerFails), LoadBanner));
            });
            banner.Hide(); // loads hidden; a round shows it
        }

        banner.LoadAd(new AdRequest());
    }

    private void ApplyBanner()
    {
        if (banner == null || !bannerLoaded) return;
        if (bannerWanted) banner.Show();
        else banner.Hide();
    }

    private void AdFinished()
    {
        showing = false;
        roundsSinceAd = 0;
        lastAdTime = Time.realtimeSinceStartup;
    }
}
