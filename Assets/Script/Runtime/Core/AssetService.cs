using UnityEngine;

public interface IAssetProvider
{
    T Load<T>(string key) where T : Object;
    ResourceRequest LoadAsync<T>(string key) where T : Object;
}

/// <summary>
/// Asset loading boundary. It uses Resources today; replace only this provider when adopting Addressables.
/// Gameplay must not call Resources directly.
/// </summary>
public sealed class AssetService : MonoBehaviour, IAssetProvider
{
    public T Load<T>(string key) where T : Object { return Resources.Load<T>(key); }
    public ResourceRequest LoadAsync<T>(string key) where T : Object { return Resources.LoadAsync<T>(key); }
    public AsyncOperation UnloadUnusedAssets() { return Resources.UnloadUnusedAssets(); }
}
