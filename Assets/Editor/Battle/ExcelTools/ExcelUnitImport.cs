using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CyberCrickets.Battle;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CyberCrickets.ExcelTools
{
    [FilePath("ProjectSettings/CyberCricketsExcelImport.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class ExcelImportSettings : ScriptableSingleton<ExcelImportSettings>
    {
        public string workbookPath = "Assets/赛博斗蛐蛐_数值平衡表.xlsx";
        public void Store() => Save(true);
    }
    [Serializable] public sealed class ExcelImportStamp
    {
        public int schemaVersion = 1;
        public string toolVersion = ExcelUnitImport.ToolVersion;
        public string sourcePath, sourceHash, dataHash, importedUtc;
        public string[] unitIds;
    }
    public sealed class ExcelImportPlan
    {
        public string SourcePath, SourceHash, DataFolder;
        public ExcelBalanceData Data;
        public readonly List<string> Changes = new List<string>();
        public readonly List<string> Removed = new List<string>();
        public int Created, Updated, Unchanged;
        public override string ToString() => "新增 " + Created + "，更新 " + Updated + "，不变 " + Unchanged + "，移出目录 " + Removed.Count;
    }

    public static class ExcelUnitImport
    {
        public const string ToolVersion = "excel-import-1.0";
        public const string DefaultDataFolder = "Assets/GameData/Battle";
        public const string MenuPath = "Cyber Crickets/Excel/一键导入 Excel → SO";
        private const string StampName = "ExcelImportState.json";
        private static string Root => Directory.GetParent(Application.dataPath).FullName;

        [MenuItem(MenuPath)]
        public static void ImportDefault()
        {
            try { var plan = CreatePlan(ExcelImportSettings.instance.workbookPath); Apply(plan); Debug.Log("[Excel→SO] " + plan + "\n" + string.Join("\n", plan.Data.Warnings)); }
            catch (Exception e) { Debug.LogError("[Excel→SO] 导入失败，未提交配置：" + e.Message); }
        }
        [MenuItem(MenuPath, true)]
        private static bool CanImport() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        // Public batch entry: Unity -batchmode -executeMethod CyberCrickets.ExcelTools.ExcelUnitImport.ImportBatch
        public static void ImportBatch()
        {
            try { Apply(CreatePlan(ExcelImportSettings.instance.workbookPath)); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }
        public static ExcelImportPlan CreatePlan(string sourcePath, string dataFolder = DefaultDataFolder)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出Play再导入配置。");
            sourcePath = ProjectPath(sourcePath, ".xlsx");
            dataFolder = ProjectPath(dataFolder, null).TrimEnd('/');
            if (!dataFolder.StartsWith("Assets/", StringComparison.Ordinal)) throw new ArgumentException("SO输出目录必须位于Assets内。");
            // One immutable snapshot prevents Excel save races while reading multiple sheets.
            byte[] bytes;
            using (var stream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var memory = new MemoryStream()) { stream.CopyTo(memory); bytes = memory.ToArray(); }
            var existing = new Dictionary<string, UnitParameters>();
            var folder = dataFolder + "/Units";
            if (AssetDatabase.IsValidFolder(folder))
                foreach (var guid in AssetDatabase.FindAssets("t:UnitDefinition", new[] { folder }))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<UnitDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null && asset.parameters != null)
                    {
                        if (existing.ContainsKey(asset.parameters.unitId)) throw new InvalidOperationException("SO中存在重复ID：" + asset.parameters.unitId);
                        existing.Add(asset.parameters.unitId, asset.parameters);
                    }
                }
            var data = ExcelBalanceReader.Read(bytes, existing);
            var plan = new ExcelImportPlan { SourcePath = sourcePath, SourceHash = Hash(bytes), DataFolder = dataFolder, Data = data };
            if (dataFolder == DefaultDataFolder)
            {
                // Current gameplay requires these twenty IDs. Removing one would break preparation.
                foreach (var id in BattleSession.AllIds)
                    if (!data.Units.Any(u => u.unitId == id)) throw new FormatException("当前游戏必须保留兵种" + id + "；不能从表中移除。");
                if (data.Units.Any(u => !BattleSession.AllIds.Contains(u.unitId)))
                    data.Warnings.Add("额外ID可以生成SO，但当前选兵界面仍使用固定二十个ID，新兵种显示需另接入游戏。");
            }
            foreach (var unit in data.Units)
            {
                var path = folder + "/" + unit.unitId + ".asset";
                var obj = AssetDatabase.LoadMainAssetAtPath(path);
                if (obj != null && !(obj is UnitDefinition)) throw new InvalidOperationException("资源类型冲突：" + path);
                var old = obj as UnitDefinition;
                if (old == null) { plan.Created++; plan.Changes.Add(unit.unitId + "：新增"); }
                else if (JsonUtility.ToJson(old.parameters) == JsonUtility.ToJson(unit)) plan.Unchanged++;
                else
                {
                    plan.Updated++;
                    var fields = typeof(UnitParameters).GetFields().Where(f => f.Name != "skillParameters" &&
                        !Equals(f.GetValue(old.parameters), f.GetValue(unit))).Select(f => f.Name + ": " +
                        Convert.ToString(f.GetValue(old.parameters), System.Globalization.CultureInfo.InvariantCulture) + " → " +
                        Convert.ToString(f.GetValue(unit), System.Globalization.CultureInfo.InvariantCulture)).ToList();
                    if (JsonUtility.ToJson(old.parameters).Contains("skillParameters") &&
                        !SkillEqual(old.parameters, unit)) fields.Add("技能参数更新");
                    plan.Changes.Add(unit.unitId + "：" + string.Join("；", fields));
                }
                if (old == null || old.sprite == null)
                    if (SpriteFor(unit.unitId) == null) data.Warnings.Add(unit.unitId + "缺少唯一匹配的Sprite，请在生成的SO中指定。");
            }
            var catalogPath = dataFolder + "/UnitCatalog.asset";
            var catalogObj = AssetDatabase.LoadMainAssetAtPath(catalogPath);
            if (catalogObj != null && !(catalogObj is UnitCatalog)) throw new InvalidOperationException("资源类型冲突：" + catalogPath);
            var catalog = catalogObj as UnitCatalog;
            if (catalog != null)
                foreach (var old in catalog.units)
                    if (old != null && !data.Units.Any(u => u.unitId == old.parameters.unitId))
                    { plan.Removed.Add(old.parameters.unitId); plan.Changes.Add(old.parameters.unitId + "：移出Catalog，保留原SO文件"); }
            return plan;
        }

        public static void Apply(ExcelImportPlan plan)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play期间不能提交配置。");
            if (Hash(File.ReadAllBytes(plan.SourcePath)) != plan.SourceHash) throw new InvalidOperationException("Excel在预览后发生变化，请重新校验。");
            // Revalidate at commit time: callers cannot mutate a stale plan to bypass the parser.
            var fresh = CreatePlan(plan.SourcePath, plan.DataFolder);
            if (DataHash(fresh.Data.Units) != DataHash(plan.Data.Units)) throw new InvalidOperationException("导入预览已过期，请重新校验。");
            plan = fresh;
            EnsureFolder(plan.DataFolder + "/Units");
            var definitions = new List<UnitDefinition>(); var created = new List<string>();
            var snapshots = new Dictionary<UnityEngine.Object, string>();
            var files = new[] { plan.DataFolder + "/units.csv", plan.DataFolder + "/skills.csv", plan.DataFolder + "/" + StampName };
            var previous = files.ToDictionary(p => p, p => File.Exists(p) ? File.ReadAllBytes(p) : null);
            Undo.IncrementCurrentGroup();
            var undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Excel → SO");
            try
            {
                foreach (var unit in plan.Data.Units)
                {
                    var path = plan.DataFolder + "/Units/" + unit.unitId + ".asset";
                    var asset = AssetDatabase.LoadAssetAtPath<UnitDefinition>(path);
                    if (asset != null && JsonUtility.ToJson(asset.parameters) == JsonUtility.ToJson(unit) &&
                        (asset.sprite != null || SpriteFor(unit.unitId) == null))
                    { definitions.Add(asset); continue; }
                    if (asset == null)
                    {
                        asset = ScriptableObject.CreateInstance<UnitDefinition>();
                        AssetDatabase.CreateAsset(asset, path); created.Add(path); Undo.RegisterCreatedObjectUndo(asset, "Excel → SO");
                    }
                    else { snapshots[asset] = EditorJsonUtility.ToJson(asset); Undo.RecordObject(asset, "Excel → SO"); }
                    asset.parameters = unit.Copy();
                    if (asset.sprite == null) asset.sprite = SpriteFor(unit.unitId);
                    EditorUtility.SetDirty(asset); definitions.Add(asset);
                }
                var catalogPath = plan.DataFolder + "/UnitCatalog.asset";
                var catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(catalogPath);
                if (catalog == null)
                {
                    catalog = ScriptableObject.CreateInstance<UnitCatalog>(); AssetDatabase.CreateAsset(catalog, catalogPath);
                    created.Add(catalogPath); Undo.RegisterCreatedObjectUndo(catalog, "Excel → SO");
                }
                else if (!catalog.units.SequenceEqual(definitions))
                { snapshots[catalog] = EditorJsonUtility.ToJson(catalog); Undo.RecordObject(catalog, "Excel → SO"); }
                if (!catalog.units.SequenceEqual(definitions))
                { catalog.units = definitions.ToArray(); EditorUtility.SetDirty(catalog); }
                foreach (var asset in definitions) AssetDatabase.SaveAssetIfDirty(asset);
                AssetDatabase.SaveAssetIfDirty(catalog);
                Write(files[0], plan.Data.UnitsCsv); Write(files[1], plan.Data.SkillsCsv);
                var stamp = new ExcelImportStamp { sourcePath = plan.SourcePath, sourceHash = plan.SourceHash,
                    dataHash = DataHash(plan.Data.Units), importedUtc = DateTime.UtcNow.ToString("o"),
                    unitIds = plan.Data.Units.Select(u => u.unitId).ToArray() };
                Write(files[2], JsonUtility.ToJson(stamp, true) + "\n");
                foreach (var path in files) AssetDatabase.ImportAsset(path);
                Undo.CollapseUndoOperations(undo);
            }
            catch
            {
                // Preserve GUIDs and references; restore existing assets if a write fails.
                foreach (var pair in snapshots)
                { EditorJsonUtility.FromJsonOverwrite(pair.Value, pair.Key); EditorUtility.SetDirty(pair.Key); AssetDatabase.SaveAssetIfDirty(pair.Key); }
                foreach (var path in created) AssetDatabase.DeleteAsset(path);
                foreach (var pair in previous)
                    if (pair.Value == null) { if (File.Exists(pair.Key)) File.Delete(pair.Key); AssetDatabase.ImportAsset(pair.Key); }
                    else { File.WriteAllBytes(pair.Key, pair.Value); AssetDatabase.ImportAsset(pair.Key); }
                throw;
            }
        }

        public static string CheckSynchronized(string sourcePath, string dataFolder = DefaultDataFolder)
        {
            try
            {
                var plan = CreatePlan(sourcePath, dataFolder);
                var path = plan.DataFolder + "/" + StampName;
                if (!File.Exists(path)) return "尚未执行Excel导入，请使用「" + MenuPath + "」。";
                var stamp = JsonUtility.FromJson<ExcelImportStamp>(File.ReadAllText(path));
                if (stamp == null || stamp.schemaVersion != 1 || stamp.toolVersion != ToolVersion) return "导入记录版本过期，请重新导入。";
                if (stamp.sourcePath != plan.SourcePath || stamp.sourceHash != plan.SourceHash) return "Excel已修改或来源已更换，请重新导入。";
                var catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(plan.DataFolder + "/UnitCatalog.asset");
                if (catalog == null || catalog.units.Any(u => u == null)) return "Catalog缺失或引用损坏。";
                if (!catalog.units.Select(u => u.parameters.unitId).SequenceEqual(stamp.unitIds)) return "Catalog兵种集合或顺序已变更，请重新导入。";
                var actual = DataHash(catalog.units.Select(u => u.parameters));
                if (actual != stamp.dataHash || actual != DataHash(plan.Data.Units)) return "SO数值与Excel不一致，请重新导入；数值请在Excel中编辑。";
                if (File.ReadAllText(plan.DataFolder + "/units.csv") != plan.Data.UnitsCsv ||
                    File.ReadAllText(plan.DataFolder + "/skills.csv") != plan.Data.SkillsCsv) return "生成的CSV被修改，请重新导入Excel。";
                return null;
            }
            catch (Exception e) { return "Excel配置校验失败：" + e.Message; }
        }
        public static string DataHash(IEnumerable<UnitParameters> units)
            => Hash(Encoding.UTF8.GetBytes(string.Join("\n", units.Select(u => JsonUtility.ToJson(u)))));
        private static bool SkillEqual(UnitParameters a, UnitParameters b)
            => a.skillParameters.Select(p => p.field + "=" + p.value.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
                .SequenceEqual(b.skillParameters.Select(p => p.field + "=" + p.value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
        private static Sprite SpriteFor(string id)
        {
            var guids = AssetDatabase.FindAssets(id + "_ t:Sprite", new[] { "Assets/Sprite/CyberCrickets_v01/Units" });
            return guids.Length == 1 ? AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
        }
        private static string Hash(byte[] bytes)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        private static string ProjectPath(string path, string extension)
        {
            var absolute = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(Root, path));
            var prefix = Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!absolute.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("路径必须位于当前Unity工程中。");
            if (extension != null && !absolute.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("只支持.xlsx工作簿。");
            return absolute.Substring(prefix.Length).Replace('\\', '/');
        }
        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = folder.Substring(0, folder.LastIndexOf('/')); EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(folder.LastIndexOf('/') + 1));
        }
        private static void Write(string path, string content)
        {
            if (File.Exists(path) && File.ReadAllText(path) == content) return;
            var temp = path + ".excel-tmp"; File.WriteAllText(temp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }

    public sealed class ExcelImportBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;
        public void OnPreprocessBuild(BuildReport report)
        {
            var error = ExcelUnitImport.CheckSynchronized(ExcelImportSettings.instance.workbookPath);
            if (error != null) throw new BuildFailedException(error);
        }
    }
}
