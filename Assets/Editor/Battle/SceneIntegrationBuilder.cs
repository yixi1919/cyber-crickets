using System;
using System.Linq;
using CyberCrickets.Battle;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class SceneIntegrationBuilder
{
    private const string Folder = "Assets/Scenes/";
    private static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Plugins/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
    private static Sprite Skin(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/Sprite/CyberCrickets_v01/UI/UI_Components.png").OfType<Sprite>().First(s => s.name == name);

    [MenuItem("Cyber Crickets/6 Integrate game into three framework scenes")]
    public static void Integrate()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Folder + "BattleArena.unity") == null)
            throw new InvalidOperationException("Already integrated. Source snapshots are in Reports/SceneIntegration/OriginalScenes.");
        var game = EditorSceneManager.OpenScene(Folder + "GamePlay.unity");
        foreach (var r in game.GetRootGameObjects())
            if (r.name == "3_0" || r.name == "Particle System") UnityEngine.Object.DestroyImmediate(r);
        var camera = game.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Single(c => c.CompareTag("MainCamera"));
        var arenaScene = EditorSceneManager.OpenScene(Folder + "BattleArena.unity", OpenSceneMode.Additive);
        var sourceCamera = arenaScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()).Single();
        EditorUtility.CopySerialized(sourceCamera, camera); camera.transform.SetPositionAndRotation(sourceCamera.transform.position, sourceCamera.transform.rotation);
        var arena = CopyRoot(arenaScene, "Battle Arena", game);
        CopyRoot(arenaScene, "Directional Light", game);
        EditorSceneManager.CloseScene(arenaScene, true);
        var sandboxScene = EditorSceneManager.OpenScene(Folder + "BattleSandbox.unity", OpenSceneMode.Additive);
        var sandbox = CopyRoot(sandboxScene, "Battle Sandbox", game); sandbox.name = "Melee Sandbox (Debug)"; sandbox.SetActive(false);
        EditorSceneManager.CloseScene(sandboxScene, true);
        SceneManager.SetActiveScene(game);
        var modes = new GameObject("Game Modes"); arena.transform.SetParent(modes.transform); sandbox.transform.SetParent(modes.transform);
        modes.AddComponent<BattleModeSelector>().Configure(arena, sandbox);
        ConfigureFramework(game);
        EditorSceneManager.SaveScene(game);
        var bootstrap = EditorSceneManager.OpenScene(Folder + "Bootstrap.unity");
        new GameObject("Bootstrap Entry").AddComponent<BootstrapEntry>(); EditorSceneManager.SaveScene(bootstrap);
        var menu = EditorSceneManager.OpenScene(Folder + "MainMenu.unity"); RestyleMenu(menu); ConfigureFramework(menu); EditorSceneManager.SaveScene(menu);
        EditorBuildSettings.scenes = new[] { "Bootstrap", "MainMenu", "GamePlay" }.Select(n => new EditorBuildSettingsScene(Folder + n + ".unity", true)).ToArray();
        AssetDatabase.DeleteAsset(Folder + "BattleArena.unity"); AssetDatabase.DeleteAsset(Folder + "BattleSandbox.unity"); AssetDatabase.SaveAssets();
        Debug.Log("Integrated Bootstrap -> MainMenu -> GamePlay. Both game modes and existing framework panels retained.");
    }
    private static GameObject CopyRoot(Scene from, string name, Scene to)
    {
        var root = UnityEngine.Object.Instantiate(from.GetRootGameObjects().Single(r => r.name == name)); root.name = name;
        SceneManager.MoveGameObjectToScene(root, to); return root;
    }
    private static void ConfigureFramework(Scene scene)
    {
        foreach (var r in scene.GetRootGameObjects()) foreach (var ui in r.GetComponentsInChildren<UserInterfaceManager>(true))
        {
            var so = new SerializedObject(ui); so.FindProperty("enableGameplayPauseInput").boolValue = true;
            so.FindProperty("mainMenuSceneName").stringValue = "MainMenu";
            var names = so.FindProperty("gameplaySceneNames"); names.arraySize = 1; names.GetArrayElementAtIndex(0).stringValue = "GamePlay"; so.ApplyModifiedPropertiesWithoutUndo();
            ui.GetComponent<Canvas>().sortingOrder = 100;
        }
    }
    private static void Rect(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
    }
    private static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
    {
        var n = new GameObject(name, typeof(RectTransform)); n.transform.SetParent(parent, false); var r = (RectTransform)n.transform; Rect(r, x, y, w, h); return r;
    }
    private static TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int size)
    {
        var t = Node(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>(); t.font = Font; t.text = text; t.fontSize = size; t.color = new Color(.88f, .95f, .97f); t.raycastTarget = false; return t;
    }
    private static void Style(Button button, string label)
    {
        var image = button.GetComponent<Image>(); image.sprite = Skin("Button_Primary"); image.type = Image.Type.Sliced; image.preserveAspect = false; image.color = Color.white;
        button.targetGraphic = image; button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(.65f, 1, 1); colors.pressedColor = new Color(.35f, .7f, .8f); colors.selectedColor = colors.highlightedColor; button.colors = colors;
        for (var i = button.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(button.transform.GetChild(i).gameObject);
        var text = Label(button.transform, "English Label", label, 20, 0, 460, 62, 25); text.alignment = TextAlignmentOptions.Center;
    }
    private static void RestyleMenu(Scene scene)
    {
        var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MainMenuController>(true)).Single();
        var so = new SerializedObject(menu); so.FindProperty("gameplaySceneName").stringValue = "GamePlay"; so.ApplyModifiedPropertiesWithoutUndo();
        var canvas = menu.GetComponent<Canvas>(); canvas.sortingOrder = 0;
        var scaler = menu.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1600, 900); scaler.matchWidthOrHeight = .5f;
        foreach (var name in new[] { "bg", "Title" }) { var n = menu.transform.Find(name); if (n != null) UnityEngine.Object.DestroyImmediate(n.gameObject); }
        var bg = Node(menu.transform, "Menu Background", 0, 0, 1600, 900); bg.SetAsFirstSibling(); var background = bg.gameObject.AddComponent<Image>(); background.color = new Color(.025f, .045f, .065f); background.raycastTarget = false;
        var decorations = Node(menu.transform, "Cyber Cricket Identity", 0, 0, 1600, 900); decorations.SetSiblingIndex(1);
        Label(decorations, "Game Title", "CYBER CRICKETS", 95, 65, 1400, 100, 72);
        var subtitle = Label(decorations, "Subtitle", "BUILD YOUR FORMATION. FIND THE COUNTER.", 100, 175, 1350, 48, 23); subtitle.color = new Color(.25f, .8f, .88f);
        Label(decorations, "Footer", "SIX LANES  /  TWENTY CREATURES  /  NO BUDGET LIMIT", 100, 825, 1350, 32, 17);
        var catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(UnitDefinitionImporter.CatalogPath);
        var heroIds = new[] { "U02", "U04", "U16", "U10" };
        for (var i = 0; i < heroIds.Length; i++) {
            var d = catalog.Get(heroIds[i]); var portrait = Node(decorations, "Creature " + heroIds[i], 800 + i % 2 * 260, 310 + i / 2 * 230, 245, 200).gameObject.AddComponent<Image>(); portrait.sprite = d.sprite; portrait.preserveAspect = true; portrait.raycastTarget = false;
        }
        var group = menu.transform.Find("Buttons"); Rect((RectTransform)group, 95, 270, 500, 530);
        var groupImage = group.GetComponent<Image>(); if (groupImage != null) UnityEngine.Object.DestroyImmediate(groupImage);
        var names = new[] { "start", "tutorial", "setting", "language", "control", "credits", "exit" };
        var labels = new[] { "START GAME", "HOW TO PLAY", "SETTINGS", "LANGUAGE", "CONTROLS", "CREDITS", "QUIT GAME" };
        for (var i = 0; i < names.Length; i++) { var button = group.Find(names[i]).GetComponent<Button>(); Rect((RectTransform)button.transform, 0, i * 74, 500, 62); Style(button, labels[i]); }
        RebuildInfoPanel(menu.StartPanel, "READY TO EXPERIMENT?", "Study the enemy formation, choose your creatures, then watch them battle automatically.\n\nSelection order determines your front and rear lines. Retry the same enemy or move on to a new formation.", true);
        RebuildInfoPanel(menu.TutorialPanel, "HOW TO PLAY", "1. Inspect the enemy formation.\n2. Add creatures with the cards; remove or undo to reorder.\n3. Confirm your formation to start the battle.\n4. Pause, change speed, inspect units or export a log.\n5. Retry or challenge the next enemy.\n\nGround and air targets, armor, range and support skills all matter. Press Esc for the framework pause menu.", false);
    }
    private static void RebuildInfoPanel(GameObject panel, string heading, string body, bool hasStart)
    {
        var button = hasStart ? panel.GetComponentInChildren<Button>(true) : null;
        for (var i = panel.transform.childCount - 1; i >= 0; i--) { var child = panel.transform.GetChild(i); if (button == null || child != button.transform) UnityEngine.Object.DestroyImmediate(child.gameObject); }
        var rect = (RectTransform)panel.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(820, 570); rect.localScale = Vector3.one;
        var image = panel.GetComponent<Image>(); image.sprite = Skin("Panel_Dialog"); image.type = Image.Type.Sliced; image.color = Color.white;
        Label(panel.transform, "Heading", heading, 45, 38, 730, 64, 34);
        Label(panel.transform, "Instructions", body, 45, 130, 730, hasStart ? 290 : 360, 24);
        if (button != null) { Rect((RectTransform)button.transform, 160, 460, 500, 62); Style(button, "ENTER ARENA"); }
        else Label(panel.transform, "Close hint", "PRESS ESC TO CLOSE", 45, 510, 730, 30, 18);
        panel.SetActive(false);
    }
}
