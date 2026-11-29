using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class LocalizationService : MonoBehaviour
{
    private readonly Dictionary<string, LocalizationTable.Entry> entries = new Dictionary<string, LocalizationTable.Entry>();
    public string Language { get; private set; }
    public event Action LanguageChanged;

    private void Awake()
    {
        Language = GameBootstrap.Instance.Settings.Current.language;
        Configure(GameBootstrap.Instance.Assets.Load<LocalizationTable>("LocalizationTable"));
    }

    public void Configure(LocalizationTable table)
    {
        entries.Clear();
        if (table == null) return;
        foreach (var entry in table.entries)
            if (!string.IsNullOrEmpty(entry.key)) entries[entry.key] = entry;
    }

    public void SetLanguage(string language)
    {
        Language = LanguageCatalog.Normalize(language);
        GameBootstrap.Instance.Settings.SetLanguage(Language);
        if (LanguageChanged != null) LanguageChanged();
    }

    public string Get(string key)
    {
        LocalizationTable.Entry entry;
        if (!entries.TryGetValue(key, out entry)) return key;
        if (entry.translations != null) foreach (var translation in entry.translations)
            if (translation.language == Language && !string.IsNullOrEmpty(translation.text)) return translation.text;
        if (Language == "zh-CN" && !string.IsNullOrEmpty(entry.chinese)) return entry.chinese;
        if (Language == "zh-TW" && !string.IsNullOrEmpty(entry.traditionalChinese)) return entry.traditionalChinese;
        return string.IsNullOrEmpty(entry.english) ? key : entry.english;
    }
}
