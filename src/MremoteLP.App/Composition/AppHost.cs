using System.Diagnostics.CodeAnalysis;

namespace MremoteLP.App.Composition;

public sealed class AppHost
{
    private readonly Dictionary<Type, object> _instances = [];
    private readonly Dictionary<Type, Func<AppHost, object>> _factories = [];
    private readonly object _gate = new();

    public static AppHost Current { get; } = new();

    public void Add<T>(T instance) where T : class
    {
        lock (_gate)
        {
            if (_instances.ContainsKey(typeof(T)) || _factories.ContainsKey(typeof(T)))
            {
                throw new InvalidOperationException($"Le service {typeof(T).Name} est déjà enregistré.");
            }

            _instances[typeof(T)] = instance;
        }
    }

    public void AddLazy<T>(Func<AppHost, T> factory) where T : class
    {
        lock (_gate)
        {
            if (_instances.ContainsKey(typeof(T)) || _factories.ContainsKey(typeof(T)))
            {
                throw new InvalidOperationException($"Le service {typeof(T).Name} est déjà enregistré.");
            }

            _factories[typeof(T)] = h => factory(h);
        }
    }

    public T Get<T>() where T : class =>
        TryGet<T>(out var instance)
            ? instance
            : throw new InvalidOperationException($"Le service {typeof(T).Name} n'est pas enregistré.");

    public bool TryGet<T>([NotNullWhen(true)] out T? instance) where T : class
    {
        Func<AppHost, object>? factory;
        lock (_gate)
        {
            if (_instances.TryGetValue(typeof(T), out var existing))
            {
                instance = (T)existing;
                return true;
            }

            _factories.TryGetValue(typeof(T), out factory);
        }

        if (factory is null)
        {
            instance = null;
            return false;
        }

        var created = (T)factory(this);
        lock (_gate)
        {
            if (_instances.TryGetValue(typeof(T), out var existing))
            {
                instance = (T)existing;
                return true;
            }

            _instances[typeof(T)] = created;
            _factories.Remove(typeof(T));
        }

        instance = created;
        return true;
    }
}
