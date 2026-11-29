using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Keyboard/mouse rebinding view. It deliberately owns all close and prompt behavior for Control.</summary>
public sealed class InputBindingPanel : MonoBehaviour
{
    [Serializable]
    private sealed class BindingRow
    {
        [Tooltip("Name from GameInputActions, e.g. Jump, Attack, Dash or Move.")]
        public string actionName;
        [Tooltip("Index in that action's bindings list. Move's WASD parts are 1=up, 2=down, 3=left, 4=right.")]
        public int bindingIndex;
        public Button bindingButton;
        [Tooltip("Leave empty to use the first TMP child of Binding Button.")]
        public TMP_Text bindingText;
    }

    [Header("Action / key rows")]
    [SerializeField] private BindingRow[] bindingRows = Array.Empty<BindingRow>();

    [Header("Buttons")]
    [SerializeField] private Button resetToDefaultButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private string controlPanelId = "Control";

    [Header("Prompt")]
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private string waitingPrompt = "请按下你要重新绑定的键位";
    [SerializeField] private string waitingBindingDisplay = "Wait...";
    [SerializeField] private string invalidPrompt = "请换一个其他的键位";
    [SerializeField] private string unboundDisplay = "null";
    [SerializeField, Min(0.1f)] private float invalidPromptDuration = 2f;
    [Tooltip("These paths are never accepted. Escape always cancels waiting and is not bound.")]
    [SerializeField] private string[] blacklistedPaths = { "<Keyboard>/escape" };

    private InputActionRebindingExtensions.RebindingOperation rebindOperation;
    private int activeRowIndex = -1;
    private Coroutine clearPromptRoutine;
    public bool IsWaitingForRebind => rebindOperation != null;

    private void Awake()
    {
        for (var index = 0; index < bindingRows.Length; index++)
        {
            var rowIndex = index;
            var row = bindingRows[rowIndex];
            if (row.bindingButton != null) row.bindingButton.onClick.AddListener(() => BeginRebind(rowIndex));
        }
        if (resetToDefaultButton != null) resetToDefaultButton.onClick.AddListener(ResetToDefaults);
        if (exitButton != null) exitButton.onClick.AddListener(ExitPanel);
    }

    private void OnEnable()
    {
        RefreshAll();
        ClearPrompt();
    }

    private void OnDisable()
    {
        CancelWaiting();
        ClearPrompt();
    }

    /// <summary>Button callback and automatic row-button handler.</summary>
    public void BeginRebind(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= bindingRows.Length || GameBootstrap.Instance == null) return;
        if (!TryGetActionAndBinding(bindingRows[rowIndex], out var action, out var bindingIndex)) return;

        CancelWaiting();
        activeRowIndex = rowIndex;
        StopInvalidPrompt();
        SetPrompt(waitingPrompt);
        SetRowText(bindingRows[rowIndex], waitingBindingDisplay);

        var previousOverride = action.bindings[bindingIndex].overridePath;
        var wasEnabled = action.enabled;
        if (wasEnabled) action.Disable();

        try
        {
            rebindOperation = action.PerformInteractiveRebinding(bindingIndex)
                .WithControlsExcluding("<Gamepad>")
                .WithControlsExcluding("<Joystick>")
                .WithControlsExcluding("<Touchscreen>")
                .WithControlsExcluding("<Pen>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(operation => CompleteRebind(action, bindingIndex, previousOverride, wasEnabled, operation))
                .OnCancel(operation => CancelledRebind(action, wasEnabled, operation))
                .Start();
        }
        catch
        {
            if (wasEnabled) action.Enable();
            activeRowIndex = -1;
            RefreshAll();
            ClearPrompt();
            throw;
        }
    }

    /// <summary>Compatibility callback for old Move buttons named forward/backward/left/right.</summary>
    public void StartAssignment(string bindingName)
    {
        var bindingIndex = bindingName switch
        {
            "forward" => 1,
            "backward" => 2,
            "left" => 3,
            "right" => 4,
            _ => -1
        };
        if (bindingIndex < 0) return;
        for (var index = 0; index < bindingRows.Length; index++)
            if (bindingRows[index].actionName == "Move" && bindingRows[index].bindingIndex == bindingIndex)
            {
                BeginRebind(index);
                return;
            }
    }

    public void ResetToDefaults()
    {
        CancelWaiting();
        GameBootstrap.Instance?.Input.ResetBindingOverrides();
        RefreshAll();
        ClearPrompt();
    }

    /// <summary>The only intended way to close Control. Closing releases its UI pause request in gameplay.</summary>
    public void ExitPanel()
    {
        CancelWaiting();
        ClearPrompt();
        GameBootstrap.Instance?.UI.Close(controlPanelId);
    }

    private void CompleteRebind(InputAction action, int bindingIndex, string previousOverride, bool wasEnabled,
        InputActionRebindingExtensions.RebindingOperation operation)
    {
        DisposeOperation(operation);
        if (wasEnabled) action.Enable();
        var selectedPath = action.bindings[bindingIndex].effectivePath;
        if (!IsKeyboardOrMouse(selectedPath) || IsBlacklisted(selectedPath) || HasDuplicateBinding(action, bindingIndex, selectedPath))
        {
            RestoreOverride(action, bindingIndex, previousOverride);
            RefreshAll();
            ShowInvalidPrompt();
            return;
        }

        GameBootstrap.Instance?.Input.SaveBindingOverrides();
        activeRowIndex = -1;
        RefreshAll();
        ClearPrompt();
    }

    private void CancelledRebind(InputAction action, bool wasEnabled,
        InputActionRebindingExtensions.RebindingOperation operation)
    {
        DisposeOperation(operation);
        if (wasEnabled) action.Enable();
        activeRowIndex = -1;
        RefreshAll();
        ClearPrompt();
    }

    private void CancelWaiting()
    {
        if (rebindOperation == null) return;
        var operation = rebindOperation;
        rebindOperation = null;
        activeRowIndex = -1;
        operation.Cancel();
        // Cancel invokes OnCancel synchronously; that callback owns disposal.
    }

    private void DisposeOperation(InputActionRebindingExtensions.RebindingOperation operation)
    {
        if (rebindOperation == operation) rebindOperation = null;
        operation.Dispose();
    }

    private bool TryGetActionAndBinding(BindingRow row, out InputAction action, out int bindingIndex)
    {
        action = GameBootstrap.Instance?.Input.Actions.FindAction(row.actionName, false);
        bindingIndex = row.bindingIndex;
        return action != null && bindingIndex >= 0 && bindingIndex < action.bindings.Count;
    }

    private bool HasDuplicateBinding(InputAction targetAction, int targetBindingIndex, string path)
    {
        // UI bindings (Click/Submit) must not conflict with gameplay rows.
        foreach (var row in bindingRows)
        {
            if (!TryGetActionAndBinding(row, out var action, out var bindingIndex)) continue;
            if (action == targetAction && bindingIndex == targetBindingIndex) continue;
            if (string.Equals(action.bindings[bindingIndex].effectivePath, path,
                    StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private bool IsBlacklisted(string path)
    {
        foreach (var blockedPath in blacklistedPaths)
            if (string.Equals(path, blockedPath, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool IsKeyboardOrMouse(string path)
    {
        return path != null && (path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase) ||
                                path.StartsWith("<Mouse>/", StringComparison.OrdinalIgnoreCase));
    }

    private static void RestoreOverride(InputAction action, int bindingIndex, string previousOverride)
    {
        if (string.IsNullOrEmpty(previousOverride)) action.RemoveBindingOverride(bindingIndex);
        else action.ApplyBindingOverride(bindingIndex, previousOverride);
    }

    private void RefreshAll()
    {
        for (var index = 0; index < bindingRows.Length; index++)
        {
            var row = bindingRows[index];
            if (index == activeRowIndex && IsWaitingForRebind) { SetRowText(row, waitingBindingDisplay); continue; }
            if (TryGetActionAndBinding(row, out var action, out var bindingIndex))
            {
                var path = action.bindings[bindingIndex].effectivePath;
                SetRowText(row, string.IsNullOrEmpty(path) ? unboundDisplay : action.GetBindingDisplayString(bindingIndex));
            }
            else SetRowText(row, unboundDisplay);
        }
    }

    private void SetRowText(BindingRow row, string value)
    {
        var text = row.bindingText != null ? row.bindingText : row.bindingButton?.GetComponentInChildren<TMP_Text>(true);
        if (text != null) text.text = value;
    }

    private void ShowInvalidPrompt()
    {
        StopInvalidPrompt();
        SetPrompt(invalidPrompt);
        clearPromptRoutine = StartCoroutine(ClearPromptAfterDelay());
    }

    private IEnumerator ClearPromptAfterDelay()
    {
        yield return new WaitForSecondsRealtime(invalidPromptDuration);
        clearPromptRoutine = null;
        ClearPrompt();
    }

    private void StopInvalidPrompt()
    {
        if (clearPromptRoutine == null) return;
        StopCoroutine(clearPromptRoutine);
        clearPromptRoutine = null;
    }

    private void SetPrompt(string value)
    {
        if (promptText != null) promptText.text = value;
    }

    private void ClearPrompt()
    {
        StopInvalidPrompt();
        SetPrompt(string.Empty);
    }
}
