using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "LevelCatalog", menuName = "Game/Levels/Level Catalog")]
public sealed class LevelCatalog : ScriptableObject
{
    [Serializable]
    public sealed class LevelDefinition
    {
        [Tooltip("Unique within its chapter, for example 1-1 or tutorial-move.")]
        public string levelId;
        [Tooltip("Localization key used by level-selection UI.")]
        public string displayNameKey;
        public bool unlockedByDefault = true;
    }

    [Serializable]
    public sealed class ChapterDefinition
    {
        [Tooltip("Stable ID, for example tutorial, chapter-1 or chapter-2.")]
        public string chapterId;
        [Tooltip("Localization key used by chapter-selection UI.")]
        public string displayNameKey;
        [Tooltip("Every level in this chapter shares this Unity scene.")]
        public string sceneName;
        public List<LevelDefinition> levels = new();
    }

    public List<ChapterDefinition> chapters = new();

    public bool TryFind(string chapterId, string levelId,
        out ChapterDefinition chapter, out LevelDefinition level)
    {
        chapter = null;
        level = null;
        foreach (var candidateChapter in chapters)
        {
            if (candidateChapter == null ||
                !string.Equals(candidateChapter.chapterId, chapterId, StringComparison.Ordinal))
                continue;

            chapter = candidateChapter;
            foreach (var candidateLevel in candidateChapter.levels)
                if (candidateLevel != null &&
                    string.Equals(candidateLevel.levelId, levelId, StringComparison.Ordinal))
                {
                    level = candidateLevel;
                    return true;
                }
            return false;
        }
        return false;
    }

    public bool TryGetNext(string chapterId, string levelId,
        out ChapterDefinition nextChapter, out LevelDefinition nextLevel)
    {
        nextChapter = null;
        nextLevel = null;
        for (var chapterIndex = 0; chapterIndex < chapters.Count; chapterIndex++)
        {
            var chapter = chapters[chapterIndex];
            if (chapter == null ||
                !string.Equals(chapter.chapterId, chapterId, StringComparison.Ordinal))
                continue;

            for (var levelIndex = 0; levelIndex < chapter.levels.Count; levelIndex++)
            {
                var level = chapter.levels[levelIndex];
                if (level == null ||
                    !string.Equals(level.levelId, levelId, StringComparison.Ordinal))
                    continue;

                if (levelIndex + 1 < chapter.levels.Count)
                {
                    nextChapter = chapter;
                    nextLevel = chapter.levels[levelIndex + 1];
                    return nextLevel != null;
                }

                for (var nextChapterIndex = chapterIndex + 1;
                     nextChapterIndex < chapters.Count;
                     nextChapterIndex++)
                {
                    var candidate = chapters[nextChapterIndex];
                    if (candidate == null || candidate.levels.Count == 0) continue;
                    nextChapter = candidate;
                    nextLevel = candidate.levels[0];
                    return nextLevel != null;
                }
                return false;
            }
            return false;
        }
        return false;
    }

    private void OnValidate()
    {
        var chapterIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var chapter in chapters)
        {
            if (chapter == null) continue;
            if (string.IsNullOrWhiteSpace(chapter.chapterId))
                Debug.LogWarning("LevelCatalog contains a chapter without an ID.", this);
            else if (!chapterIds.Add(chapter.chapterId))
                Debug.LogWarning($"Duplicate chapter ID: {chapter.chapterId}", this);

            var levelIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var level in chapter.levels)
                if (level == null || string.IsNullOrWhiteSpace(level.levelId))
                    Debug.LogWarning($"Chapter '{chapter.chapterId}' contains a level without an ID.", this);
                else if (!levelIds.Add(level.levelId))
                    Debug.LogWarning($"Duplicate level ID '{level.levelId}' in chapter '{chapter.chapterId}'.", this);
        }
    }
}
