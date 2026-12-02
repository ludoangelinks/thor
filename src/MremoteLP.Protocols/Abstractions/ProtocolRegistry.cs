using System.Reflection;
using MremoteLP.Core.Model;

namespace MremoteLP.Protocols;

public interface IProtocolFactory
{
    ProtocolKind Protocol { get; }

    IProtocolConnection Create(ConnectionContext context);
}

public sealed class ProtocolRegistry
{
    private readonly Dictionary<ProtocolKind, IProtocolFactory> _factories = [];

    public static ProtocolRegistry DiscoverFrom(params Assembly[] assemblies)
    {
        var registry = new ProtocolRegistry();
        foreach (var assembly in assemblies)
        {
            foreach (var type in assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(IProtocolFactory).IsAssignableFrom(type))
                {
                    continue;
                }

                if (type.GetConstructor(Type.EmptyTypes) is null)
                {
                    continue;
                }

                registry.Register((IProtocolFactory)Activator.CreateInstance(type)!);
            }
        }

        return registry;
    }

    public void Register(IProtocolFactory factory) => _factories[factory.Protocol] = factory;

    public bool IsSupported(ProtocolKind protocol) => _factories.ContainsKey(protocol);

    public IProtocolConnection Create(ConnectionContext context)
    {
        if (!_factories.TryGetValue(context.Session.Protocol, out var factory))
        {
            throw new NotSupportedException($"Le protocole {context.Session.Protocol} n'est pas pris en charge.");
        }

        return factory.Create(context);
    }
}
