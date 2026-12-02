using System.ComponentModel;
using System.Windows.Input;
using MremoteLP.App.Services.Tabs;
using MremoteLP.App.ViewModels.Tabs;

namespace MremoteLP.App.Views.Tabs;

/// <summary>Fenêtre hébergeant un onglet détaché ; sa fermeture ferme l'onglet.</summary>
public partial class DetachedTabWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly TabService _service;
    private readonly SessionTabViewModel _tab;

    public DetachedTabWindow(TabService service, SessionTabViewModel tab)
    {
        _service = service;
        _tab = tab;
        CloseCommand = new RelayCommandLite(() => _ = _service.CloseAsync(_tab));
        InitializeComponent();
        TitleBar.Title = tab.Title;
        Title = tab.Title + " — MremoteLP";
        Presenter.ContentTemplateSelector = new TabContentTemplateSelector();
        Presenter.Content = tab;
        tab.PropertyChanged += OnTabChanged;
        InputBindings.Add(new KeyBinding(CloseCommand, Key.W, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommandLite(() => _ = _service.ReopenLastClosedAsync()), Key.T, ModifierKeys.Control | ModifierKeys.Shift));
        Closed += (_, _) =>
        {
            tab.PropertyChanged -= OnTabChanged;
            _ = _service.CloseAsync(_tab);
        };
    }

    public ICommand CloseCommand { get; }

    private void OnTabChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SessionTabViewModel.Title))
        {
            TitleBar.Title = _tab.Title;
        }
    }

    private sealed class RelayCommandLite(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute();
    }
}
