using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thor.App.Composition;
using Thor.App.Icons;
using Thor.Core.Inheritance;
using Thor.Core.Model;
using Thor.Core.Security;

namespace Thor.App.ViewModels.Editor;

/// <summary>Éditeur d'un dossier ou d'une session sur un seul écran. Les modifications ne sont appliquées au nœud qu'à l'enregistrement.</summary>
public sealed partial class SessionEditorViewModel : ObservableObject
{
    private readonly TreeNode _node;
    private readonly IInheritanceResolver _resolver;
    private readonly ISecretProtector _protector;
    private readonly List<InheritableFieldBase> _fields = [];
    private bool _loading = true;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSsh), nameof(ShowRdp), nameof(ShowWeb), nameof(PreviewIcon))]
    private ProtocolKind _protocol;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewIcon))]
    private NodeIconInfo _selectedIcon;

    private readonly string? _initialIcon;
    private readonly NodeIconInfo _initialSelectedIcon;

    [ObservableProperty]
    private string _host;

    [ObservableProperty]
    private string? _notes;

    [ObservableProperty]
    private bool _isFavorite;

    [ObservableProperty]
    private Option<Guid?>? _selectedProfile;

    [ObservableProperty]
    private Option<FolderNode>? _selectedLocation;

    [ObservableProperty]
    private string? _error;

    public SessionEditorViewModel(AppHost host, TreeNode node, bool isNew)
    {
        _node = node;
        IsNew = isNew;
        _resolver = host.Get<IInheritanceResolver>();
        _protector = host.Get<ISecretProtector>();
        var document = host.Get<Thor.Core.Persistence.ISessionStore>().Document;
        var session = node as SessionNode;
        var s = node.Settings;

        _name = node.Name;
        _protocol = session?.Protocol ?? ProtocolKind.Ssh;
        _host = session?.Host ?? "";
        _notes = session?.Notes;
        _isFavorite = node.IsFavorite;
        _initialIcon = node.Icon;
        _selectedIcon = _initialSelectedIcon = NodeIconCatalog.Find(node.Icon) ?? NodeIconCatalog.Default;

        Locations = isNew ? EditorLocations.Build(document.Root) : [];
        _selectedLocation = Locations.FirstOrDefault(l => ReferenceEquals(l.Value, node.Parent)) ?? Locations.FirstOrDefault();

        Profiles = [new(null, "(aucun profil)"), .. document.CredentialProfiles.Select(p => new Option<Guid?>(p.Id, p.Name))];
        _selectedProfile = Profiles.FirstOrDefault(p => p.Value == s.CredentialProfileId) ?? Profiles[0];

        Port = Add(new InheritableField<int>(nameof(s.Port), "Port", s.Port));
        Username = Add(new InheritableField<string>(nameof(s.Username), "Identifiant", s.Username));
        Domain = Add(new InheritableField<string>(nameof(s.Domain), "Domaine", s.Domain));
        Password = Add(new SecretField(nameof(s.PasswordEnc), "Mot de passe", s.PasswordEnc));
        Passphrase = Add(new SecretField(nameof(s.PrivateKeyPassphraseEnc), "Phrase secrète de la clé", s.PrivateKeyPassphraseEnc));
        if (isNew && node is FolderNode)
        {
            Port.Inherit = false;
            Port.Value = ConnectionDefaults.ProtocolDefaultPort;
        }

        SshAuth = Add(new InheritableField<SshAuthMethod>(nameof(s.SshAuthMethod), "Authentification", s.SshAuthMethod));
        KeyPath = Add(new InheritableField<string>(nameof(s.PrivateKeyPath), "Clé privée", s.PrivateKeyPath));
        KeepAlive = Add(new InheritableField<int>(nameof(s.SshKeepAliveSeconds), "Keepalive (s)", s.SshKeepAliveSeconds));
        KeepAlive.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(InheritableField<int>.Value))
            {
                OnPropertyChanged(nameof(KeepAliveDisabled));
            }
        };
        TermType = Add(new InheritableField<string>(nameof(s.SshTerminalType), "Type de terminal", s.SshTerminalType));
        RdpResolution = Add(new InheritableField<RdpResolutionMode>(nameof(s.RdpResolutionMode), "Résolution", s.RdpResolutionMode));
        RdpWidth = Add(new InheritableField<int>(nameof(s.RdpWidth), "Largeur", s.RdpWidth));
        RdpHeight = Add(new InheritableField<int>(nameof(s.RdpHeight), "Hauteur", s.RdpHeight));
        RdpNla = Add(new InheritableField<bool>(nameof(s.RdpUseNla), "Authentification NLA", s.RdpUseNla));
        RdpClipboard = Add(new InheritableField<bool>(nameof(s.RdpRedirectClipboard), "Presse-papiers", s.RdpRedirectClipboard));
        RdpDrives = Add(new InheritableField<bool>(nameof(s.RdpRedirectDrives), "Lecteurs locaux", s.RdpRedirectDrives));
        RdpAudio = Add(new InheritableField<RdpAudioMode>(nameof(s.RdpAudioMode), "Son", s.RdpAudioMode));
        RdpFullScreen = Add(new InheritableField<bool>(nameof(s.RdpStartFullScreen), "Plein écran au démarrage", s.RdpStartFullScreen));
        RdpAdmin = Add(new InheritableField<bool>(nameof(s.RdpAdminSession), "Session d'administration", s.RdpAdminSession));
        RdpLoadBalanceInfo = Add(new InheritableField<string>(nameof(s.RdpLoadBalanceInfo), "Broker / collection (LoadBalanceInfo)", s.RdpLoadBalanceInfo));
        RdpGatewayUsage = Add(new InheritableField<RdpGatewayUsage>(nameof(s.RdpGatewayUsage), "Passerelle RD", s.RdpGatewayUsage));
        RdpGatewayHostname = Add(new InheritableField<string>(nameof(s.RdpGatewayHostname), "Hôte de la passerelle", s.RdpGatewayHostname));
        RdpGatewayCredentials = Add(new InheritableField<RdpGatewayCredentialsMode>(nameof(s.RdpGatewayCredentials), "Identifiants de la passerelle", s.RdpGatewayCredentials));
        RdpGatewayUsername = Add(new InheritableField<string>(nameof(s.RdpGatewayUsername), "Identifiant de la passerelle", s.RdpGatewayUsername));
        RdpGatewayDomain = Add(new InheritableField<string>(nameof(s.RdpGatewayDomain), "Domaine de la passerelle", s.RdpGatewayDomain));
        RdpGatewayPassword = Add(new SecretField(nameof(s.RdpGatewayPasswordEnc), "Mot de passe de la passerelle", s.RdpGatewayPasswordEnc));
        RdpGatewayUsage.PropertyChanged += OnGatewayFieldChanged;
        RdpGatewayCredentials.PropertyChanged += OnGatewayFieldChanged;
        WebScheme = Add(new InheritableField<string>(nameof(s.WebScheme), "Schéma", s.WebScheme));
        WebPath = Add(new InheritableField<string>(nameof(s.WebPath), "Chemin", s.WebPath));
        Color = Add(new InheritableField<string>(nameof(s.Color), "Couleur", s.Color));

        Jump = new JumpHostListViewModel(document.EnumerateSessions().Where(x => x.Id != node.Id), s.JumpHostChain);
        if (session is not null)
        {
            Tunnels = new ObservableCollection<TunnelRowViewModel>(session.Tunnels.Select(t => new TunnelRowViewModel(t)));
        }

        _loading = false;
        RefreshInherited();
        PropertyChanged += OnOwnPropertyChanged;
        foreach (var field in _fields)
        {
            field.PropertyChanged += OnFieldChanged;
        }
    }

    /// <summary>Une valeur saisie a changé (champ validé) : sert à l'enregistrement automatique du panneau Configuration.</summary>
    public event EventHandler? Edited;

    /// <summary>Signale une saisie que la liaison ne voit pas (mot de passe).</summary>
    public void MarkEdited() => Edited?.Invoke(this, EventArgs.Empty);

    private void OnOwnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Name) or nameof(Protocol) or nameof(SelectedIcon) or nameof(Host) or nameof(Notes)
            or nameof(IsFavorite) or nameof(SelectedProfile))
        {
            MarkEdited();
        }
    }

    private void OnFieldChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "Value" or nameof(InheritableFieldBase.Inherit))
        {
            MarkEdited();
        }
    }

    public bool IsNew { get; }

    public bool IsFolder => _node is FolderNode;

    public bool IsSession => !IsFolder;

    public string WindowTitle => (IsNew, IsFolder) switch
    {
        (true, true) => "Nouveau dossier",
        (true, false) => "Nouvelle session",
        (false, true) => "Modifier le dossier",
        _ => "Modifier la session",
    };

    public bool ShowSsh => IsFolder || Protocol == ProtocolKind.Ssh;
    public bool ShowRdp => IsFolder || Protocol == ProtocolKind.Rdp;
    public bool ShowWeb => IsFolder || Protocol == ProtocolKind.Web;

    public static IReadOnlyList<NodeIconInfo> IconChoices => NodeIconCatalog.Choices;

    public NodeIconInfo PreviewIcon => NodeIconCatalog.Find(SelectedIcon.Id)
        ?? NodeIconCatalog.DefaultFor(IsFolder ? null : Protocol, NodeIconCatalog.EffectivePort(_node));

    public bool Saved { get; private set; }

    public IReadOnlyList<Option<Guid?>> Profiles { get; }

    public IReadOnlyList<Option<FolderNode>> Locations { get; }

    public ObservableCollection<TunnelRowViewModel> Tunnels { get; } = [];

    public JumpHostListViewModel Jump { get; }
    public InheritableField<int> Port { get; }
    public InheritableField<string> Username { get; }
    public InheritableField<string> Domain { get; }
    public SecretField Password { get; }
    public SecretField Passphrase { get; }
    public InheritableField<SshAuthMethod> SshAuth { get; }
    public InheritableField<string> KeyPath { get; }
    public InheritableField<int> KeepAlive { get; }

    /// <summary>Keepalive SSH à 0 (aucun paquet de maintien) ; décocher revient à l'héritage, ou à la valeur par défaut.</summary>
    public bool KeepAliveDisabled
    {
        get => KeepAlive.Value <= 0;
        set
        {
            if (value == KeepAliveDisabled)
            {
                return;
            }

            if (value)
            {
                KeepAlive.Inherit = false;
                KeepAlive.Value = 0;
                return;
            }

            KeepAlive.Inherit = true;
            if (KeepAlive.Value <= 0)
            {
                KeepAlive.Inherit = false;
                KeepAlive.Value = ConnectionDefaults.SshKeepAliveSeconds;
            }
        }
    }
    public InheritableField<string> TermType { get; }
    public InheritableField<RdpResolutionMode> RdpResolution { get; }
    public InheritableField<int> RdpWidth { get; }
    public InheritableField<int> RdpHeight { get; }
    public InheritableField<bool> RdpNla { get; }
    public InheritableField<bool> RdpClipboard { get; }
    public InheritableField<bool> RdpDrives { get; }
    public InheritableField<RdpAudioMode> RdpAudio { get; }
    public InheritableField<bool> RdpFullScreen { get; }
    public InheritableField<bool> RdpAdmin { get; }
    public InheritableField<string> RdpLoadBalanceInfo { get; }
    public InheritableField<RdpGatewayUsage> RdpGatewayUsage { get; }
    public InheritableField<string> RdpGatewayHostname { get; }
    public InheritableField<RdpGatewayCredentialsMode> RdpGatewayCredentials { get; }
    public InheritableField<string> RdpGatewayUsername { get; }
    public InheritableField<string> RdpGatewayDomain { get; }
    public SecretField RdpGatewayPassword { get; }

    /// <summary>Valeur effective de « Passerelle RD » différente de « Jamais » : active les champs de la passerelle.</summary>
    public bool IsGatewayEnabled => RdpGatewayUsage.Value != Thor.Core.Model.RdpGatewayUsage.Never;

    /// <summary>Identifiants propres à la passerelle (valeur effective).</summary>
    public bool UsesOwnGatewayCredentials => RdpGatewayCredentials.Value == RdpGatewayCredentialsMode.Own;

    private void OnGatewayFieldChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsGatewayEnabled));
        OnPropertyChanged(nameof(UsesOwnGatewayCredentials));
    }

    public static IReadOnlyList<Option<RdpGatewayUsage>> GatewayUsageOptions { get; } =
    [
        new(Thor.Core.Model.RdpGatewayUsage.Never, "Jamais"), new(Thor.Core.Model.RdpGatewayUsage.Always, "Toujours"),
        new(Thor.Core.Model.RdpGatewayUsage.Detect, "Automatique (sauf adresses locales)"),
    ];

    public static IReadOnlyList<Option<RdpGatewayCredentialsMode>> GatewayCredentialOptions { get; } =
    [
        new(RdpGatewayCredentialsMode.SameAsSession, "Mêmes que la session"), new(RdpGatewayCredentialsMode.Own, "Identifiants propres"),
        new(RdpGatewayCredentialsMode.Prompt, "Demander à la connexion"),
    ];

    public InheritableField<string> WebScheme { get; }
    public InheritableField<string> WebPath { get; }
    public InheritableField<string> Color { get; }

    public static IReadOnlyList<Option<ProtocolKind>> Protocols { get; } =
        [new(ProtocolKind.Ssh, "SSH"), new(ProtocolKind.Rdp, "RDP"), new(ProtocolKind.Web, "Web")];

    public static IReadOnlyList<Option<SshAuthMethod>> SshAuthOptions { get; } =
    [
        new(SshAuthMethod.Auto, "Automatique"), new(SshAuthMethod.Password, "Mot de passe"),
        new(SshAuthMethod.PrivateKey, "Clé privée"), new(SshAuthMethod.KeyboardInteractive, "Clavier interactif"),
    ];

    public static IReadOnlyList<Option<RdpResolutionMode>> ResolutionOptions { get; } =
    [
        new(RdpResolutionMode.FitToWindow, "Ajustée à la fenêtre"), new(RdpResolutionMode.Fixed, "Fixe"),
        new(RdpResolutionMode.FullScreen, "Plein écran"),
    ];

    public static IReadOnlyList<Option<RdpAudioMode>> AudioOptions { get; } =
        [new(RdpAudioMode.Local, "Sur ce poste"), new(RdpAudioMode.Remote, "Sur le serveur"), new(RdpAudioMode.None, "Aucun")];

    public static IReadOnlyList<Option<string>> SchemeOptions { get; } = [new("https", "https"), new("http", "http")];

    public static IReadOnlyList<Option<string>> ColorOptions { get; } =
    [
        new("", "Aucune"), new("#C62828", "Rouge"), new("#EF6C00", "Orange"), new("#F9A825", "Jaune"),
        new("#2E7D32", "Vert"), new("#1565C0", "Bleu"), new("#6A1B9A", "Violet"), new("#546E7A", "Gris"),
    ];

    partial void OnProtocolChanged(ProtocolKind value) => RefreshInherited();
    partial void OnSelectedProfileChanged(Option<Guid?>? value) => RefreshInherited();

    // Le nœud neuf n'est pas encore rattaché : son parent sert seulement à l'aperçu de l'héritage et de l'icône.
    partial void OnSelectedLocationChanged(Option<FolderNode>? value)
    {
        if (value is not null && IsNew)
        {
            _node.Parent = value.Value;
            RefreshInherited();
            OnPropertyChanged(nameof(PreviewIcon));
        }
    }

    public FolderNode? ChosenParent => IsNew ? SelectedLocation?.Value : null;
    private T Add<T>(T field) where T : InheritableFieldBase
    {
        _fields.Add(field);
        return field;
    }

    /// <summary>Recalcule les valeurs héritées en simulant le profil et le protocole en cours de saisie.</summary>
    private void RefreshInherited()
    {
        if (_loading)
        {
            return;
        }

        var settings = _node.Settings;
        var previousProfile = settings.CredentialProfileId;
        var session = _node as SessionNode;
        var previousProtocol = session?.Protocol;
        settings.CredentialProfileId = SelectedProfile?.Value;
        if (session is not null)
        {
            session.Protocol = Protocol;
        }

        try
        {
            foreach (var field in _fields)
            {
                field.SetInherited(_resolver.GetInheritedValue(_node, field.Name));
            }

            Jump.SetInherited(_resolver.GetInheritedValue(_node, Jump.Name));
        }
        finally
        {
            settings.CredentialProfileId = previousProfile;
            if (session is not null && previousProtocol is { } p)
            {
                session.Protocol = p;
            }
        }
    }

    [RelayCommand]
    private void AddTunnel() => Tunnels.Add(new TunnelRowViewModel());

    [RelayCommand]
    private void RemoveTunnel(TunnelRowViewModel? row)
    {
        if (row is not null)
        {
            Tunnels.Remove(row);
        }
    }

    /// <summary>Valide et applique les valeurs au nœud. Renvoie false (avec Error) si invalide.</summary>
    public bool TryApply()
    {
        Error = Validate();
        if (Error is not null)
        {
            return false;
        }

        try
        {
            var s = _node.Settings;
            s.CredentialProfileId = SelectedProfile?.Value;
            s.Port = OwnInt(Port);
            s.Username = OwnText(Username);
            s.Domain = OwnText(Domain);
            s.PasswordEnc = Password.ToEncrypted(_protector);
            s.PrivateKeyPassphraseEnc = Passphrase.ToEncrypted(_protector);
            s.SshAuthMethod = SshAuth.Inherit ? null : SshAuth.Value;
            s.PrivateKeyPath = OwnText(KeyPath);
            s.SshKeepAliveSeconds = OwnInt(KeepAlive);
            s.SshTerminalType = OwnText(TermType);
            s.JumpHostChain = Jump.OwnValue;
            s.RdpResolutionMode = RdpResolution.Inherit ? null : RdpResolution.Value;
            s.RdpWidth = OwnInt(RdpWidth);
            s.RdpHeight = OwnInt(RdpHeight);
            s.RdpUseNla = OwnBool(RdpNla);
            s.RdpRedirectClipboard = OwnBool(RdpClipboard);
            s.RdpRedirectDrives = OwnBool(RdpDrives);
            s.RdpAudioMode = RdpAudio.Inherit ? null : RdpAudio.Value;
            s.RdpStartFullScreen = OwnBool(RdpFullScreen);
            s.RdpAdminSession = OwnBool(RdpAdmin);
            s.RdpLoadBalanceInfo = OwnText(RdpLoadBalanceInfo);
            s.RdpGatewayUsage = RdpGatewayUsage.Inherit ? null : RdpGatewayUsage.Value;
            s.RdpGatewayHostname = OwnText(RdpGatewayHostname);
            s.RdpGatewayCredentials = RdpGatewayCredentials.Inherit ? null : RdpGatewayCredentials.Value;
            s.RdpGatewayUsername = OwnText(RdpGatewayUsername);
            s.RdpGatewayDomain = OwnText(RdpGatewayDomain);
            s.RdpGatewayPasswordEnc = RdpGatewayPassword.ToEncrypted(_protector);
            s.WebScheme = OwnText(WebScheme);
            s.WebPath = OwnText(WebPath);
            s.Color = OwnText(Color);
            Password.Pending = null;
            Passphrase.Pending = null;
            RdpGatewayPassword.Pending = null;
        }
        catch (SecretsLockedException)
        {
            Error = "Les secrets sont verrouillés : déverrouillez le mot de passe maître avant d'enregistrer un mot de passe.";
            return false;
        }

        _node.Icon = ReferenceEquals(SelectedIcon, _initialSelectedIcon)
            ? _initialIcon
            : (string.IsNullOrEmpty(SelectedIcon.Id) ? null : SelectedIcon.Id);
        _node.Name = string.IsNullOrWhiteSpace(Name) ? Host.Trim() : Name.Trim();
        _node.IsFavorite = IsFavorite;
        if (_node is SessionNode session)
        {
            session.Protocol = Protocol;
            session.Host = Host.Trim();
            if (Protocol == ProtocolKind.Web && WebAddress.TryParse(session.Host, out var url) && url is not null)
            {
                url.ApplyTo(session);
            }
            session.Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes;
            session.Tunnels = Tunnels.Select(t => t.ToModel()).ToList();
        }

        Saved = true;
        return true;
    }

    private string? Validate()
    {
        if (IsSession && string.IsNullOrWhiteSpace(Host))
        {
            return "L'hôte est obligatoire.";
        }

        if (IsFolder && string.IsNullOrWhiteSpace(Name))
        {
            return "Le nom du dossier est obligatoire.";
        }

        if (!Port.Inherit && Port.Value is < 0 or > 65535)
        {
            return "Le port doit être compris entre 1 et 65535.";
        }

        return IsSession ? Tunnels.Select(t => t.Validate()).FirstOrDefault(m => m is not null) : null;
    }

    private static int? OwnInt(InheritableField<int> f) => f.Inherit ? null : f.Value;
    private static bool? OwnBool(InheritableField<bool> f) => f.Inherit ? null : f.Value;
    private static string? OwnText(InheritableField<string> f) => f.Inherit ? null : f.Value ?? "";
}
