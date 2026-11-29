using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct SceneLoadProgress
{
    public string sceneName;
    public float progress;
    public bool completed;
}

/// <summary>Single entry point for asynchronous scene transitions and their observable progress.</summary>
public sealed class SceneService : MonoBehaviour
{
    public bool IsLoading { get; private set; }
    public event Action<SceneLoadProgress> ProgressChanged;
    public GameEventBus Events { get; private set; }

    private void Awake()
    {
        // Scene progress and gameplay systems share the application-wide bus.
        // The fallback keeps this component usable in isolated tests.
        Events = GameBootstrap.Instance != null
            ? GameBootstrap.Instance.Events
            : new GameEventBus();
    }

    public Coroutine Load(string sceneName, LoadSceneMode mode = LoadSceneMode.Single)
    {
        if (IsLoading) { Debug.LogWarning("A scene transition is already in progress."); return null; }
        return StartCoroutine(LoadRoutine(sceneName, mode));
    }

    private IEnumerator LoadRoutine(string sceneName, LoadSceneMode mode)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("Scene is not in Build Settings: " + sceneName);
            yield break;
        }
        IsLoading = true;
        Notify(sceneName, 0f, false);
        var operation = SceneManager.LoadSceneAsync(sceneName, mode);
        while (!operation.isDone)
        {
            Notify(sceneName, Mathf.Clamp01(operation.progress / 0.9f), false);
            yield return null;
        }
        Notify(sceneName, 1f, true);
        IsLoading = false;
    }

    private void Notify(string sceneName, float progress, bool completed)
    {
        var message = new SceneLoadProgress { sceneName = sceneName, progress = progress, completed = completed };
        if (ProgressChanged != null) ProgressChanged(message);
        Events.Publish(message);
    }
}
