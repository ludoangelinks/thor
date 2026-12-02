using System.Windows;
using System.Windows.Media;
using Thor.Core.Logging;
using Thor.Core.Model;
using Wpf.Ui.Controls;

namespace Thor.App.Icons;

public sealed record NodeIconInfo(string Id, string Label, Geometry? Outline, Geometry? Solid, Brush? Brush);

/// <summary>Catalogue des icônes de nœuds définies dans Resources/NodeIcons.xaml.</summary>
public static class NodeIconCatalog
{
    private const string DefaultLabel = "Par défaut";

    private static readonly (string Id, string Label)[] Definitions =
    [
        ("folder", "Dossier"),
        ("server-windows", "Serveur Windows"),
        ("server-linux", "Serveur Linux"),
        ("server", "Serveur"),
        ("workstation", "Poste de travail"),
        ("desktop", "Poste de travail (tour)"),
        ("laptop", "Portable"),
        ("firewall", "Pare-feu"),
        ("switch", "Switch"),
        ("router", "Routeur"),
        ("wifi-ap", "Point d'accès Wi-Fi"),
        ("wifi", "Wi-Fi"),
        ("network", "Équipement réseau"),
        ("website", "Site web"),
        ("website-page", "Site web (page)"),
        ("database", "Base de données"),
        ("storage", "Stockage"),
        ("nas", "NAS"),
        ("hypervisor", "Hyperviseur"),
        ("virtual-machine", "Machine virtuelle"),
        ("container", "Conteneur"),
        ("cloud", "Cloud"),
        ("printer", "Imprimante"),
        ("phone", "Téléphone IP"),
        ("camera", "Caméra Wi-Fi"),
        ("camera-dome", "Caméra dôme"),
        ("ups", "Onduleur"),
        ("terminal", "Terminal / console"),
        ("building", "Site / bâtiment"),
        ("mobile", "Smartphone / tablette"),
    ];

    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["remote-desktop"] = "workstation",
        ["iot"] = "network",
    };

    private static IReadOnlyList<NodeIconInfo>? _all;
    private static IReadOnlyList<NodeIconInfo>? _choices;
    private static NodeIconInfo? _default;

    public static NodeIconInfo Default => _default ?? LoadDefault();

    public static IReadOnlyList<NodeIconInfo> All => _all is { Count: > 0 } all ? all : _all = Load();

    public static IReadOnlyList<NodeIconInfo> Choices => _choices is { Count: > 1 } c ? c : _choices = [Default, .. All];

    public static NodeIconInfo? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        var key = Aliases.TryGetValue(id, out var alias) ? alias : id;
        return All.FirstOrDefault(i => string.Equals(i.Id, key, StringComparison.Ordinal));
    }

    /// <summary>Icône sans choix explicite : dossier, sinon d'après le port effectif (22, 3389, 443), sinon le protocole.</summary>
    public static NodeIconInfo DefaultFor(ProtocolKind? protocol, int? port)
    {
        var id = protocol is null ? "folder" : port switch
        {
            22 => "terminal",
            3389 => "server-windows",
            443 => "website",
            _ => protocol switch
            {
                ProtocolKind.Rdp => "server-windows",
                ProtocolKind.Web => "website",
                _ => "terminal",
            },
        };
        return Find(id) ?? Default;
    }

    public static NodeIconInfo DefaultFor(TreeNode node) =>
        node is SessionNode session ? DefaultFor(session.Protocol, EffectivePort(node)) : DefaultFor(null, null);

    public static NodeIconInfo? Resolve(TreeNode node) => Find(node.Icon);

    public static NodeIconInfo ResolveOrDefault(TreeNode node) => Resolve(node) ?? DefaultFor(node);

    public static int? EffectivePort(TreeNode? node)
    {
        for (; node is not null; node = node.Parent)
        {
            if (node.Settings.Port is { } port)
            {
                return port == ConnectionDefaults.ProtocolDefaultPort ? null : port;
            }
        }
        return null;
    }

    private static NodeIconInfo LoadDefault()
    {
        var app = Application.Current;
        var outline = Lookup<Geometry>(app, "NodeIcon.default");
        var info = new NodeIconInfo("", DefaultLabel, outline, null, Lookup<Brush>(app, "NodeIconBrush"));
        if (outline is not null)
        {
            _default = info;
        }
        return info;
    }

    private static IReadOnlyList<NodeIconInfo> Load()
    {
        var app = Application.Current;
        var brush = Lookup<Brush>(app, "NodeIconBrush");
        var list = new List<NodeIconInfo>(Definitions.Length);
        foreach (var (id, label) in Definitions)
        {
            var outline = Lookup<Geometry>(app, "NodeIcon." + id);
            if (outline is null)
            {
                AppLog.Warn($"Icône de nœud introuvable : NodeIcon.{id}");
                continue;
            }

            list.Add(new NodeIconInfo(id, label, outline, Lookup<Geometry>(app, "NodeIconSolid." + id), brush));
        }
        return list;
    }

    private static T? Lookup<T>(Application? app, string key) where T : class => app?.TryFindResource(key) as T;
}
