# Input setup

`Resources/GameInputActions.inputactions` is the authoritative input definition. It provides:

- Player: `Move`, `Jump`, `Attack`, `Dash`, `Interact`, `Pause`.
- UI: `Navigate`, `Submit`, `Cancel`, `Point`, `Click`, `ScrollWheel`.

`InputService` loads and enables both maps. Gameplay reads actions from `GameBootstrap.Instance.Input`, for example `Input.Move.ReadValue<Vector2>()` or `Input.Jump.WasPressedThisFrame()`.

The service replaces a scene `StandaloneInputModule` with `InputSystemUIInputModule` after each scene load. Do not add `Input.GetKey`, `KeyCode`, or the legacy Input Manager to new runtime code.

Binding overrides are saved to `Application.persistentDataPath/input-bindings.json`.
# EventSystem

`GameBootstrap` creates the only EventSystem (`[Global EventSystem]`) before the first scene is loaded and gives it an `InputSystemUIInputModule`. Remove all manually placed **EventSystem** objects from main-menu and gameplay scenes. This prevents the "There can be only one active Event System" warning and still supports pressing Play directly from any scene.
