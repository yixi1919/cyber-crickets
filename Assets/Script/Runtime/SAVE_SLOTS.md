# JSON persistence

- Settings: `Application.persistentDataPath/settings.json`.
- Saves: `Application.persistentDataPath/saves/slot-1.json` through `slot-3.json`.

Use slot indices `0`, `1`, and `2`:

```csharp
GameBootstrap.Instance.Saves.Save(0, data);
if (GameBootstrap.Instance.Saves.TryLoad(0, out var data)) { }
GameBootstrap.Instance.Saves.Delete(0);
```

Both settings and saves use a temporary file followed by replacement, reducing the chance of a partially written JSON file after interruption.
