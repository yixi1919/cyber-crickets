using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MenuLanguagePicker : MonoBehaviour
{
    [SerializeField] private Button[] buttons;
    [SerializeField] private TMP_Text selectedLabel;
    public void Configure(Button[] choices, TMP_Text label) { buttons = choices; selectedLabel = label; }
    private void Awake()
    {
        for (var i = 0; i < buttons.Length; i++) {
            var code = LanguageCatalog.Options[i].Code;
            buttons[i].onClick.AddListener(() => GameBootstrap.Instance.Localization.SetLanguage(code));
        }
    }
    private void OnEnable() { if (GameBootstrap.Instance == null) return; GameBootstrap.Instance.Localization.LanguageChanged += Refresh; Refresh(); }
    private void OnDisable() { if (GameBootstrap.Instance != null) GameBootstrap.Instance.Localization.LanguageChanged -= Refresh; }
    private void Refresh()
    {
        var code = GameBootstrap.Instance.Localization.Language;
        for (var i = 0; i < buttons.Length; i++) buttons[i].GetComponent<Image>().color = LanguageCatalog.Options[i].Code == code ? new Color(.25f, 1, 1) : new Color(.65f,.75f,.8f);
        selectedLabel.text = "SELECTED: " + LanguageCatalog.Label(code);
    }
}
