using System;
using System.IO;
using System.Collections.Generic;
using CyberCrickets.Battle;
using UnityEditor;
using UnityEngine;

public static class UnitDefinitionImporter
{
    public const string DataFolder = "Assets/GameData/Battle";
    public const string CatalogPath = DataFolder + "/UnitCatalog.asset";
    [MenuItem("Cyber Crickets/1 Import Excel balance table")]
    public static void ImportExcel() { CyberCrickets.ExcelTools.ExcelUnitImport.ImportDefault(); }
    [MenuItem("Cyber Crickets/Excel/Legacy/Import unit CSV tables")]
    public static void Import()
    {
        // Parse and validate the entire plan before touching any existing asset.
        var units = UnitCsvReader.Read(File.ReadAllText(DataFolder + "/units.csv"), File.ReadAllText(DataFolder + "/skills.csv"));
        var definitions = new List<UnitDefinition>();
        foreach (var unit in units)
        {
            var path = DataFolder + "/Units/" + unit.unitId + ".asset";
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing != null && !(existing is UnitDefinition)) throw new InvalidOperationException("Asset type conflict: " + path);
        }
        var existingCatalog = AssetDatabase.LoadMainAssetAtPath(CatalogPath);
        if (existingCatalog != null && !(existingCatalog is UnitCatalog)) throw new InvalidOperationException("Catalog asset type conflict.");
        Directory.CreateDirectory(DataFolder + "/Units"); AssetDatabase.Refresh();
        foreach (var unit in units)
        {
            var path = DataFolder + "/Units/" + unit.unitId + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<UnitDefinition>(path);
            if (definition == null) { definition = ScriptableObject.CreateInstance<UnitDefinition>(); AssetDatabase.CreateAsset(definition, path); }
            Undo.RecordObject(definition, "Import unit parameters"); definition.parameters = unit;
            if (definition.sprite == null)
            {
                var matches = AssetDatabase.FindAssets(unit.unitId + "_ t:Sprite", new[] { "Assets/Sprite/CyberCrickets_v01/Units" });
                if (matches.Length == 1) definition.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(matches[0]));
            }
            EditorUtility.SetDirty(definition); definitions.Add(definition);
        }
        var catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(CatalogPath);
        if (catalog == null) { catalog = ScriptableObject.CreateInstance<UnitCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
        Undo.RecordObject(catalog, "Import unit catalog"); catalog.units = definitions.ToArray(); EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets(); Debug.Log("[CyberCrickets] Imported " + definitions.Count + " validated definitions. Special skills are data only in phase 2.");
    }
}
