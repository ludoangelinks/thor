using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MremoteLP.App.Services.Shell;

/// <summary>Notification non modale affichée dans un Popup (fenêtre native distincte : visible au-dessus d'un hôte RDP).</summary>
public sealed class ToastPresenter
{
    private Popup? _popup;
    private DispatcherTimer? _timer;

    public void Show(Window owner, string message, DialogSeverity severity)
    {
        Close();
        var accent = severity switch
        {
            DialogSeverity.Success => Colors.SeaGreen,
            DialogSeverity.Warning => Colors.Orange,
            DialogSeverity.Error => Colors.IndianRed,
            _ => Colors.DodgerBlue,
        };

        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x2B)),
            BorderBrush = new SolidColorBrush(accent),
            BorderThickness = new Thickness(0, 0, 0, 3),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 10, 16, 10),
            Margin = new Thickness(8),
            MaxWidth = 380,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, Opacity = 0.4, ShadowDepth = 2 },
            Child = new TextBlock { Text = message, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap },
        };

        _popup = new Popup
        {
            Child = border,
            AllowsTransparency = true,
            StaysOpen = true,
            PlacementTarget = owner,
            Placement = PlacementMode.Custom,
            CustomPopupPlacementCallback = (popupSize, targetSize, _) =>
            [
                new CustomPopupPlacement(new Point(targetSize.Width - popupSize.Width - 16, targetSize.Height - popupSize.Height - 40), PopupPrimaryAxis.None),
            ],
            IsOpen = true,
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += (_, _) => Close();
        _timer.Start();
    }

    private void Close()
    {
        _timer?.Stop();
        _timer = null;
        if (_popup is not null)
        {
            _popup.IsOpen = false;
            _popup = null;
        }
    }
}
