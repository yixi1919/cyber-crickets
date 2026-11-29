using UnityEngine;

/// <summary>Legacy adapter for PoolService. Prefer GameBootstrap.Instance.Pools.</summary>
public sealed class ObjectPoolManager
{
    private static readonly ObjectPoolManager instance = new ObjectPoolManager();
    public static ObjectPoolManager Instance { get { return instance; } }

    public GameObject Spawn(GameObject prefab)
    {
        return GameBootstrap.Instance.Pools.Spawn(prefab, Vector3.zero, Quaternion.identity);
    }

    public void Release(GameObject instance)
    {
        if (instance == null) return;
        GameBootstrap.Instance.Pools.Release(instance);
    }
}
