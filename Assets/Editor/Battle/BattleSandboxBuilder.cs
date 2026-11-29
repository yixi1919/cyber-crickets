using UnityEditor;
using UnityEditor.SceneManagement;
using CyberCrickets.Battle;
using UnityEngine;
public static class BattleSandboxBuilder
{
    public const string ScenePath = "Assets/Scenes/GamePlay.unity";
    [MenuItem("Cyber Crickets/2 Open integrated sandbox setup")]
    public static void Create()
    {
        EditorSceneManager.OpenScene(ScenePath);
        Selection.activeGameObject = Object.FindObjectOfType<BattleModeSelector>().gameObject;
        Debug.Log("Enable Use Sandbox on Game Modes for the debug melee mode; disable it for the full arena. No additional scene is created.");
    }
}
