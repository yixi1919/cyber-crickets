using System;
using System.Collections.Generic;

/// <summary>Typed, instance-scoped event bus. Always dispose subscriptions with the subscriber lifecycle.</summary>
public sealed class GameEventBus
{
    private readonly Dictionary<Type, List<Delegate>> subscribers = new Dictionary<Type, List<Delegate>>();

    public IDisposable Subscribe<T>(Action<T> callback)
    {
        if (callback == null) throw new ArgumentNullException("callback");
        var type = typeof(T);
        List<Delegate> callbacks;
        if (!subscribers.TryGetValue(type, out callbacks)) subscribers[type] = callbacks = new List<Delegate>();
        callbacks.Add(callback);
        return new Subscription<T>(this, callback);
    }

    public void Publish<T>(T message)
    {
        List<Delegate> callbacks;
        if (!subscribers.TryGetValue(typeof(T), out callbacks)) return;
        var snapshot = callbacks.ToArray();
        foreach (var callback in snapshot) ((Action<T>)callback).Invoke(message);
    }

    private void Unsubscribe<T>(Action<T> callback)
    {
        List<Delegate> callbacks;
        if (!subscribers.TryGetValue(typeof(T), out callbacks)) return;
        callbacks.Remove(callback);
        if (callbacks.Count == 0) subscribers.Remove(typeof(T));
    }

    private sealed class Subscription<T> : IDisposable
    {
        private GameEventBus bus;
        private Action<T> callback;
        public Subscription(GameEventBus bus, Action<T> callback) { this.bus = bus; this.callback = callback; }
        public void Dispose()
        {
            if (bus == null) return;
            bus.Unsubscribe(callback);
            bus = null;
            callback = null;
        }
    }
}
