using System.Windows;
using System.Windows.Controls;
using MremoteLP.App.ViewModels.Editor;

namespace MremoteLP.App.Views.Editor;

/// <summary>Présente un éditeur avec la case « Hériter » et la valeur/source héritées.</summary>
public partial class InheritableFieldPresenter : ContentControl
{
    public static readonly DependencyProperty FieldProperty =
        DependencyProperty.Register(nameof(Field), typeof(InheritableFieldBase), typeof(InheritableFieldPresenter));

    public InheritableFieldPresenter()
    {
        InitializeComponent();
    }

    public InheritableFieldBase? Field
    {
        get => (InheritableFieldBase?)GetValue(FieldProperty);
        set => SetValue(FieldProperty, value);
    }
}
