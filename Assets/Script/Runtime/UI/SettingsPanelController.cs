using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using UnityEngine.Serialization;
public class SettingsPanelController : MonoBehaviour
{
    // 单例模式
    public static SettingsPanelController Instance { get; private set; }


    //public float BGMVolum_ = 1;
    [FormerlySerializedAs("BGMVolum")]
    public float backgroundMusicVolume = 1;

    //public float SFXVolum_ = 1;
    [FormerlySerializedAs("SFXVolum")]
    public float soundEffectsVolume = 1;
    private float lastBgmVolume = 1;
    private float lastSfxVolume = 1;

    enum Lan
    {
        Chinese,
        English

    }

    public void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }
    public void Start()
    {
        /*resolutions = Screen.resolutions;

        resolutionDropdown.ClearOptions();
        List<string> options = new List<string>();
        int currentResolutionIndex = 0;

        for (int i = 0; i < resolutions.Length; i++)
        {
            string option = resolutions[i].width + "x" + resolutions[i].height;
            options.Add(option);

            if (resolutions[i].width == Screen.currentResolution.width && resolutions[i].height == Screen.currentResolution.height)
            {
                currentResolutionIndex = i;
            }
            resolutionDropdown.AddOptions(options);
            resolutionDropdown.value = currentResolutionIndex;
            resolutionDropdown.RefreshShownValue();


*/


        if (GameBootstrap.Instance != null)
        {
            backgroundMusicVolume = GameBootstrap.Instance.Settings.Current.bgmVolume;
            soundEffectsVolume = GameBootstrap.Instance.Settings.Current.sfxVolume;
            lastBgmVolume = backgroundMusicVolume > 0f ? backgroundMusicVolume : lastBgmVolume;
            lastSfxVolume = soundEffectsVolume > 0f ? soundEffectsVolume : lastSfxVolume;
        }
    }



    public void Update()
    {



    }

    public void SetMusicVolume(float volume)
    {
        //BGMVolum_ = i;
        backgroundMusicVolume = volume;
        if (volume > 0f) lastBgmVolume = volume;
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.Settings.SetBgmVolume(volume);
    }

    public void SetSoundEffectsVolume(float volume)
    {
        //SFXVolum_ = i;
        soundEffectsVolume = volume;
        if (volume > 0f) lastSfxVolume = volume;
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.Settings.SetSfxVolume(volume);
    }
    public void SetQuality(int qualityIndex)
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.Settings.SetQuality(qualityIndex);

    }

    public void SetFullscreen(bool isFullscreen)
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.Settings.SetFullscreen(isFullscreen);
    }

/*    public void SwitchBGMVolum(bool open)
    {
*//*        if (open)
        {
            BGMVolum = BGMVolum_;
        }
        else
        {
            BGMVolum = 0;
        }*//*

        //print(VolumBGM);
    } */   
/*    public void SwitchSFXVolum(bool open)
    {
        if (open)
        {
            SFXVolum = SFXVolum_;
        }
        else
        {
            SFXVolum = 0;
        }
        //print(VolumBGM);
    }*/


    public void SetResolution(int resolutionIndex)
    {


        //Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreen);

        if (resolutionIndex==0)
        {
            SetResolution(1920, 1080);

        }
        else if (resolutionIndex == 1)
        {
            SetResolution(1420, 920);

        }
        else if (resolutionIndex == 2)
        {
            SetResolution(1020, 800);

        }
    }

    public void SetResolution(int width, int height)
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.Settings.SetResolution(width, height);
    }

    public void SetMusicEnabled(bool isEnabled) { SetMusicVolume(isEnabled ? lastBgmVolume : 0f); }
    public void SetSoundEffectsEnabled(bool isEnabled) { SetSoundEffectsVolume(isEnabled ? lastSfxVolume : 0f); }


}
