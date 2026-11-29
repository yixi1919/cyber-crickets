using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

/// <summary>
/// C-class gameplay UI controller. Keep this component in each gameplay scene;
/// it does not persist and never stores references to menu-only UI.
/// </summary>
public class UserInterfaceManager : MonoBehaviour
{
    [Header("C-class gameplay panels")]
    public GameObject pauseMenu;
    [FormerlySerializedAs("Exit")] public GameObject exitConfirmation;
    [FormerlySerializedAs("Controls")] public GameObject controlsPanel;
    [FormerlySerializedAs("Setting")] public GameObject legacySettingsPanel;

    [Header("Scene navigation")]
    [SerializeField] private string mainMenuSceneName = "MainMenu"; 
    [SerializeField] private bool enableGameplayPauseInput;
    [SerializeField] private string[] gameplaySceneNames = { "GamePlay" };
    [SerializeField] private string pauseMenuPanelId = "PauseMenu";
    [SerializeField] private string exitConfirmationPanelId = "ExitConfirmation";

    [Header("Persistent canvas")]
    [Tooltip("Assign Canvas_Persistent. It must be a scene root object.")]
    [SerializeField] private GameObject persistentCanvasRoot;

    public bool IsPauseMenuOpen { get; private set; }
    public bool OpenOtherUI { get; set; }
    public bool KeySetting { get; set; }
    public static UserInterfaceManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        PersistCanvasRoot();
        RegisterAllPanels();
        RegisterLegacyPanel("PauseMenu", pauseMenu, true);
        RegisterLegacyPanel("Exit", exitConfirmation, true);
        RegisterLegacyPanel("Controls", controlsPanel, true);
        // A real Setting panel should use UiPanel(Persistent) on a separate persistent Canvas.
        // This keeps old scenes working until their prefab is migrated.
        RegisterLegacyPanel("Setting", legacySettingsPanel, true);
    }

    private void Start()
    {
        GameBootstrap.Instance?.UI.CloseScope(UiLifetime.Gameplay);
    }

    private void Update()
    {
        if (!enableGameplayPauseInput || !IsGameplayScene() || GameBootstrap.Instance == null || !IsPauseKeyPressed()) return;

        var ui = GameBootstrap.Instance.UI;
        var pausePanelId = GetPausePanelId(ui);
        if (IsAnotherSystemModalOpen(ui, pausePanelId))
        {
            if (ui.IsOpen("Control") || ui.IsOpen("Controls")) return;
            var bindings = controlsPanel != null ? controlsPanel.GetComponentInChildren<InputBindingPanel>(true) : null;
            if (bindings == null || !bindings.IsWaitingForRebind) ui.CloseTop();
            return;
        }

        if (ui.IsOpen(pausePanelId))
        {
            ui.Close(pausePanelId);
            IsPauseMenuOpen = false;
        }
        else if (!ui.IsOpen("Setting"))
        {
            ui.OpenInExclusiveGroup(pausePanelId, true);
            IsPauseMenuOpen = true;
        }
        else
        {
            ui.CloseTop();
        }
    }

    public void OpenUI(string id)
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.UI.Open(id);
    }

    public void ResumeGame()
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.UI.Close(GetPausePanelId(GameBootstrap.Instance.UI));
        IsPauseMenuOpen = false;
    }

    /// <summary>Bind the PauseMenu "Exit to Main Menu" button to this method.</summary>
    public void OpenExitConfirmation()
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.UI.OpenInExclusiveGroup(exitConfirmationPanelId, true);
        IsPauseMenuOpen = false;
    }

    /// <summary>Bind the confirmation button to this method.</summary>
    public void ConfirmExitToMainMenu()
    {
        ReturnToMainMenu();
    }

    /// <summary>Bind the cancel button to this method. It closes the confirmation and releases the pause request.</summary>
    public void CancelExitConfirmation()
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.UI.Close(exitConfirmationPanelId);
    }

    public void ReturnToMainMenu()
    {
        if (GameBootstrap.Instance == null) return;
        GameBootstrap.Instance.UI.CloseAll();
        var targetScene = mainMenuSceneName;
        // Migrates the old serialized framework default without overriding custom scene names.
        if (!Application.CanStreamedLevelBeLoaded(targetScene) && targetScene == "SampleScene" && Application.CanStreamedLevelBeLoaded("MainMenu"))
            targetScene = "MainMenu";
        GameBootstrap.Instance.Scenes.Load(targetScene);
    }

    private void RegisterLegacyPanel(string id, GameObject panel, bool pausesGame)
    {
        if (panel != null && panel.GetComponent<UiPanel>() == null)
            GameBootstrap.Instance?.UI.Register(id, panel, UiLifetime.Gameplay, pausesGame);
    }

    private void RegisterAllPanels()
    {
        var ui = GameBootstrap.Instance?.UI;
        if (ui == null) return;
        foreach (var panel in GetComponentsInChildren<UiPanel>(true))
            if (panel.Register()) ui.Close(panel.PanelId);
    }

    private void PersistCanvasRoot()
    {
        var root = persistentCanvasRoot != null ? persistentCanvasRoot : gameObject;
        if (root.transform.parent != null)
        {
            Debug.LogError("Persistent Canvas Root must be a scene root GameObject.", root);
            return;
        }
        DontDestroyOnLoad(root);
    }

    private bool IsGameplayScene()
    {
        var sceneName = SceneManager.GetActiveScene().name;
        foreach (var gameplaySceneName in gameplaySceneNames)
            if (sceneName == gameplaySceneName) return true;
        return false;
    }

    private bool IsPauseKeyPressed()
    {
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    private string GetPausePanelId(UIService ui)
    {
        return pauseMenuPanelId;
    }

    private static bool IsAnotherSystemModalOpen(UIService ui, string pausePanelId)
    {
        return (pausePanelId != "Setting" && ui.IsOpen("Setting")) ||
               (pausePanelId != "Control" && ui.IsOpen("Control")) ||
               (pausePanelId != "Controls" && ui.IsOpen("Controls")) ||
               (pausePanelId != "ExitConfirmation" && ui.IsOpen("ExitConfirmation"));
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnValidate()
    {
        if (mainMenuSceneName == "SampleScene") mainMenuSceneName = "MainMenu";
    }
}
