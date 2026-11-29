using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "LocalizationTable", menuName = "Game/Data/Localization Table")]
public sealed class LocalizationTable : ScriptableObject
{
    [Serializable]
    public class Translation { public string language, text; }
    [Serializable]
    public class Entry
    {
        public string key, chinese, english, traditionalChinese;
        public List<Translation> translations = new List<Translation>();
    }
    public List<Entry> entries = new List<Entry>();
}
