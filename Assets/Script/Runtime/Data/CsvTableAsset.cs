using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "CsvTable", menuName = "Game/Data/Csv Table")]
public sealed class CsvTableAsset : ScriptableObject
{
    [Serializable]
    public class Row { public List<string> cells = new(); }

    public List<string> headers = new();
    public List<Row> rows = new();
}
