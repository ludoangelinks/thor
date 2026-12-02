using CommunityToolkit.Mvvm.ComponentModel;
using MremoteLP.Core.Model;

namespace MremoteLP.App.ViewModels.Editor;

/// <summary>Ligne éditable d'un tunnel (-L, -R, -D).</summary>
public sealed partial class TunnelRowViewModel : ObservableObject
{
    private readonly Guid _id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsDestination))]
    private TunnelKind _kind;

    [ObservableProperty]
    private string _bindAddress = "127.0.0.1";

    [ObservableProperty]
    private int _bindPort;

    [ObservableProperty]
    private string? _destinationHost;

    [ObservableProperty]
    private int? _destinationPort;

    [ObservableProperty]
    private bool _autoStart = true;

    [ObservableProperty]
    private string? _description;

    public TunnelRowViewModel(TunnelDefinition? source = null)
    {
        _id = source?.Id ?? Guid.NewGuid();
        if (source is null)
        {
            DestinationHost = "localhost";
            return;
        }

        Kind = source.Kind;
        BindAddress = source.BindAddress;
        BindPort = source.BindPort;
        DestinationHost = source.DestinationHost;
        DestinationPort = source.DestinationPort;
        AutoStart = source.AutoStart;
        Description = source.Description;
    }

    public static IReadOnlyList<Option<TunnelKind>> Kinds { get; } =
    [
        new(TunnelKind.Local, "Local (-L)"),
        new(TunnelKind.Remote, "Distant (-R)"),
        new(TunnelKind.Dynamic, "Dynamique (-D)"),
    ];

    public bool NeedsDestination => Kind != TunnelKind.Dynamic;

    /// <summary>Message d'erreur FR ou null si la ligne est valide.</summary>
    public string? Validate()
    {
        if (BindPort is < 1 or > 65535)
        {
            return "Un tunnel a un port d'écoute invalide (1 à 65535).";
        }

        if (NeedsDestination && (string.IsNullOrWhiteSpace(DestinationHost) || DestinationPort is null or < 1 or > 65535))
        {
            return "Un tunnel -L/-R doit avoir une destination (hôte et port valides).";
        }

        return null;
    }

    public TunnelDefinition ToModel() => new()
    {
        Id = _id,
        Kind = Kind,
        BindAddress = string.IsNullOrWhiteSpace(BindAddress) ? "127.0.0.1" : BindAddress.Trim(),
        BindPort = BindPort,
        DestinationHost = NeedsDestination ? DestinationHost?.Trim() : null,
        DestinationPort = NeedsDestination ? DestinationPort : null,
        AutoStart = AutoStart,
        Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
    };
}
