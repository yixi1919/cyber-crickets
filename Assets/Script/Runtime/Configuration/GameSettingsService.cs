using System;
using System.IO;
using UnityEngine;

[Serializable]
public class GameSettings
{
    public float bgmVolume = 1f;
    public float sfxVolume = 1f;
    public bool fullscreen = true;
    public int qualityLevel = -1;
    public int width;
    public int height;
    public string language = "zh-CN";
}

public sealed class GameSettingsService : MonoBehaviour
{
    private const string FileName = "settings.json";
    private string FilePath { get { return Path.Combine(Application.persistentDataPath, FileName); } }
    public GameSettings Current { get; private set; }
    public event Action<GameSettings> Changed;

    private void Awake()
    {
        Current = Load();
        Apply();
    }

    public void SetBgmVolume(float value) { Current.bgmVolume = Mathf.Clamp01(value); Commit(); }
    public void SetSfxVolume(float value) { Current.sfxVolume = Mathf.Clamp01(value); Commit(); }
    public void SetFullscreen(bool value) { Current.fullscreen = value; Commit(); }
    public void SetQuality(int value) { Current.qualityLevel = value; Commit(); }
    public void SetResolution(int width, int height)
    {
        if (width <= 0 || height <= 0) return;
        Current.width = width;
        Current.height = height;
        Commit();
    }
    public void SetLanguage(string value) { Current.language = LanguageCatalog.Normalize(value); Commit(false); }

    private GameSettings Load()
    {
        if (!File.Exists(FilePath)) return new GameSettings();
        GameSettings settings;
        try { settings = JsonUtility.FromJson<GameSettings>(File.ReadAllText(FilePath)); }
        catch (Exception exception)
        {
            Debug.LogWarning("Settings file ignored: " + exception.Message);
            return new GameSettings();
        }
        if (settings == null) return new GameSettings();
        settings.language = LanguageCatalog.Normalize(settings.language);
        return settings;
    }

    private void Commit(bool apply = true)
    {
        if (apply) Apply();
        WriteJsonAtomically(FilePath, JsonUtility.ToJson(Current, true));
        Changed?.Invoke(Current);
    }

    private void Apply()
    {
        if (Current.qualityLevel >= 0 && Current.qualityLevel < QualitySettings.names.Length)
            QualitySettings.SetQualityLevel(Current.qualityLevel, true);
        if (Current.width > 0 && Current.height > 0)
            Screen.SetResolution(Current.width, Current.height, Current.fullscreen);
        else
            Screen.fullScreen = Current.fullscreen;
    }

    private static void WriteJsonAtomically(string path, string json)
    {
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, json);
        if (File.Exists(path)) File.Delete(path);
        File.Move(temporaryPath, path);
    }
}
