using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Thor.App.ViewModels.Shell;

namespace Thor.App.Views.Shell;

/// <summary>
/// Barre de connexion rapide : le bouton déroule le champ (Ctrl+L aussi) ; Entrée ou le bouton connecte quand le
/// champ est rempli ; Échap ou un clic sur le bouton avec un champ vide le replie. Le champ s'ouvre et se ferme en
/// glissant (largeur, fondu, léger décalage) et l'éclair du bouton pivote ; les icônes voisines suivent la largeur.
/// </summary>
public partial class QuickConnectBar : UserControl
{
    private const double ExpandedWidth = 330;
    private static readonly Duration OpenDuration = TimeSpan.FromMilliseconds(340);
    private static readonly Duration CloseDuration = TimeSpan.FromMilliseconds(220);

    private readonly QuickConnectViewModel _viewModel;

    public QuickConnectBar(QuickConnectViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        InputBox.KeyDown += OnInputKeyDown;
        _viewModel.PropertyChanged += OnViewModelChanged;
        if (_viewModel.IsExpanded)
        {
            Animate(true);
        }
    }

    public void FocusInput()
    {
        _viewModel.IsExpanded = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        });
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(QuickConnectViewModel.IsExpanded))
        {
            Animate(_viewModel.IsExpanded);
        }
    }

    private void Animate(bool expand)
    {
        if (expand)
        {
            InputBox.Visibility = Visibility.Visible;
            var easeOut = new QuinticEase { EasingMode = EasingMode.EaseOut };
            InputBox.BeginAnimation(WidthProperty, new DoubleAnimation(ExpandedWidth, OpenDuration) { EasingFunction = easeOut });
            InputBox.BeginAnimation(OpacityProperty, new DoubleAnimation(1, OpenDuration)
            {
                BeginTime = TimeSpan.FromMilliseconds(60),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            });
            InputShift.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty,
                new DoubleAnimation(0, OpenDuration) { EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } });
            SpinBolt(-20);
            return;
        }

        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
        var width = new DoubleAnimation(0, CloseDuration) { EasingFunction = easeIn };
        width.Completed += (_, _) =>
        {
            if (!_viewModel.IsExpanded)
            {
                InputBox.Visibility = Visibility.Collapsed;
            }
        };
        InputBox.BeginAnimation(WidthProperty, width);
        InputBox.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(140)) { EasingFunction = easeIn });
        InputShift.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, new DoubleAnimation(-12, CloseDuration) { EasingFunction = easeIn });
        SpinBolt(20);
    }

    /// <summary>Petit « coup d'éclair » : l'icône pivote et grossit puis revient.</summary>
    private void SpinBolt(double angle)
    {
        var duration = TimeSpan.FromMilliseconds(380);
        var elastic = new ElasticEase { Oscillations = 1, Springiness = 4, EasingMode = EasingMode.EaseOut };
        BoltRotate.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,
            new DoubleAnimation(angle, 0, duration) { EasingFunction = elastic });
        var pop = new DoubleAnimation(1.35, 1, duration) { EasingFunction = elastic };
        BoltScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, pop);
        BoltScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, pop);
    }

    private void OnToggle(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.IsExpanded)
        {
            FocusInput();
            return;
        }

        if (string.IsNullOrWhiteSpace(_viewModel.Text))
        {
            Collapse();
            return;
        }

        _viewModel.ConnectCommand.Execute(null);
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.ConnectCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Collapse();
            e.Handled = true;
        }
    }

    private void Collapse()
    {
        _viewModel.IsExpanded = false;
        _viewModel.Error = null;
    }
}
