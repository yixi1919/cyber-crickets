using System.Collections.Generic;
using UnityEngine;

/// <summary>Small central diagnostic buffer for an in-game debug console or crash report.</summary>
public sealed class GameLog : MonoBehaviour
{
    private const int Capacity = 200;
    private readonly Queue<string> entries = new Queue<string>();
    public IEnumerable<string> Entries { get { return entries; } }

    private void OnEnable() { Application.logMessageReceived += Capture; }
    private void OnDisable() { Application.logMessageReceived -= Capture; }
    private void Capture(string condition, string stackTrace, LogType type)
    {
        if (entries.Count >= Capacity) entries.Dequeue();
        entries.Enqueue("[" + type + "] " + condition);
    }
}
