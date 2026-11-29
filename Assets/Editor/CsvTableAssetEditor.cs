using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CsvTableAsset))]
public sealed class CsvTableAssetEditor : Editor
{
    private TextAsset source;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        source = (TextAsset)EditorGUILayout.ObjectField("CSV source", source, typeof(TextAsset), false);
        using (new EditorGUI.DisabledScope(source == null))
        {
            if (GUILayout.Button("Import CSV")) Import((CsvTableAsset)target, source.text);
        }
    }

    private static void Import(CsvTableAsset table, string csv)
    {
        var parsed = Parse(csv);
        Undo.RecordObject(table, "Import CSV table");
        table.headers.Clear();
        table.rows.Clear();
        if (parsed.Count > 0) table.headers.AddRange(parsed[0]);
        for (var i = 1; i < parsed.Count; i++) table.rows.Add(new CsvTableAsset.Row { cells = parsed[i] });
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }

    // Supports quoted commas, escaped quotes and Windows/macOS line endings.
    private static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>> { new List<string>() };
        var cell = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '"' && quoted && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
            else if (c == '"') quoted = !quoted;
            else if (c == ',' && !quoted) { rows[rows.Count - 1].Add(cell.ToString()); cell.Length = 0; }
            else if ((c == '\n' || c == '\r') && !quoted)
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                rows[rows.Count - 1].Add(cell.ToString()); cell.Length = 0;
                rows.Add(new List<string>());
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || rows[rows.Count - 1].Count > 0) rows[rows.Count - 1].Add(cell.ToString());
        else rows.RemoveAt(rows.Count - 1);
        return rows;
    }
}
