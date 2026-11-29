using UnityEngine;

/// <summary>Add this to every new panel root. It registers and unregisters itself with UIService.</summary>
public sealed class UiPanel : MonoBehaviour
{
    [SerializeField] private string panelId;
    [SerializeField] private UiLifetime lifetime = UiLifetime.Gameplay;
    [SerializeField] private bool pausesGame;
    [SerializeField] private bool closeOnSceneChange = true;
    [Tooltip("Whether Esc/right-click may close this panel. Control is always protected by UIService.")]
    [SerializeField] private bool allowCancelClose = true;
    [Tooltip("Panels with the same non-empty group cannot be open at the same time.")]
    [SerializeField] private string exclusiveGroup;

    public string PanelId => panelId;
    public UiLifetime Lifetime => lifetime;
    public bool PausesGame => pausesGame;
    public bool CloseOnSceneChange => closeOnSceneChange;
    public bool AllowCancelClose => allowCancelClose;
    public string ExclusiveGroup => exclusiveGroup;

    private bool isRegistered;

    /// <summary>Called by a UI root controller so inactive child panels can register.</summary>
    public bool Register()
    {
        if (isRegistered) return true;
        var ui = GameBootstrap.Instance?.UI;
        if (ui == null || !ui.Register(this))
        {
            return false;
        }

        isRegistered = true;
        return true;
    }

    private void OnDestroy()
    {
        if (isRegistered && GameBootstrap.Instance != null) GameBootstrap.Instance.UI.Unregister(this);
        isRegistered = false;
    }
}
