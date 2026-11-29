using UnityEngine;

/// <summary>Compatibility facade. New systems should use GameBootstrap.Instance.Audio directly.</summary>
public static class AudioManager
{
    public enum SoundId { None, Test1, Test2 }

    public static void Initialize() { }
    public static void PlaySoundEffect(SoundId soundId) { Service.PlaySoundEffect(soundId); }
    public static void PlaySoundEffect(SoundId soundId, float volume) { Service.PlaySoundEffect(soundId, volume); }
    public static void PlaySoundEffectAt(SoundId soundId, Vector3 position) { Service.PlaySoundEffectAt(soundId, position); }
    public static void PlaySoundEffectAt(SoundId soundId, Vector3 position, float volume) { Service.PlaySoundEffectAt(soundId, position, volume); }
    public static void PlayBackgroundMusic(SoundId soundId) { Service.PlayBackgroundMusic(soundId); }
    public static void StopBackgroundMusic() { Service.StopBackgroundMusic(); }
    public static AudioClip GetClip(SoundId soundId) { return Service.GetClip(soundId); }

    private static AudioService Service
    {
        get
        {
            if (GameBootstrap.Instance == null) throw new System.InvalidOperationException("GameBootstrap has not initialized.");
            return GameBootstrap.Instance.Audio;
        }
    }
}
