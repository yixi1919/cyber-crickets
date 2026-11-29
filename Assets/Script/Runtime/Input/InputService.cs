using System;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>Owns the Input System action asset for player gameplay and UI navigation.</summary>
public sealed class InputService : MonoBehaviour
{
    private const string ActionsResourcePath = "GameInputActions";
    private const string BindingsFileName = "input-bindings.json";
    private InputActionAsset actions;
    private InputActionMap playerMap;
    private InputActionMap uiMap;
    private EventSystem globalEventSystem;

    public InputAction Move { get; private set; }
    public InputAction Jump { get; private set; }
    public InputAction Attack { get; private set; }
    public InputAction Dash { get; private set; }
    public InputAction Interact { get; private set; }
    public InputAction Pause { get; private set; }
    public InputAction UiNavigate { get; private set; }
    public InputAction UiSubmit { get; private set; }
    public InputAction UiCancel { get; private set; }
    public InputActionAsset Actions { get { return actions; } }
    private string BindingsFilePath { get { return Path.Combine(Application.persistentDataPath, BindingsFileName); } }

    private void Awake()
    {
        var template = Resources.Load<InputActionAsset>(ActionsResourcePath);
        if (template == null) throw new InvalidOperationException("Missing Resources/GameInputActions.inputactions.");
        actions = Instantiate(template);
        LoadBindingOverrides();
        playerMap = actions.FindActionMap("Player", true);
        uiMap = actions.FindActionMap("UI", true);
        Move = playerMap.FindAction("Move", true);
        Jump = playerMap.FindAction("Jump", true);
        Attack = playerMap.FindAction("Attack", true);
        Dash = playerMap.FindAction("Dash", true);
        Interact = playerMap.FindAction("Interact", true);
        Pause = playerMap.FindAction("Pause", true);
        UiNavigate = uiMap.FindAction("Navigate", true);
        UiSubmit = uiMap.FindAction("Submit", true);
        UiCancel = uiMap.FindAction("Cancel", true);
        EnsureGlobalEventSystem();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnEnable()
    {
        if (actions != null) actions.Enable();
    }

    private void OnDisable()
    {
        if (actions != null) actions.Disable();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (actions != null) Destroy(actions);
    }

    public Vector2 ReadMove() { return Move.ReadValue<Vector2>(); }
    public void SetGameplayInputEnabled(bool isEnabled)
    {
        if (isEnabled) playerMap.Enable(); else playerMap.Disable();
    }

    public void SaveBindingOverrides()
    {
        var temporaryPath = BindingsFilePath + ".tmp";
        File.WriteAllText(temporaryPath, actions.SaveBindingOverridesAsJson());
        if (File.Exists(BindingsFilePath)) File.Delete(BindingsFilePath);
        File.Move(temporaryPath, BindingsFilePath);
    }

    public void ResetBindingOverrides()
    {
        actions.RemoveAllBindingOverrides();
        if (File.Exists(BindingsFilePath)) File.Delete(BindingsFilePath);
    }

    private void LoadBindingOverrides()
    {
        if (File.Exists(BindingsFilePath)) actions.LoadBindingOverridesFromJson(File.ReadAllText(BindingsFilePath));
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureGlobalEventSystem();
        RemoveDuplicateEventSystems();
    }

    private void EnsureGlobalEventSystem()
    {
        if (globalEventSystem == null)
        {
            globalEventSystem = GameBootstrap.Instance != null ? GameBootstrap.Instance.EventSystem : null;
            if (globalEventSystem == null)
            {
                var eventSystemObject = new GameObject("[Global EventSystem]");
                eventSystemObject.transform.SetParent(transform, false);
                globalEventSystem = eventSystemObject.AddComponent<EventSystem>();
            }
        }
        ConfigureUiInputModule(globalEventSystem);
    }

    private void RemoveDuplicateEventSystems()
    {
        foreach (var eventSystem in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            if (eventSystem != globalEventSystem) Destroy(eventSystem.gameObject);
    }

    private void ConfigureUiInputModule(EventSystem eventSystem)
    {
        var legacyModule = eventSystem.GetComponent<StandaloneInputModule>();
        if (legacyModule != null) Destroy(legacyModule);
        var inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null) inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        inputModule.actionsAsset = actions;
    }
}
