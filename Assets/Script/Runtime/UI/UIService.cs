using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Owns UI registrations and modal state. UI objects remain scene-owned unless marked Persistent.</summary>
public sealed class UIService : MonoBehaviour
{
    private sealed class PanelEntry
    {
        public GameObject panel;
        public UiLifetime lifetime;
        public bool pausesGame;
        public bool closeOnSceneChange;
        public bool allowCancelClose;
        public string exclusiveGroup;
        public UiPanel source;
    }

    private readonly Dictionary<string, PanelEntry> panels = new();
    private readonly List<string> stack = new();
    private readonly object pauseOwner = new();

    private void OnEnable() => SceneManager.activeSceneChanged += OnActiveSceneChanged;
    private void OnDisable() => SceneManager.activeSceneChanged -= OnActiveSceneChanged;

    private void Update()
    {
        // Global behavior: right-click closes only the foremost currently open UI.
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            TryCloseTopByCancel();
    }

    /// <summary>Registers a panel configured with UiPanel. Returns false for a duplicate persistent panel.</summary>
    public bool Register(UiPanel panel)
    {
        if (panel == null) return false;
        return RegisterInternal(panel.PanelId, panel.gameObject, panel.Lifetime, panel.PausesGame,
            panel.CloseOnSceneChange, panel.AllowCancelClose, panel.ExclusiveGroup, panel, panel.Lifetime == UiLifetime.Persistent);
    }

    /// <summary>Compatibility registration for existing scenes. Prefer adding UiPanel to new UI prefabs.</summary>
    public bool Register(string id, GameObject panel, UiLifetime lifetime = UiLifetime.Gameplay, bool pausesGame = false)
    {
        return RegisterInternal(id, panel, lifetime, pausesGame, true, !IsCancelLockedPanel(id), GetDefaultExclusiveGroup(id), null, lifetime == UiLifetime.Persistent);
    }

    public void Unregister(UiPanel panel)
    {
        if (panel != null) Unregister(panel.PanelId, panel);
    }

    public void Unregister(string id)
    {
        Unregister(id, null);
    }

    public bool IsRegistered(string id) => FindEntry(id) != null;
    public bool IsOpen(string id)
    {
        var entry = FindEntry(id);
        return entry != null && entry.panel.activeSelf;
    }

    /// <summary>Opens a panel without changing panels in other groups.</summary>
    public bool Open(string id, bool pauseGame = false)
    {
        var entry = FindEntry(id);
        if (entry == null) return false;
        if (!string.IsNullOrWhiteSpace(entry.exclusiveGroup)) return OpenInExclusiveGroup(id, pauseGame);
        return OpenInternal(id, pauseGame);
    }

    private bool OpenInternal(string id, bool pauseGame)
    {
        var entry = FindEntry(id);
        if (entry == null) return false;
        entry.panel.SetActive(true);
        stack.Remove(id);
        stack.Add(id);
        if (pauseGame) entry.pausesGame = true;
        RefreshPauseState();
        return true;
    }

    /// <summary>Opens one panel and closes only other panels in the same A/B/C group.</summary>
    public bool OpenExclusive(string id, bool pauseGame = false)
    {
        var entry = FindEntry(id);
        if (entry == null)  return false;
        if (!string.IsNullOrWhiteSpace(entry.exclusiveGroup)) return OpenInExclusiveGroup(id, pauseGame);
        CloseScope(entry.lifetime);
        return OpenInternal(id, pauseGame);
    }

    /// <summary>Opens a panel while closing all other panels in its cross-lifetime exclusive group.</summary>
    public bool OpenInExclusiveGroup(string id, bool pauseGame = false)
    {
        var entry = FindEntry(id);
        if (entry == null) return false;
        if (string.IsNullOrWhiteSpace(entry.exclusiveGroup)) return OpenExclusive(id, pauseGame);

        var ids = new List<string>();
        foreach (var pair in panels)
            if (pair.Key != id && pair.Value.exclusiveGroup == entry.exclusiveGroup) ids.Add(pair.Key);
        foreach (var otherId in ids) Close(otherId);
        return OpenInternal(id, pauseGame);
    }

    public void Close(string id)
    {
        var entry = FindEntry(id);
        if (entry == null) return;
        entry.panel.SetActive(false);
        stack.RemoveAll(value => value == id);
        RefreshPauseState();
    }

    public void CloseTop()
    {
        PurgeDestroyedEntries();
        if (stack.Count == 0) return;
        Close(stack[stack.Count - 1]);
    }

    public bool TryCloseTopByCancel()
    {
        PurgeDestroyedEntries();
        if (stack.Count == 0) return false;
        var id = stack[stack.Count - 1];
        var entry = FindEntry(id);
        if (entry == null || !entry.allowCancelClose) return false;
        Close(id);
        return true;
    }

    public void CloseScope(UiLifetime lifetime)
    {
        var ids = new List<string>();
        foreach (var pair in panels)
            if (pair.Value.panel != null && pair.Value.lifetime == lifetime) ids.Add(pair.Key);
        foreach (var id in ids) Close(id);
    }

    public void CloseAll()
    {
        var ids = new List<string>(panels.Keys);
        foreach (var id in ids) Close(id);
        stack.Clear();
        RefreshPauseState();
    }

    private bool RegisterInternal(string id, GameObject panel, UiLifetime lifetime, bool pausesGame,
        bool closeOnSceneChange, bool allowCancelClose, string exclusiveGroup, UiPanel source, bool rejectDuplicate)
    {
        if (string.IsNullOrWhiteSpace(id) || panel == null) return false;
        var existing = FindEntry(id);
        if (existing != null && existing.panel != panel)
        {
            if (rejectDuplicate && existing.lifetime == UiLifetime.Persistent) return false;
            Debug.LogWarning($"UI id '{id}' was registered twice. The newest scene panel replaces the old one.", panel);
            Unregister(id, existing.source);
        }

        panels[id] = new PanelEntry
        {
            panel = panel,
            lifetime = lifetime,
            pausesGame = pausesGame,
            closeOnSceneChange = closeOnSceneChange,
            allowCancelClose = allowCancelClose && !IsCancelLockedPanel(id),
            exclusiveGroup = string.IsNullOrWhiteSpace(exclusiveGroup) ? GetDefaultExclusiveGroup(id) : exclusiveGroup,
            source = source
        };
        return true;
    }

    private void Unregister(string id, UiPanel source)
    {
        var entry = FindEntry(id);
        if (entry == null || (source != null && entry.source != source)) return;
        stack.RemoveAll(value => value == id);
        panels.Remove(id);
        RefreshPauseState();
    }

    private PanelEntry FindEntry(string id)
    {
        if (!panels.TryGetValue(id, out var entry)) return null;
        if (entry.panel != null) return entry;
        panels.Remove(id);
        stack.RemoveAll(value => value == id);
        return null;
    }

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        PurgeDestroyedEntries();
        var ids = new List<string>();
        foreach (var pair in panels)
            if (pair.Value.closeOnSceneChange) ids.Add(pair.Key);
        foreach (var id in ids) Close(id);
    }

    private void PurgeDestroyedEntries()
    {
        var ids = new List<string>();
        foreach (var pair in panels)
            if (pair.Value.panel == null) ids.Add(pair.Key);
        foreach (var id in ids) Unregister(id, null);
    }

    private void RefreshPauseState()
    {
        PurgeDestroyedEntriesWithoutRefresh();
        var shouldPause = false;
        foreach (var id in stack)
        {
            var entry = FindEntry(id);
            if (entry != null && entry.pausesGame && entry.panel.activeSelf) { shouldPause = true; break; }
        }
        GameBootstrap.Instance?.Pause.SetPaused(pauseOwner, shouldPause);
    }

    private void PurgeDestroyedEntriesWithoutRefresh()
    {
        var ids = new List<string>();
        foreach (var pair in panels)
            if (pair.Value.panel == null) ids.Add(pair.Key);
        foreach (var id in ids) { panels.Remove(id); stack.RemoveAll(value => value == id); }
    }

    private static string GetDefaultExclusiveGroup(string id)
    {
        switch (id)
        {
            case "PauseMenu":
            case "Setting":
            case "Control":
            case "Controls":
            case "ExitConfirmation":
                return "SystemModal";
            default:
                return string.Empty;
        }
    }

    private static bool IsCancelLockedPanel(string id)
    {
        return id == "Control" || id == "Controls";
    }
}
