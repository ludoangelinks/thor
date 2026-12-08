using CommunityToolkit.Mvvm.ComponentModel;
using Thor.Core.Inheritance;
using Thor.Core.Security;

namespace Thor.App.ViewModels.Editor;

/// <summary>Élément de liste déroulante avec libellé français.</summary>
public sealed record Option<T>(T Value, string Label);

/// <summary>Champ de l'éditeur pouvant hériter de son dossier / profil / valeur par défaut.</summary>
public abstract partial class InheritableFieldBase(string name, string label) : ObservableObject
{
    [ObservableProperty]
    private bool _inherit;

    [ObservableProperty]
    private string _inheritedText = "";

    /// <summary>Nom de la propriété de ConnectionSettings (clé d'héritage).</summary>
    public string Name { get; } = name;

    public string Label { get; } = label;

    public abstract void SetInherited(InheritedValue inherited);

    protected virtual void OnInheritToggled(bool value)
    {
    }

    partial void OnInheritChanged(bool value) => OnInheritToggled(value);
}

/// <summary>Champ typé : « Hériter » coché ⇒ valeur propre nulle ; la valeur héritée est affichée avec sa source.</summary>
public sealed partial class InheritableField<T> : InheritableFieldBase
{
    private T? _inheritedValue;
    private bool _hasInherited;
    private bool _applyingInherited;

    [ObservableProperty]
    private T _value = default!;

    public InheritableField(string name, string label, object? own, Func<T, string>? format = null)
        : base(name, label)
    {
        Format = format;
        if (own is T typed)
        {
            Value = typed;
        }
        else
        {
            Inherit = true;
        }
    }

    private Func<T, string>? Format { get; }

    /// <summary>Valeur à enregistrer : null si hérité.</summary>
    public object? OwnValue => Inherit ? null : Value;

    public override void SetInherited(InheritedValue inherited)
    {
        _hasInherited = true;
        _inheritedValue = inherited.Value is T t ? t : default;
        InheritedText = $"Hérité : {Describe(_inheritedValue)} — {inherited.Source.Label}";
        if (Inherit)
        {
            ShowInherited();
        }
        else if (Value is null && _inheritedValue is not null)
        {
            Value = _inheritedValue;
        }
    }

    protected override void OnInheritToggled(bool value)
    {
        if (value && _hasInherited)
        {
            ShowInherited();
        }
    }

    /// <summary>La valeur héritée sert de proposition : la modifier décoche « Hériter ».</summary>
    partial void OnValueChanged(T value)
    {
        if (Inherit && !_applyingInherited && !EqualityComparer<T>.Default.Equals(value, _inheritedValue))
        {
            Inherit = false;
        }
    }

    private void ShowInherited()
    {
        _applyingInherited = true;
        try
        {
            Value = _inheritedValue!;
        }
        finally
        {
            _applyingInherited = false;
        }
    }

    private string Describe(T? value) => value switch
    {
        null => "(vide)",
        string { Length: 0 } => "(vide)",
        bool b => b ? "Oui" : "Non",
        _ => Format is not null ? Format(value) : value.ToString() ?? "",
    };
}

/// <summary>Champ secret : jamais réaffiché en clair ; chiffré à l'enregistrement.</summary>
public sealed partial class SecretField : InheritableFieldBase
{
    private string? _stored;

    public SecretField(string name, string label, string? own)
        : base(name, label)
    {
        _stored = own;
        Inherit = own is null;
    }

    /// <summary>Nouvelle saisie (null = inchangé) ; une saisie décoche « Hériter ».</summary>
    public string? Pending
    {
        get;
        set
        {
            field = value;
            if (!string.IsNullOrEmpty(value))
            {
                Inherit = false;
            }
        }
    }

    public bool HasStored => !string.IsNullOrEmpty(_stored);

    public string Placeholder => HasStored ? "Mot de passe enregistré (laisser vide pour le conserver)" : "";

    public override void SetInherited(InheritedValue inherited) =>
        InheritedText = $"Hérité : {(inherited.Value is string { Length: > 0 } ? "●●●●●●●●" : "(aucun)")} — {inherited.Source.Label}";

    /// <summary>Valeur chiffrée à enregistrer (null si hérité), via le protecteur.</summary>
    public string? ToEncrypted(ISecretProtector protector)
    {
        if (Inherit)
        {
            return null;
        }

        if (string.IsNullOrEmpty(Pending))
        {
            return string.IsNullOrEmpty(_stored) ? null : _stored;
        }

        // mémorisé : un enregistrement suivant sans nouvelle saisie (panneau Configuration) garde ce mot de passe
        _stored = protector.Protect(Pending.AsSpan());
        OnPropertyChanged(nameof(Placeholder));
        return _stored;
    }
}
