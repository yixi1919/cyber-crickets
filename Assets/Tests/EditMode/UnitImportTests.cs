using System;
using System.IO;
using System.Globalization;
using CyberCrickets.Battle;
using NUnit.Framework;
using UnityEngine;

public sealed class UnitImportTests
{
    private static string Units => File.ReadAllText(Path.Combine(Application.dataPath, "GameData/Battle/units.csv"));
    private static string Skills => File.ReadAllText(Path.Combine(Application.dataPath, "GameData/Battle/skills.csv"));
    [Test] public void WorkbookExportsContainTwentyValidatedUnitsAndDefaultOverrides()
    {
        var units = UnitCsvReader.Read(Units, Skills); Assert.That(units.Count, Is.EqualTo(20));
        Assert.That(units[0].unitId, Is.EqualTo("U01")); Assert.That(units[19].unitId, Is.EqualTo("U20"));
        Assert.That(units[0].GetSkillValue("windup", -1), Is.EqualTo(0.12f));
        Assert.That(units[7].GetSkillValue("minRange", -1), Is.EqualTo(1.5f));
    }
    [Test] public void DuplicateUnitIdsAndSkillKeysFailBeforeAssetMutation()
    {
        Assert.Throws<FormatException>(() => UnitCsvReader.Read(Units.Replace("U02,", "U01,"), Skills));
        Assert.Throws<FormatException>(() => UnitCsvReader.Read(Units, Skills + "ALL,windup,0.1\n"));
    }
    [Test] public void InvalidHpPeriodEnumAndEmptyFieldAreRejected()
    {
        Assert.Throws<ArgumentException>(() => UnitCsvReader.Read(Units.Replace(",80,0,10,", ",0,0,10,"), Skills));
        Assert.Throws<ArgumentException>(() => UnitCsvReader.Read(Units.Replace(",10,0.8,", ",10,0,"), Skills));
        Assert.Throws<FormatException>(() => UnitCsvReader.Read(Units.Replace(",地,轻,80,", ",地下,轻,80,"), Skills));
        Assert.Throws<FormatException>(() => UnitCsvReader.Read(Units.Replace(",80,0,10,", ",,0,10,"), Skills));
    }
    [Test] public void UnknownIdsFieldsAndNonfiniteNumbersAreRejected()
    {
        Assert.Throws<FormatException>(() => UnitCsvReader.Read(Units, Skills + "U99,windup,0.1\n"));
        Assert.Throws<FormatException>(() => UnitCsvReader.Read(Units, Skills + "U01,unknown,1\n"));
        Assert.Throws<FormatException>(() => UnitCsvReader.Read(Units.Replace(",80,0,10,", ",NaN,0,10,"), Skills));
    }
    [Test] public void NumberParsingDoesNotDependOnEditorLocale()
    {
        var previous = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR"); Assert.That(UnitCsvReader.Read(Units, Skills)[0].period, Is.EqualTo(0.8f)); }
        finally { CultureInfo.CurrentCulture = previous; }
    }
    [Test] public void QuotedCommasEscapedQuotesAndUnclosedQuotesAreHandled()
    {
        var rows = UnitCsvReader.Parse("a,b\r\n\"a,b\",\"say \"\"hi\"\"\"\r\n");
        Assert.That(rows[1][0], Is.EqualTo("a,b")); Assert.That(rows[1][1], Is.EqualTo("say \"hi\""));
        Assert.Throws<FormatException>(() => UnitCsvReader.Parse("a,\"unterminated"));
    }
}
