using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>B-class main-menu UI controller. Put one in the main-menu scene only.</summary>
public class MainMenuController : MonoBehaviour
{
    [FormerlySerializedAs("UI_Credits")] public GameObject CreditsPanel;
    [FormerlySerializedAs("UI_Language")] public GameObject LanguagePanel;
    [FormerlySerializedAs("UI_Tutorial")] public GameObject TutorialPanel;
    [FormerlySerializedAs("UI_Start")] public GameObject StartPanel;
    [SerializeField] private string gameplaySceneName = "GamePlay";

    private void Awake()
    {
        RegisterAllPanels();
    }

    private void Start()
    {/*
        RegisterLegacyPanel("Credits", CreditsPanel);
        RegisterLegacyPanel("Language", LanguagePanel);
        RegisterLegacyPanel("Tutorial", TutorialPanel);
        RegisterLegacyPanel("Start", StartPanel);*/
        GameBootstrap.Instance?.UI.CloseScope(UiLifetime.MainMenu);
    }

    private void Update()
    {
        if (GameBootstrap.Instance == null || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        GameBootstrap.Instance.UI.TryCloseTopByCancel();
    }

    public void ExitGame() => Application.Quit();
    public void OpenCredits() => OpenMenuPanel("Credits");
    public void OpenLanguage() => OpenMenuPanel("Language");
    public void OpenTutorial() => OpenMenuPanel("Tutorial");
    public void OpenStart() => StartGame();
    public void OpenSetting() => GameBootstrap.Instance?.UI.OpenInExclusiveGroup("Setting", true);
    public void OpenControl() => GameBootstrap.Instance?.UI.OpenInExclusiveGroup("Control", true);

    /// <summary>The primary menu button starts the game directly.</summary>
    public void StartGame()
    {
        if (GameBootstrap.Instance == null) return;
        if (GameBootstrap.Instance.Scenes.IsLoading) return;
        CyberCrickets.Battle.BattleArenaController.EnterPreparingOnLoad = true;
        GameBootstrap.Instance.UI.CloseAll();
        GameBootstrap.Instance.Scenes.Load(gameplaySceneName);
    }

    public void CloseMenuPanels() => GameBootstrap.Instance?.UI.CloseScope(UiLifetime.MainMenu);

    private void OpenMenuPanel(string id)
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.UI.OpenExclusive(id);
    }

    private void RegisterAllPanels()
    {
        var ui = GameBootstrap.Instance?.UI;
        if (ui == null) return;
        foreach (var panel in GetComponentsInChildren<UiPanel>(true))
            if (panel.Register()) ui.Close(panel.PanelId);
    }

/*    private void RegisterLegacyPanel(string id, GameObject panel)
    {
        if (panel != null && panel.GetComponent<UiPanel>() == null)
            GameBootstrap.Instance?.UI.Register(id, panel, UiLifetime.MainMenu);
    }*/
}
