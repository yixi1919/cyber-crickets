using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Coordinates pause requests so one system cannot accidentally unpause another.</summary>
public sealed class PauseService : MonoBehaviour
{
    private readonly HashSet<object> owners = new HashSet<object>();
    public bool IsPaused { get { return owners.Count > 0; } }
    public event Action<bool> Changed;

    public void SetPaused(object owner, bool paused)
    {
        if (owner == null) throw new ArgumentNullException("owner");
        var wasPaused = IsPaused;
        if (paused) owners.Add(owner); else owners.Remove(owner);
        if (wasPaused == IsPaused) return;
        Time.timeScale = IsPaused ? 0f : 1f;
        if (Changed != null) Changed(IsPaused);
    }

    public void ClearAll()
    {
        owners.Clear();
        Time.timeScale = 1f;
        if (Changed != null) Changed(false);
    }
}
