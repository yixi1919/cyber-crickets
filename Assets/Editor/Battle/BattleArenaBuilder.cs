using UnityEditor;
using UnityEditor.SceneManagement;
public static class BattleArenaBuilder
{
    public const string ScenePath = "Assets/Scenes/GamePlay.unity";
    [MenuItem("Cyber Crickets/3 Open integrated game")]
    public static void Create() { EditorSceneManager.OpenScene(ScenePath); }
}
