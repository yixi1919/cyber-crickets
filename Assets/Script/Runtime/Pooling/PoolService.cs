using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

public interface IPoolable
{
    void OnSpawned();
    void OnReleased();
}

public sealed class PoolService : MonoBehaviour
{
    private readonly Dictionary<GameObject, ObjectPool<GameObject>> pools = new Dictionary<GameObject, ObjectPool<GameObject>>();
    private readonly Dictionary<GameObject, ObjectPool<GameObject>> instancePools = new Dictionary<GameObject, ObjectPool<GameObject>>();

    public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
    {
        if (prefab == null) { Debug.LogError("Cannot spawn a null prefab."); return null; }
        ObjectPool<GameObject> pool;
        if (!pools.TryGetValue(prefab, out pool)) pools[prefab] = pool = CreatePool(prefab);
        var instance = pool.Get();
        instance.transform.SetParent(parent, false);
        instance.transform.SetPositionAndRotation(position, rotation);
        return instance;
    }

    public void Release(GameObject instance)
    {
        ObjectPool<GameObject> pool;
        if (instance == null || !instancePools.TryGetValue(instance, out pool)) return;
        pool.Release(instance);
    }

    public void Prewarm(GameObject prefab, int count)
    {
        ObjectPool<GameObject> pool;
        if (!pools.TryGetValue(prefab, out pool)) pools[prefab] = pool = CreatePool(prefab);
        for (var i = 0; i < count; i++) { var instance = pool.Get(); pool.Release(instance); }
    }

    private ObjectPool<GameObject> CreatePool(GameObject prefab)
    {
        return new ObjectPool<GameObject>(
            delegate
            {
                var instance = Instantiate(prefab, transform);
                instancePools.Add(instance, pools[prefab]);
                return instance;
            },
            OnGet,
            OnRelease,
            Destroy,
            true,
            10,
            100);
    }

    private static void OnGet(GameObject instance)
    {
        instance.SetActive(true);
        foreach (var poolable in instance.GetComponentsInChildren<IPoolable>(true)) poolable.OnSpawned();
    }
    private void OnRelease(GameObject instance)
    {
        foreach (var poolable in instance.GetComponentsInChildren<IPoolable>(true)) poolable.OnReleased();
        instance.SetActive(false);
        instance.transform.SetParent(transform, false);
    }
}
