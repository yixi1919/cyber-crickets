using NUnit.Framework;
using UnityEngine;

public sealed class LanguageSelectionTests
{
    [Test] public void ChineseVariantsAndOtherChoicesRemainDistinct()
    {
        Assert.That(LanguageCatalog.Normalize("zh-TW"), Is.EqualTo("zh-TW"));
        Assert.That(LanguageCatalog.Normalize("zh-Hant"), Is.EqualTo("zh-TW"));
        Assert.That(LanguageCatalog.Normalize("zh-Hans"), Is.EqualTo("zh-CN"));
        Assert.That(LanguageCatalog.Normalize("ru"), Is.EqualTo("ru"));
        Assert.That(LanguageCatalog.Normalize("PT-br"), Is.EqualTo("pt-BR"));
    }
    [Test] public void LocaleTextUsesExactTranslationAndEnglishFallback()
    {
        var host=new GameObject("Localization test");var table=ScriptableObject.CreateInstance<LocalizationTable>();
        try {
            var entry=new LocalizationTable.Entry {key="greeting",chinese="简中",traditionalChinese="繁中",english="Hello"};
            entry.translations.Add(new LocalizationTable.Translation {language="ru",text="Привет"});table.entries.Add(entry);
            var service=host.AddComponent<LocalizationService>();service.Configure(table);
            // Set only in-memory locale, avoiding the application's saved preferences in this isolated test.
            var locale=typeof(LocalizationService).GetProperty("Language");
            locale.SetValue(service,"zh-TW");Assert.That(service.Get("greeting"),Is.EqualTo("繁中"));
            locale.SetValue(service,"ru");Assert.That(service.Get("greeting"),Is.EqualTo("Привет"));
            locale.SetValue(service,"de");Assert.That(service.Get("greeting"),Is.EqualTo("Hello"));
        } finally {Object.DestroyImmediate(host);Object.DestroyImmediate(table);}
    }
}
