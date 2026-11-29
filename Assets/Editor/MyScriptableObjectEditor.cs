using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System.Text;

[CustomEditor(typeof(MyScriptableObject))]
public class MyScriptableObjectEditor : Editor
{
    private string csvFilePath = "文件名";

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        MyScriptableObject myScriptableObject = (MyScriptableObject)target;
        csvFilePath = EditorGUILayout.TextField("CSV 文件路径 (Resources 下):", csvFilePath);

        //Debug.Log(csvFilePath);
        if (GUILayout.Button("从 CSV 导入数据"))
        {
            bool success = ImportDataFromCSV(myScriptableObject, csvFilePath);

            if (success)
            {
                EditorUtility.SetDirty(myScriptableObject);
                EditorUtility.DisplayDialog("成功", "已从 CSV 导入 " + myScriptableObject.myStringList.Count + " 条数据", "确定");
            }
            else
            {
                EditorUtility.DisplayDialog("错误", "无法从 CSV 文件导入数据，请检查文件路径和格式", "确定");
            }
        }
    }


    private void ProcessCsvContent(MyScriptableObject scriptableObject, string content)
    {

        string[] lines_ = content.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
        scriptableObject.myStringList.AddRange(lines_);


        // 1. 先清空原有列表数据，避免重复导入叠加
        scriptableObject.myStringList1.Clear();
        scriptableObject.myStringList2.Clear();
        scriptableObject.myStringList3.Clear();
        scriptableObject.myStringList4.Clear();

        // 2. 按换行符分割所有行（过滤空行，处理Windows/macOS不同换行符）
        string[] lines = content.Split(new[] { "\r\n", "\n", "\r" }, System.StringSplitOptions.RemoveEmptyEntries);

        // 3. 遍历每一行（跳过表头，若CSV无表头可删除此判断）
        for (int i = 0; i < lines.Length; i++)
        {
            // 跳过第一行表头（如果CSV有表头的话，不需要则注释这行）
            if (i == 0) continue;

            string line = lines[i].Trim(); // 去除行首尾空格/制表符
            if (string.IsNullOrEmpty(line)) continue; // 跳过空行

            // 4. 按逗号分割列（基础CSV分割，若单元格包含逗号需用更复杂的解析逻辑）
            string[] columns = line.Split(',');

            // 5. 分别存入对应列表（判断列索引是否存在，避免数组越界报错）
            // 第一列存入myStringList1
            if (columns.Length >= 1 && !string.IsNullOrEmpty(columns[0].Trim()))
            {
                scriptableObject.myStringList1.Add(columns[0].Trim());
            }

            // 第二列存入myStringList2
            if (columns.Length >= 2 && !string.IsNullOrEmpty(columns[1].Trim()))
            {
                scriptableObject.myStringList2.Add(columns[1].Trim());
            }

            if (columns.Length >= 3 && !string.IsNullOrEmpty(columns[2].Trim()))
            {
                scriptableObject.myStringList3.Add(columns[2].Trim());
            }
            if (columns.Length >= 4 && !string.IsNullOrEmpty(columns[3].Trim()))
            {
                scriptableObject.myStringList4.Add(columns[3].Trim());
            }

            //int x_ = int.Parse("114514");
            
        }
    




}

    private bool ImportDataFromCSV(MyScriptableObject scriptableObject, string filePath)
    {
        scriptableObject.myStringList.Clear();

        string fullPath = Path.Combine(Application.dataPath, "Resources", filePath + ".csv");

        if (!File.Exists(fullPath))
        {
            TextAsset csvAsset = Resources.Load<TextAsset>(filePath);
            if (csvAsset == null)
            {
                Debug.LogError("无法找到 CSV 文件: " + filePath);
                return false;
            }

            ProcessCsvContent(scriptableObject, csvAsset.text);
            return true;
        }

        try
        {
            // 尝试检测文件编码
            Encoding encoding = DetectEncoding(fullPath);

            using (StreamReader reader = new StreamReader(fullPath, encoding))
            {
                string csvContent = reader.ReadToEnd();
                ProcessCsvContent(scriptableObject, csvContent);
                return true;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("处理 CSV 文件时出错: " + e.Message);
            return false;
        }
    }

    private Encoding DetectEncoding(string filePath)
    {
        // 简单的编码检测实现
        byte[] buffer = new byte[5];

        using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
        {
            fs.Read(buffer, 0, 5);
            fs.Close();
        }

        // 检测 UTF-8 BOM
        if (buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
            return Encoding.UTF8;

        // 检测 UTF-16 LE
        if (buffer[0] == 0xFF && buffer[1] == 0xFE)
            return Encoding.Unicode;

        // 检测 UTF-16 BE
        if (buffer[0] == 0xFE && buffer[1] == 0xFF)
            return Encoding.BigEndianUnicode;

        // 默认返回 GB2312（适用于中文 Windows）
        return Encoding.GetEncoding("GB2312");
    }



}
