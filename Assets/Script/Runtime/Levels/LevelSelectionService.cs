using UnityEngine;

public readonly struct LevelSelectedEvent
{
    public readonly string ChapterId;
    public readonly string LevelId;
    public readonly string SceneName;

    public LevelSelectedEvent(string chapterId, string levelId, string sceneName)
    {
        ChapterId = chapterId;
        LevelId = levelId;
        SceneName = sceneName;
    }
}

public readonly struct LevelCompletedEvent
{
    public readonly string ChapterId;
    public readonly string LevelId;

    public LevelCompletedEvent(string chapterId, string levelId)
    {
        ChapterId = chapterId;
        LevelId = levelId;
    }
}

public readonly struct CampaignCompletedEvent { }

/// <summary>Owns the selected small level while its chapter scene is loading.</summary>
public sealed class LevelSelectionService : MonoBehaviour
{
    private const string CatalogResourceKey = "LevelCatalog";

    public LevelCatalog Catalog { get; private set; }
    public string SelectedChapterId { get; private set; }
    public string SelectedLevelId { get; private set; }
    public bool HasSelection =>
        !string.IsNullOrWhiteSpace(SelectedChapterId) &&
        !string.IsNullOrWhiteSpace(SelectedLevelId);

    private void Awake()
    {
        Catalog = GameBootstrap.Instance.Assets.Load<LevelCatalog>(CatalogResourceKey);
        if (Catalog == null)
            Debug.LogWarning("Missing Resources/LevelCatalog.asset. Create it via Game/Levels/Level Catalog.");
    }

    public bool Enter(string chapterId, string levelId)
    {
        if (Catalog == null)
        {
            Debug.LogError("Cannot enter a level without LevelCatalog.");
            return false;
        }

        if (!Catalog.TryFind(chapterId, levelId, out var chapter, out _))
        {
            Debug.LogError($"Unknown level selection: {chapterId}/{levelId}.", Catalog);
            return false;
        }

        if (string.IsNullOrWhiteSpace(chapter.sceneName))
        {
            Debug.LogError($"Chapter '{chapterId}' has no scene name.", Catalog);
            return false;
        }

        SelectedChapterId = chapterId;
        SelectedLevelId = levelId;
        GameBootstrap.Instance.Events.Publish(
            new LevelSelectedEvent(chapterId, levelId, chapter.sceneName));
        GameBootstrap.Instance.UI.CloseAll();
        return GameBootstrap.Instance.Scenes.Load(chapter.sceneName) != null;
    }

    public bool TryGetCurrent(out LevelCatalog.ChapterDefinition chapter,
        out LevelCatalog.LevelDefinition level)
    {
        chapter = null;
        level = null;
        return Catalog != null && HasSelection &&
               Catalog.TryFind(SelectedChapterId, SelectedLevelId, out chapter, out level);
    }

    public bool HasNextLevel()
    {
        return Catalog != null && HasSelection &&
               Catalog.TryGetNext(SelectedChapterId, SelectedLevelId, out _, out _);
    }

    public bool RestartCurrent()
    {
        return HasSelection && Enter(SelectedChapterId, SelectedLevelId);
    }

    /// <summary>
    /// Completes the current level. A level in the same chapter switches room
    /// without reloading; the first level of the next chapter loads its scene.
    /// </summary>
    public bool CompleteAndEnterNext()
    {
        if (!TryGetCurrent(out var currentChapter, out var currentLevel))
        {
            Debug.LogError("Cannot complete a level because there is no valid current selection.");
            return false;
        }

        GameBootstrap.Instance.Events.Publish(
            new LevelCompletedEvent(currentChapter.chapterId, currentLevel.levelId));

        if (!Catalog.TryGetNext(currentChapter.chapterId, currentLevel.levelId,
                out var nextChapter, out var nextLevel))
        {
            GameBootstrap.Instance.Events.Publish(new CampaignCompletedEvent());
            return false;
        }

        SelectedChapterId = nextChapter.chapterId;
        SelectedLevelId = nextLevel.levelId;
        GameBootstrap.Instance.Events.Publish(
            new LevelSelectedEvent(nextChapter.chapterId, nextLevel.levelId, nextChapter.sceneName));

        if (string.Equals(currentChapter.sceneName, nextChapter.sceneName,
                System.StringComparison.Ordinal))
            return true;

        GameBootstrap.Instance.UI.CloseAll();
        return GameBootstrap.Instance.Scenes.Load(nextChapter.sceneName) != null;
    }
}
