using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Creates the one persistent application root before the first scene loads.</summary>
public sealed class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap Instance { get; private set; }
    public GameSettingsService Settings { get; private set; }
    public SaveService Saves { get; private set; }
    public PoolService Pools { get; private set; }
    public AudioService Audio { get; private set; }
    public UIService UI { get; private set; }
    public InputService Input { get; private set; }
    public PauseService Pause { get; private set; }
    public SceneService Scenes { get; private set; }
    public LevelSelectionService Levels { get; private set; }
    public AssetService Assets { get; private set; }
    public LocalizationService Localization { get; private set; }
    public GameEventBus Events { get; private set; }
    public GameLog Log { get; private set; }
    public EventSystem EventSystem { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (Instance != null) return;
        var root = new GameObject("[GameBootstrap]");
        root.AddComponent<GameBootstrap>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        var eventSystemObject = new GameObject("[Global EventSystem]");
        eventSystemObject.transform.SetParent(transform, false);
        EventSystem = eventSystemObject.AddComponent<EventSystem>();

        Settings = gameObject.AddComponent<GameSettingsService>();
        Saves = gameObject.AddComponent<SaveService>();
        Pools = gameObject.AddComponent<PoolService>();
        Pause = gameObject.AddComponent<PauseService>();
        Events = new GameEventBus();
        Scenes = gameObject.AddComponent<SceneService>();
        Assets = gameObject.AddComponent<AssetService>();
        Levels = gameObject.AddComponent<LevelSelectionService>();
        Log = gameObject.AddComponent<GameLog>();
        Audio = gameObject.AddComponent<AudioService>();
        UI = gameObject.AddComponent<UIService>();
        Input = gameObject.AddComponent<InputService>();
        Localization = gameObject.AddComponent<LocalizationService>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
