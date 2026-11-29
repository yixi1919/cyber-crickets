using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public sealed class LocalizedText : MonoBehaviour
{
    [SerializeField] private string key;
    private TMP_Text textComponent;

    private void Awake() { textComponent = GetComponent<TMP_Text>(); }
    private void OnEnable()
    {
        if (GameBootstrap.Instance == null) return;
        GameBootstrap.Instance.Localization.LanguageChanged += Refresh;
        Refresh();
    }
    private void OnDisable()
    {
        if (GameBootstrap.Instance != null) GameBootstrap.Instance.Localization.LanguageChanged -= Refresh;
    }
    public void Refresh()
    {
        if (textComponent != null && GameBootstrap.Instance != null)
            textComponent.text = GameBootstrap.Instance.Localization.Get(key);
    }
}
