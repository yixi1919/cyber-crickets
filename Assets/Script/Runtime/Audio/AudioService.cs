using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public sealed class AudioService : MonoBehaviour
{
    [SerializeField] private AudioMixer mixer;
    private readonly Dictionary<AudioManager.SoundId, AudioClip> clips = new Dictionary<AudioManager.SoundId, AudioClip>();
    private readonly Dictionary<AudioManager.SoundId, float> lastPlayTime = new Dictionary<AudioManager.SoundId, float>();
    private AudioSource bgmSource;
    private AudioSource sfxSource;

    private void Awake()
    {
        bgmSource = CreateSource("BGM", true);
        sfxSource = CreateSource("SFX", false);
        GameBootstrap.Instance.Settings.Changed += ApplyVolumes;
        ApplyVolumes(GameBootstrap.Instance.Settings.Current);
    }

    private void OnDestroy()
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.Settings.Changed -= ApplyVolumes;
    }

    public void Configure(AudioLibrary library)
    {
        clips.Clear();
        if (library == null) return;
        mixer = library.mixer != null ? library.mixer : mixer;
        foreach (var entry in library.soundClips)
            if (entry.clip != null && entry.soundId != AudioManager.SoundId.None) clips[entry.soundId] = entry.clip;
        ApplyVolumes(GameBootstrap.Instance.Settings.Current);
    }

    public void PlayBackgroundMusic(AudioManager.SoundId soundId)
    {
        AudioClip clip;
        if (!clips.TryGetValue(soundId, out clip)) { Debug.LogWarning("Missing BGM clip: " + soundId); return; }
        if (bgmSource.clip == clip && bgmSource.isPlaying) return;
        bgmSource.clip = clip;
        bgmSource.Play();
    }

    public void StopBackgroundMusic() { bgmSource.Stop(); }

    public AudioClip GetClip(AudioManager.SoundId soundId)
    {
        AudioClip clip;
        return clips.TryGetValue(soundId, out clip) ? clip : null;
    }

    public void PlaySoundEffect(AudioManager.SoundId soundId, float volume = 1f)
    {
        AudioClip clip;
        if (!TryGetPlayableClip(soundId, out clip)) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    public void PlaySoundEffectAt(AudioManager.SoundId soundId, Vector3 position, float volume = 1f)
    {
        AudioClip clip;
        if (!TryGetPlayableClip(soundId, out clip)) return;
        var source = gameObject.AddComponent<AudioSource>();
        source.transform.position = position;
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.spatialBlend = 1f;
        source.maxDistance = 100f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.Play();
        Destroy(source, clip.length);
    }

    private bool TryGetPlayableClip(AudioManager.SoundId soundId, out AudioClip clip)
    {
        if (!clips.TryGetValue(soundId, out clip)) { Debug.LogWarning("Missing SFX clip: " + soundId); return false; }
        float last;
        if (lastPlayTime.TryGetValue(soundId, out last) && Time.unscaledTime - last < 0.05f) return false;
        lastPlayTime[soundId] = Time.unscaledTime;
        return true;
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        var child = new GameObject(sourceName);
        child.transform.SetParent(transform);
        var source = child.AddComponent<AudioSource>();
        source.loop = loop;
        return source;
    }

    private void ApplyVolumes(GameSettings settings)
    {
        bgmSource.volume = settings.bgmVolume;
        sfxSource.volume = settings.sfxVolume;
        if (mixer != null)
        {
            mixer.SetFloat("BGMVolume", LinearToDecibels(settings.bgmVolume));
            mixer.SetFloat("SFXVolume", LinearToDecibels(settings.sfxVolume));
        }
    }

    private static float LinearToDecibels(float value) { return value <= 0.0001f ? -80f : Mathf.Log10(value) * 20f; }
}
