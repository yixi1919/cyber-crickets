using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class LevelEntryButton : MonoBehaviour
{
    [SerializeField] private string chapterId;
    [SerializeField] private string levelId;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(EnterLevel);
    }

    private void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(EnterLevel);
    }

    public void EnterLevel()
    {
        GameBootstrap.Instance?.Levels.Enter(chapterId, levelId);
    }
}
