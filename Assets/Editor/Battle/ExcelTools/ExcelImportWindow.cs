using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CyberCrickets.ExcelTools
{
    public sealed class ExcelImportWindow : EditorWindow
    {
        private ExcelImportPlan plan;
        private string message;
        private Vector2 scroll;
        [MenuItem("Cyber Crickets/Excel/导入预览与同步状态")]
        public static void Open() => GetWindow<ExcelImportWindow>("Excel → SO");
        private void OnGUI()
        {
            var settings = ExcelImportSettings.instance;
            EditorGUILayout.LabelField("数值平衡表 → 游戏配置", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("保存Excel后点击一键导入。数值在Excel中编辑，美术引用保留在SO中。", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            settings.workbookPath = EditorGUILayout.TextField("Excel文件", settings.workbookPath);
            if (EditorGUI.EndChangeCheck()) { settings.Store(); plan = null; message = null; }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("选择Excel"))
            {
                var path = EditorUtility.OpenFilePanel("选择工程中的数值平衡表", Application.dataPath, "xlsx");
                if (path.Length > 0)
                {
                    var root = Directory.GetParent(Application.dataPath).FullName.Replace('\\', '/') + "/";
                    path = path.Replace('\\', '/');
                    if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    { settings.workbookPath = path.Substring(root.Length); settings.Store(); plan = null; message = null; }
                    else message = "请先把Excel放入当前工程，再选择文件。";
                }
            }
            if (GUILayout.Button("打开Excel") && File.Exists(settings.workbookPath))
                EditorUtility.OpenWithDefaultApp(Path.GetFullPath(settings.workbookPath));
            EditorGUILayout.EndHorizontal();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("校验并预览变更"))
                    Run(() => { plan = ExcelUnitImport.CreatePlan(settings.workbookPath); message = plan.ToString(); });
                if (GUILayout.Button("一键导入 → SO"))
                    Run(() => { plan = ExcelUnitImport.CreatePlan(settings.workbookPath); ExcelUnitImport.Apply(plan); message = "导入完成：" + plan; });
                if (GUILayout.Button("检查同步状态"))
                    Run(() => message = ExcelUnitImport.CheckSynchronized(settings.workbookPath) ?? "Excel、SO和生成CSV已同步，可构建。");
                EditorGUILayout.EndHorizontal();
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (plan != null)
            {
                foreach (var warning in plan.Data.Warnings) EditorGUILayout.HelpBox(warning, MessageType.Warning);
                foreach (var change in plan.Changes) EditorGUILayout.LabelField(change, EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.EndScrollView();
        }
        private void Run(Action action)
        {
            try { action(); }
            catch (Exception e) { plan = null; message = "失败：" + e.Message; Debug.LogError("[Excel→SO] " + e.Message); }
        }
    }
}
