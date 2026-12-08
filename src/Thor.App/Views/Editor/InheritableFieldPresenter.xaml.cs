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
