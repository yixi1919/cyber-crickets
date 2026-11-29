using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class LevelExitTrigger : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private bool triggerOnlyOnce = true;
    [SerializeField] private bool logTransition = true;
    private bool triggered;

    private void Reset()
    {
        var trigger = GetComponent<Collider2D>();
        trigger.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered && triggerOnlyOnce) return;
        if (!other.CompareTag(playerTag)) return;

        if (triggerOnlyOnce) triggered = true;
        var levels = GameBootstrap.Instance?.Levels;
        if (levels == null)
        {
            Debug.LogError("LevelExitTrigger cannot find GameBootstrap.Levels.", this);
            triggered = false;
            return;
        }

        if (logTransition)
            Debug.Log($"Completing {levels.SelectedChapterId}/{levels.SelectedLevelId}.", this);

        var transitioned = levels.CompleteAndEnterNext();
        if (!transitioned && levels.HasNextLevel())
            triggered = false;
    }
}
