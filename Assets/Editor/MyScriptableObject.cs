using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "MMData", menuName = "ScriptableObjects/MMData")]
public class MyScriptableObject : ScriptableObject
{
    // 存储CSV文件的四列数据
    public List<string> myStringList = new List<string>();
    public List<string> myStringList1 = new List<string>();
    public List<string> myStringList2 = new List<string>();
    public List<string> myStringList3 = new List<string>();
    public List<string> myStringList4 = new List<string>();
}