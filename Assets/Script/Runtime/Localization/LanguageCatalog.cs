using System;
using System.Collections.Generic;

public static class LanguageCatalog
{
    public sealed class Option
    {
        public readonly string Code, Label;
        public Option(string code, string label) { Code = code; Label = label; }
    }
    // Steam September 2026 survey: the eighteen most used client languages.
    public static readonly IReadOnlyList<Option> Options = Array.AsReadOnly(new[] {
        new Option("en", "English"), new Option("zh-CN", "简体中文 / Simplified"),
        new Option("ru", "Russian"), new Option("es-ES", "Spanish (Spain)"),
        new Option("pt-BR", "Portuguese (Brazil)"), new Option("de", "German"),
        new Option("ja", "Japanese"), new Option("fr", "French"), new Option("pl", "Polish"),
        new Option("ko", "Korean"), new Option("zh-TW", "繁中 / Traditional"), new Option("tr", "Turkish"),
        new Option("th", "Thai"), new Option("es-419", "Spanish (Latin America)"), new Option("uk", "Ukrainian"),
        new Option("it", "Italian"), new Option("cs", "Czech"), new Option("hu", "Hungarian")
    });
    public static string Normalize(string value)
    {
        if (string.Equals(value,"zh-Hans",StringComparison.OrdinalIgnoreCase)) return "zh-CN";
        if (string.Equals(value,"zh-Hant",StringComparison.OrdinalIgnoreCase)) return "zh-TW";
        foreach (var option in Options) if (string.Equals(option.Code, value, StringComparison.OrdinalIgnoreCase)) return option.Code;
        return "zh-CN";
    }
    public static string Label(string code)
    { foreach (var option in Options) if (option.Code == Normalize(code)) return option.Label; return Options[1].Label; }
}
