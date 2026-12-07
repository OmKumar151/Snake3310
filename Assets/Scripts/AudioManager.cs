using System;
using System.Collections.Generic;
using UnityEngine;

public enum Sfx
{
    Eat,
    Bonus,
    PowerUp,
    PowerDown,
    Die,
    Click,
    Tick,
    Go,
    Coin,
    NewBest,
    Error
}

[Serializable]
public class SfxClip
{
    public Sfx id;
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;
}

/// <summary>
/// Plays sound effects and the music loop. Lives on the Services prefab
/// (Assets/Prefabs/Services) next to its two AudioSources.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Sources")]
    public AudioSource sfxSource;
    public AudioSource musicSource;

    [Header("Clips")]
    public SfxClip[] sounds = Array.Empty<SfxClip>();
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.35f;

    private readonly Dictionary<Sfx, SfxClip> clips = new Dictionary<Sfx, SfxClip>();
    private readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();

    /// <summary>Called by Services on the copy that survives across scenes.</summary>
    public void Init()
    {
        Instance = this;

        foreach (SfxClip s in sounds)
            if (s != null && s.clip != null) clips[s.id] = s;

        musicSource.clip = music;
        musicSource.loop = true;
        musicSource.volume = musicVolume;

        SaveData.SettingsChanged += ApplySettings;
        ApplySettings();
    }

    private void OnDestroy()
    {
        if (Instance == this) SaveData.SettingsChanged -= ApplySettings;
    }

    private void ApplySettings()
    {
        sfxSource.mute = !SaveData.Sound;

        bool wantMusic = SaveData.Music && musicSource.clip != null;
        if (wantMusic && !musicSource.isPlaying) musicSource.Play();
        else if (!wantMusic && musicSource.isPlaying) musicSource.Stop();
    }

    /// <summary>Plays a sound effect. Safe to call when there is no AudioManager.</summary>
    public static void Play(Sfx sfx, float pitch = 1f)
    {
        if (Instance != null) Instance.PlayInternal(sfx, pitch);
    }

    private void PlayInternal(Sfx sfx, float pitch)
    {
        if (!SaveData.Sound || !clips.TryGetValue(sfx, out SfxClip s))
            return;

        // Avoid stacking the same clip several times in one frame (e.g. magnet pulls).
        if (lastPlayed.TryGetValue(sfx, out float t) && Time.unscaledTime - t < 0.03f)
            return;
        lastPlayed[sfx] = Time.unscaledTime;

        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(s.clip, s.volume);
    }

    /// <summary>Ducks the music, e.g. while paused.</summary>
    public static void SetMusicDucked(bool ducked)
    {
        if (Instance == null) return;
        Instance.musicSource.volume = ducked ? Instance.musicVolume * 0.35f : Instance.musicVolume;
    }
}
