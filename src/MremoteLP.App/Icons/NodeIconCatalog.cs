using System.Windows;
using System.Windows.Media;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Icons;

public sealed record NodeIconInfo(
    string Id,
    string Label,
    Geometry? Outline,
    Geometry? OutlineAccent,
    Geometry? Solid,
    Geometry? SolidAccent,
    Brush? Primary,
    Brush? Secondary);

/// <summary>Catalogue des icônes de nœuds définies dans Resources/NodeIcons.xaml.</summary>
public static class NodeIconCatalog
{
    private static readonly (string Id, string Label)[] Definitions =
    [
        ("server", "Serveur"),
        ("server-linux", "Linux"),
        ("server-windows", "Serveur Windows"),
        ("switch", "Switch"),
        ("firewall", "Pare-feu"),
        ("router", "Routeur"),
        ("workstation", "Poste de travail"),
        ("remote-desktop", "Bureau à distance"),
        ("cloud", "Cloud"),
        ("database", "Base de données"),
        ("iot", "IoT / objet connecté"),
        ("laptop", "Portable"),
        ("wifi-ap", "Point d'accès Wi-Fi"),
        ("network", "Équipement réseau"),
        ("website", "Site web"),
        ("storage", "Stockage / NAS"),
        ("hypervisor", "Hyperviseur"),
        ("virtual-machine", "Machine virtuelle"),
        ("container", "Conteneur"),
        ("printer", "Imprimante"),
        ("phone", "Téléphone IP"),
        ("camera", "Caméra"),
        ("ups", "Onduleur"),
        ("terminal", "Terminal / console"),
        ("building", "Site / bâtiment"),
        ("mobile", "Smartphone / tablette"),
    ];

    private static IReadOnlyList<NodeIconInfo>? _all;
    private static IReadOnlyList<NodeIconInfo>? _choices;

    public static NodeIconInfo Default { get; } = new("", "Par défaut", null, null, null, null, null, null);

    public static IReadOnlyList<NodeIconInfo> All => _all is { Count: > 0 } all ? all : _all = Load();

    public static IReadOnlyList<NodeIconInfo> Choices => _choices is { Count: > 1 } c ? c : _choices = [Default, .. All];

    public static NodeIconInfo? Find(string? id) =>
        string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.Ordinal));

    public static SymbolRegular DefaultSymbol(ProtocolKind? protocol, bool folderExpanded = false) => protocol switch
    {
        null => folderExpanded ? SymbolRegular.FolderOpen24 : SymbolRegular.Folder24,
        ProtocolKind.Rdp => SymbolRegular.Desktop24,
        ProtocolKind.Web => SymbolRegular.Globe24,
        _ => SymbolRegular.WindowConsole20,
    };

    public static NodeIconInfo? Resolve(TreeNode node) => Find(node.Icon);

    private static IReadOnlyList<NodeIconInfo> Load()
    {
        var app = Application.Current;
        var list = new List<NodeIconInfo>(Definitions.Length);
        foreach (var (id, label) in Definitions)
        {
            var outline = Lookup<Geometry>(app, "NodeIcon." + id);
            var solid = Lookup<Geometry>(app, "NodeIconSolid." + id);
            if (outline is null && solid is null)
            {
                AppLog.Warn($"Icône de nœud introuvable : NodeIcon.{id}");
                continue;
            }

            list.Add(new NodeIconInfo(
                id,
                label,
                outline,
                Lookup<Geometry>(app, "NodeIconAccent." + id),
                solid,
                Lookup<Geometry>(app, "NodeIconSolidAccent." + id),
                Lookup<Brush>(app, "NodeIconBrush." + id) ?? Lookup<Brush>(app, "NodeIconBrush"),
                Lookup<Brush>(app, "NodeIconAccentBrush." + id) ?? Lookup<Brush>(app, "NodeIconAccentBrush")));
        }
        return list;
    }

    private static T? Lookup<T>(Application? app, string key) where T : class => app?.TryFindResource(key) as T;
}