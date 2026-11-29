using System.IO;
using System.Linq;
using CyberCrickets.Battle;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SceneIntegrationTests
{
    [Test] public void OnlyTheThreeFrameworkScenesAreBuilt()
    {
        Assert.That(Directory.GetFiles("Assets/Scenes", "*.unity").Select(Path.GetFileNameWithoutExtension), Is.EquivalentTo(new[] { "Bootstrap", "MainMenu", "GamePlay" }));
        Assert.That(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path), Is.EqualTo(new[] { "Assets/Scenes/Bootstrap.unity", "Assets/Scenes/MainMenu.unity", "Assets/Scenes/GamePlay.unity" }));
    }
    [Test] public void GameplayRetainsBothGameModesAndFrameworkPanels()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/GamePlay.unity"); var roots = scene.GetRootGameObjects();
            Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<BattleArenaController>(true)).Count(), Is.EqualTo(1));
            var sandbox = roots.SelectMany(r => r.GetComponentsInChildren<BattleSandboxController>(true)).Single(); Assert.That(sandbox.gameObject.activeSelf, Is.False);
            var framework = roots.SelectMany(r => r.GetComponentsInChildren<UserInterfaceManager>(true)).Single();
            Assert.That(framework.pauseMenu, Is.Not.Null); Assert.That(framework.exitConfirmation, Is.Not.Null); Assert.That(framework.controlsPanel, Is.Not.Null);
            Assert.That(framework.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(20));
            Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).All(e => !e.gameObject.activeSelf), Is.True);
        } finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }
    [Test] public void MainMenuButtonsShareBarArtAndKeepTheirCallbacks()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try {
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity"); var menu = Object.FindObjectOfType<MainMenuController>(); var buttons = menu.transform.Find("Buttons").GetComponentsInChildren<Button>(true);
            Assert.That(buttons.Length, Is.EqualTo(7)); var sprite = buttons[0].GetComponent<Image>().sprite;
            foreach(var b in buttons) { Assert.That(b.GetComponent<Image>().sprite, Is.EqualTo(sprite)); Assert.That(((RectTransform)b.transform).sizeDelta, Is.EqualTo(new Vector2(500,62))); Assert.That(b.onClick.GetPersistentEventCount(), Is.EqualTo(1)); Assert.That(b.onClick.GetPersistentTarget(0), Is.EqualTo(menu)); }
            Assert.That(buttons.Select(b => b.GetComponentInChildren<TMP_Text>().text), Is.EquivalentTo(new[] { "START GAME", "HOW TO PLAY", "SETTINGS", "LANGUAGE", "CONTROLS", "ABOUT", "QUIT GAME" }));
            Assert.That(menu.transform.Find("Buttons/start").GetComponent<Button>().onClick.GetPersistentMethodName(0), Is.EqualTo("StartGame"));
            Assert.That(menu.LanguagePanel.GetComponent<UiPanel>().PanelId, Is.EqualTo("Language"));
            Assert.That(menu.CreditsPanel.GetComponent<UiPanel>().PanelId, Is.EqualTo("Credits"));
            Assert.That(menu.LanguagePanel.GetComponentsInChildren<TMP_Dropdown>(true), Is.Empty);
            Assert.That(menu.LanguagePanel.GetComponentsInChildren<ScrollRect>(true), Is.Empty);
            Assert.That(menu.LanguagePanel.GetComponentsInChildren<Button>(true).Count(b=>b.name.StartsWith("Language_")), Is.EqualTo(18));
            Assert.That(menu.transform.Find("Version").GetComponent<MenuVersionLabel>(), Is.Not.Null);
            Assert.That(((RectTransform)menu.transform.Find("Version")).anchorMin, Is.EqualTo(new Vector2(1,0)));
            Assert.That(new SerializedObject(menu).FindProperty("gameplaySceneName").stringValue, Is.EqualTo("GamePlay"));
        } finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }
}
