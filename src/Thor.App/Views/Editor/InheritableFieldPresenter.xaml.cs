using System.Windows;
using System.Windows.Controls;
using Thor.App.ViewModels.Editor;

namespace Thor.App.Views.Editor;

/// <summary>Présente un éditeur avec la case « Hériter » et la valeur/source héritées.</summary>
public partial class InheritableFieldPresenter : ContentControl
{
    public static readonly DependencyProperty FieldProperty =
        DependencyProperty.Register(nameof(Field), typeof(InheritableFieldBase), typeof(InheritableFieldPresenter));

    public static readonly DependencyProperty CompactProperty =
        DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(InheritableFieldPresenter));

    public InheritableFieldPresenter()
    {
        InitializeComponent();
    }

    /// <summary>Comportement attaché : relie un PasswordBox à un SecretField (mot de passe de la passerelle) sans code-behind dédié.</summary>
    public static readonly DependencyProperty SecretProperty =
        DependencyProperty.RegisterAttached("Secret", typeof(SecretField), typeof(InheritableFieldPresenter),
            new PropertyMetadata(null, OnSecretChanged));

    /// <summary>Vrai : la saisie est validée à la perte du focus puis le champ est vidé (panneau Configuration).</summary>
    public static readonly DependencyProperty CommitOnLostFocusProperty =
        DependencyProperty.RegisterAttached("CommitOnLostFocus", typeof(bool), typeof(InheritableFieldPresenter), new PropertyMetadata(false));

    public static SecretField? GetSecret(DependencyObject d) => (SecretField?)d.GetValue(SecretProperty);

    public static void SetSecret(DependencyObject d, SecretField? value) => d.SetValue(SecretProperty, value);

    public static bool GetCommitOnLostFocus(DependencyObject d) => (bool)d.GetValue(CommitOnLostFocusProperty);

    public static void SetCommitOnLostFocus(DependencyObject d, bool value) => d.SetValue(CommitOnLostFocusProperty, value);

    private static void OnSecretChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box)
        {
            return;
        }

        box.PasswordChanged -= OnBoxPasswordChanged;
        box.LostFocus -= OnBoxLostFocus;
        if (e.NewValue is not null)
        {
            box.PasswordChanged += OnBoxPasswordChanged;
            box.LostFocus += OnBoxLostFocus;
        }
    }

    private static void OnBoxPasswordChanged(object sender, RoutedEventArgs e)
    {
        var box = (PasswordBox)sender;
        if (!GetCommitOnLostFocus(box) && GetSecret(box) is { } field)
        {
            field.Pending = box.Password;
        }
    }

    private static void OnBoxLostFocus(object sender, RoutedEventArgs e)
    {
        var box = (PasswordBox)sender;
        if (!GetCommitOnLostFocus(box) || GetSecret(box) is not { } field || box.Password.Length == 0)
        {
            return;
        }

        field.Pending = box.Password;
        box.Clear();
        (box.DataContext as SessionEditorViewModel)?.MarkEdited();
    }

    public InheritableFieldBase? Field
    {
        get => (InheritableFieldBase?)GetValue(FieldProperty);
        set => SetValue(FieldProperty, value);
    }

    /// <summary>Présentation resserrée (panneau Configuration) : libellé étroit, case sans texte, valeur héritée en info-bulle.</summary>
    public bool Compact
    {
        get => (bool)GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }
}
