using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Serialization;
[CreateAssetMenu(fileName = "AudioData", menuName = "GameAsset/AudioData")]
public class AudioLibrary : ScriptableObject
{
    public AudioMixer mixer;
    [FormerlySerializedAs("ACarray")]
    public SoundClipEntry[] soundClips;

    [System.Serializable]
    public class SoundClipEntry
    {
        [FormerlySerializedAs("sound")]
        public AudioManager.SoundId soundId;
        [FormerlySerializedAs("AC")]
        public AudioClip clip;
    }
}
