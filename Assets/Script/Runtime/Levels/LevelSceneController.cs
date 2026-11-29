using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Activates exactly one small-level room inside a shared chapter scene.</summary>
public sealed class LevelSceneController : MonoBehaviour
{
    [Serializable]
    private sealed class LevelRoom
    {
        public string levelId;
        [Tooltip("Root containing this small level's map, enemies, spawn points and triggers.")]
        public GameObject root;
    }

    [SerializeField] private string chapterId;
    [SerializeField] private LevelRoom[] rooms = Array.Empty<LevelRoom>();
    [Tooltip("Used when this chapter scene is played directly in the Editor.")]
    [SerializeField] private string editorFallbackLevelId;

    public string ActiveLevelId { get; private set; }
    private IDisposable levelSelectedSubscription;

    private void OnEnable()
    {
        if (GameBootstrap.Instance != null)
            levelSelectedSubscription = GameBootstrap.Instance.Events
                .Subscribe<LevelSelectedEvent>(OnLevelSelected);
    }

    private void OnDisable()
    {
        levelSelectedSubscription?.Dispose();
        levelSelectedSubscription = null;
    }

    private void Start()
    {
        var levels = GameBootstrap.Instance?.Levels;
        var selectedLevelId = levels != null &&
                              levels.HasSelection &&
                              levels.SelectedChapterId == chapterId
            ? levels.SelectedLevelId
            : editorFallbackLevelId;

        if (!ActivateRoom(selectedLevelId))
            Debug.LogError(
                $"Scene '{SceneManager.GetActiveScene().name}' has no room for '{chapterId}/{selectedLevelId}'.",
                this);
    }

    public bool ActivateRoom(string levelId)
    {
        LevelRoom selected = null;
        foreach (var room in rooms)
        {
            if (room == null || room.root == null) continue;
            var matches = string.Equals(room.levelId, levelId, StringComparison.Ordinal);
            room.root.SetActive(matches);
            if (matches) selected = room;
        }

        ActiveLevelId = selected != null ? selected.levelId : null;
        return selected != null;
    }

    private void OnLevelSelected(LevelSelectedEvent message)
    {
        if (!string.Equals(message.ChapterId, chapterId, StringComparison.Ordinal)) return;
        if (!string.Equals(message.SceneName, SceneManager.GetActiveScene().name,
                StringComparison.Ordinal)) return;
        if (!ActivateRoom(message.LevelId))
            Debug.LogError($"No room is configured for '{chapterId}/{message.LevelId}'.", this);
    }
}
