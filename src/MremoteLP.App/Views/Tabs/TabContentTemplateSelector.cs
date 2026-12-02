using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MremoteLP.App.ViewModels.Tabs;

namespace MremoteLP.App.Views.Tabs;

/// <summary>Choisit la vue d'un onglet selon son view-model.</summary>
public sealed class TabContentTemplateSelector : DataTemplateSelector
{
    private static readonly DataTemplate Terminal = Make(typeof(TerminalView));
    private static readonly DataTemplate Rdp = Make(typeof(RdpView));
    private static readonly DataTemplate Web = Make(typeof(WebBrowserView));
    private static readonly DataTemplate Tool = MakeTool();

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container) => item switch
    {
        TerminalTabViewModel => Terminal,
        RdpTabViewModel => Rdp,
        WebTabViewModel => Web,
        ToolTabViewModel => Tool,
        _ => null,
    };

    private static DataTemplate Make(Type viewType) => new() { VisualTree = new FrameworkElementFactory(viewType) };

    private static DataTemplate MakeTool()
    {
        var factory = new FrameworkElementFactory(typeof(ContentPresenter));
        factory.SetBinding(ContentPresenter.ContentProperty, new Binding(nameof(ToolTabViewModel.Content)));
        return new DataTemplate { VisualTree = factory };
    }
}
