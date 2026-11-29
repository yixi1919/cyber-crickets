using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using CyberCrickets.Battle;
using CyberCrickets.ExcelTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ExcelImportTests
{
    private const string Source = "Assets/赛博斗蛐蛐_数值平衡表.xlsx";
    private static byte[] Bytes() => File.ReadAllBytes(Source);
    private static Dictionary<string, UnitParameters> Baseline() =>
        UnitCsvReader.Read(File.ReadAllText("Assets/GameData/Battle/units.csv"), File.ReadAllText("Assets/GameData/Battle/skills.csv"))
        .ToDictionary(u => u.unitId);
    private static byte[] Patch(byte[] original, Action<XDocument> patch, string entryName = "xl/worksheets/sheet3.xml")
    {
        using (var memory = new MemoryStream())
        {
            memory.Write(original, 0, original.Length);
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Update, true))
            {
                var entry = zip.GetEntry(entryName); XDocument xml;
                using (var stream = entry.Open()) xml = XDocument.Load(stream);
                patch(xml); entry.Delete();
                using (var stream = zip.CreateEntry(entryName).Open()) xml.Save(stream);
            }
            return memory.ToArray();
        }
    }
    private static XElement Cell(XDocument xml, string address) =>
        xml.Descendants().Single(e => e.Name.LocalName == "c" && (string)e.Attribute("r") == address);
    private static void Set(XDocument xml, string address, string value, bool text = false)
    {
        var cell = Cell(xml, address); cell.RemoveNodes(); cell.SetAttributeValue("t", text ? "inlineStr" : null);
        var ns = cell.Name.Namespace;
        if (text) cell.Add(new XElement(ns + "is", new XElement(ns + "t", value)));
        else cell.Add(new XElement(ns + "v", value));
    }
    [Test] public void RealWorkbookMatchesAllExistingUnitAndSkillValues()
    {
        var old = Baseline(); var data = ExcelBalanceReader.Read(Bytes(), old);
        Assert.That(data.Units.Count, Is.EqualTo(20));
        foreach (var unit in data.Units) Assert.That(JsonUtility.ToJson(unit), Is.EqualTo(JsonUtility.ToJson(old[unit.unitId])), unit.unitId);
        Assert.That(data.Warnings.Count, Is.EqualTo(1));
    }
    [Test] public void ExcelErrorReportsActualSheetAndCell()
    {
        var bytes = Patch(Bytes(), x => Set(x, "E6", "NaN", true));
        var error = Assert.Throws<FormatException>(() => ExcelBalanceReader.Read(bytes, Baseline()));
        StringAssert.Contains("兵种参数!E6", error.Message);
    }
    [Test] public void DuplicateIdAndUnknownSkillReferenceAreRejected()
    {
        var duplicate = Patch(Bytes(), x => Set(x, "A7", "U01", true));
        StringAssert.Contains("A7", Assert.Throws<FormatException>(() => ExcelBalanceReader.Read(duplicate, Baseline())).Message);
        var unknown = Patch(Bytes(), x => Set(x, "A8", "U99", true), "xl/worksheets/sheet4.xml");
        StringAssert.Contains("技能参数!A8", Assert.Throws<FormatException>(() => ExcelBalanceReader.Read(unknown, Baseline())).Message);
    }
    [Test] public void InputFormulasAreRejectedEvenWithValidCachedResult()
    {
        var formula = Patch(Bytes(), x => { var c = Cell(x, "E6"); c.AddFirst(new XElement(c.Name.Namespace + "f", "40*2")); });
        var error = Assert.Throws<FormatException>(() => ExcelBalanceReader.Read(formula, Baseline()));
        StringAssert.Contains("E6", error.Message); StringAssert.Contains("公式", error.Message);
    }
    private static byte[] WithBehaviorColumns()
    {
        var baseline = Baseline();
        var bytes = Patch(Bytes(), x =>
        {
            var ns = x.Root.Name.Namespace;
            foreach (var row in x.Descendants(ns + "row"))
            {
                var number = int.Parse(row.Attribute("r").Value);
                if (number != 5 && (number < 6 || number > 25)) continue;
                var unit = number == 5 ? null : baseline["U" + (number - 5).ToString("D2")];
                row.Add(new XElement(ns + "c", new XAttribute("r", "AC" + number), new XAttribute("t", "inlineStr"),
                    new XElement(ns + "is", new XElement(ns + "t", number == 5 ? "技能类型" : unit.skill.ToString()))));
                row.Add(new XElement(ns + "c", new XAttribute("r", "AD" + number), new XAttribute("t", "inlineStr"),
                    new XElement(ns + "is", new XElement(ns + "t", number == 5 ? "攻击方式" : unit.delivery.ToString()))));
            }
        });
        return bytes;
    }
    [Test] public void OptionalBehaviorColumnsAllowFreshSoGeneration()
    {
        var data = ExcelBalanceReader.Read(WithBehaviorColumns(), new Dictionary<string, UnitParameters>());
        Assert.That(data.Units.Count, Is.EqualTo(20)); Assert.That(data.Warnings, Is.Empty);
        Assert.That(data.Units.Single(u => u.unitId == "U06").skill, Is.EqualTo(SkillId.SelfDestruct));
    }
    [Test] public void NewUnitWithoutBehaviorColumnsFailsExplicitly()
    {
        var bytes = Patch(Bytes(), x => Set(x, "A6", "U99", true));
        StringAssert.Contains("新兵种U99", Assert.Throws<FormatException>(() => ExcelBalanceReader.Read(bytes, Baseline())).Message);
    }
    [Test] public void InputColumnReorderingDoesNotChangeImportedValues()
    {
        var bytes = Patch(Bytes(), x =>
        {
            foreach (var row in x.Descendants().Where(e => e.Name.LocalName == "row"))
            {
                var cells = row.Elements().Where(e => e.Name.LocalName == "c").ToList();
                var a = cells.FirstOrDefault(c => c.Attribute("r").Value.StartsWith("E") && char.IsDigit(c.Attribute("r").Value[1]));
                var b = cells.FirstOrDefault(c => c.Attribute("r").Value.StartsWith("G") && char.IsDigit(c.Attribute("r").Value[1]));
                if (a == null || b == null) continue;
                var aa = a.Attribute("r").Value; a.SetAttributeValue("r", b.Attribute("r").Value); b.SetAttributeValue("r", aa);
                row.ReplaceNodes(cells.OrderBy(c => c.Attribute("r").Value.Length).ThenBy(c => c.Attribute("r").Value, StringComparer.Ordinal));
            }
        });
        var data = ExcelBalanceReader.Read(bytes, Baseline());
        Assert.That(data.Units[0].hp, Is.EqualTo(80)); Assert.That(data.Units[0].damage, Is.EqualTo(10));
    }

    [Test] public void ImportPreservesGuidAndSpriteDetectsStaleDataAndLeavesAssetsUntouchedOnInvalidExcel()
    {
        var folder = "Assets/__ExcelImportTest_" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", folder.Substring(7)); AssetDatabase.CreateFolder(folder, "Units");
        var source = folder + "/balance.xlsx";
        var old = Baseline(); var asset = ScriptableObject.CreateInstance<UnitDefinition>();
        asset.parameters = old["U01"].Copy();
        var sprite = AssetDatabase.LoadAssetAtPath<UnitDefinition>("Assets/GameData/Battle/Units/U01.asset").sprite;
        asset.sprite = sprite;
        var assetPath = folder + "/Units/U01.asset"; AssetDatabase.CreateAsset(asset, assetPath);
        // Legacy workbook needs behavior metadata for every existing ID, without copying numeric state into the reader.
        foreach (var pair in old.Where(p => p.Key != "U01"))
        { var def = ScriptableObject.CreateInstance<UnitDefinition>(); def.parameters = pair.Value.Copy(); AssetDatabase.CreateAsset(def, folder + "/Units/" + pair.Key + ".asset"); }
        var guid = AssetDatabase.AssetPathToGUID(assetPath);
        try
        {
            File.WriteAllBytes(source, Patch(Bytes(), x => Set(x, "E6", "81")));
            ExcelUnitImport.Apply(ExcelUnitImport.CreatePlan(source, folder));
            Assert.That(asset.parameters.hp, Is.EqualTo(81)); Assert.That(asset.sprite, Is.SameAs(sprite));
            Assert.That(AssetDatabase.AssetPathToGUID(assetPath), Is.EqualTo(guid));
            Assert.That(ExcelUnitImport.CheckSynchronized(source, folder), Is.Null);
            var assetTime = File.GetLastWriteTimeUtc(assetPath);
            ExcelUnitImport.Apply(ExcelUnitImport.CreatePlan(source, folder));
            Assert.That(File.GetLastWriteTimeUtc(assetPath), Is.EqualTo(assetTime), "重复导入不应重写未变化SO");
            asset.parameters.hp = 82; EditorUtility.SetDirty(asset);
            StringAssert.Contains("SO数值", ExcelUnitImport.CheckSynchronized(source, folder));
            ExcelUnitImport.Apply(ExcelUnitImport.CreatePlan(source, folder));
            File.WriteAllBytes(source, Patch(Bytes(), x => Set(x, "E6", "0")));
            Assert.Throws<FormatException>(() => ExcelUnitImport.CreatePlan(source, folder));
            Assert.That(asset.parameters.hp, Is.EqualTo(81));
            File.WriteAllBytes(source, Patch(Bytes(), x => Set(x, "E6", "83")));
            StringAssert.Contains("Excel已修改", ExcelUnitImport.CheckSynchronized(source, folder));
        }
        finally { AssetDatabase.DeleteAsset(folder); }
    }
    [Test] public void PreviewCannotCommitAfterWorkbookChanges()
    {
        var folder = "Assets/__ExcelPreviewTest_" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        var source = folder + "/balance.xlsx";
        try
        {
            File.WriteAllBytes(source, Bytes());
            // Main output folder supplies the current legacy behavior metadata, but Apply must reject before touching it.
            var plan = ExcelUnitImport.CreatePlan(source);
            var before = File.ReadAllBytes("Assets/GameData/Battle/Units/U01.asset");
            File.WriteAllBytes(source, Patch(Bytes(), x => Set(x, "E6", "81")));
            Assert.Throws<InvalidOperationException>(() => ExcelUnitImport.Apply(plan));
            CollectionAssert.AreEqual(before, File.ReadAllBytes("Assets/GameData/Battle/Units/U01.asset"));
        }
        finally { AssetDatabase.DeleteAsset(folder); }
    }
    [Test] public void BuildGuardRejectsUnsynchronizedConfiguration()
    {
        Assert.That(ExcelUnitImport.CheckSynchronized("Assets/nonexistent-balance.xlsx"), Is.Not.Null);
    }
    [Test] public void FreshWorkbookAutomaticallyCreatesAllSoAssetsAndCatalog()
    {
        var folder = "Assets/__ExcelFreshTest_" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        var source = folder + "/balance.xlsx";
        try
        {
            File.WriteAllBytes(source, WithBehaviorColumns());
            var plan = ExcelUnitImport.CreatePlan(source, folder);
            Assert.That(plan.Created, Is.EqualTo(20));
            ExcelUnitImport.Apply(plan);
            var catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(folder + "/UnitCatalog.asset");
            Assert.That(catalog.units.Length, Is.EqualTo(20));
            Assert.That(catalog.Get("U01").parameters.hp, Is.EqualTo(80));
            Assert.That(catalog.units.All(u => u.sprite != null), Is.True);
            Assert.That(ExcelUnitImport.CheckSynchronized(source, folder), Is.Null);
        }
        finally { AssetDatabase.DeleteAsset(folder); }
    }
    [Test] public void FailedCommitRestoresSoGuidCatalogAndGeneratedFiles()
    {
        var folder = "Assets/__ExcelRollbackTest_" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        var source = folder + "/balance.xlsx";
        try
        {
            File.WriteAllBytes(source, WithBehaviorColumns());
            ExcelUnitImport.Apply(ExcelUnitImport.CreatePlan(source, folder));
            var unitPath = folder + "/Units/U01.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UnitDefinition>(unitPath);
            var guid = AssetDatabase.AssetPathToGUID(unitPath);
            var csv = File.ReadAllBytes(folder + "/units.csv");
            var stamp = File.ReadAllBytes(folder + "/ExcelImportState.json");
            File.WriteAllBytes(source, Patch(WithBehaviorColumns(), x => Set(x, "E6", "81")));
            // Fail the last file write after SO and CSV writes have already succeeded.
            Directory.CreateDirectory(folder + "/ExcelImportState.json.excel-tmp");
            Assert.Catch(() => ExcelUnitImport.Apply(ExcelUnitImport.CreatePlan(source, folder)));
            Assert.That(asset.parameters.hp, Is.EqualTo(80));
            Assert.That(AssetDatabase.AssetPathToGUID(unitPath), Is.EqualTo(guid));
            Assert.That(AssetDatabase.LoadAssetAtPath<UnitCatalog>(folder + "/UnitCatalog.asset").units.Length, Is.EqualTo(20));
            CollectionAssert.AreEqual(csv, File.ReadAllBytes(folder + "/units.csv"));
            CollectionAssert.AreEqual(stamp, File.ReadAllBytes(folder + "/ExcelImportState.json"));
        }
        finally { AssetDatabase.DeleteAsset(folder); }
    }
}
