# Base architecture

`GameBootstrap` is the sole persistent root. It owns settings, JSON saves, pools, audio, UI state, input bindings, pause ownership, scenes, assets, localization and diagnostics.

Existing `GM`, `WM`, `UM`, `IM`, `AM`, `OP` and `SM` remain compatibility adapters so that existing scene references keep working. New gameplay code must use `GameBootstrap.Instance` services instead of adding another singleton.

The Input System package is enabled in **Both** mode. `InputService` builds `InputAction` instances for the four existing movement actions while retaining the legacy `KeyCode` facade. Migrate gameplay callers to `InputService.GetAction` before switching Player Settings to Input System only.

Use `CsvTableAsset` for new runtime tabular data. `MyScriptableObject` and its importer are legacy editor samples and must not be used by runtime systems.

`SceneService` is the only scene loading entry point; it exposes observable asynchronous progress. `PauseService` requires an owner token, preventing one UI from unpausing another system. Use the typed `SceneService.Events` bus for cross-module messages. `AssetService` is currently a Resources adapter; replace this one implementation with Addressables when downloadable content or memory budgets require it.
