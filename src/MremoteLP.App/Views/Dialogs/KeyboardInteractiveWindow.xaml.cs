using System.Windows;
using System.Windows.Controls;
using MremoteLP.Core.Security;
using MremoteLP.Protocols;

namespace MremoteLP.App.Views.Dialogs;

/// <summary>Invites keyboard-interactive du serveur SSH (mot de passe, code à usage unique…).</summary>
public partial class KeyboardInteractiveWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly List<Control> _inputs = [];

    public KeyboardInteractiveWindow(string sessionName, string? name, string? instruction, IReadOnlyList<KeyboardPrompt> prompts)
    {
        InitializeComponent();
        HeaderText.Text = string.IsNullOrWhiteSpace(name) ? "Authentification — " + sessionName : name + " — " + sessionName;
        InstructionText.Text = instruction ?? string.Empty;
        InstructionText.Visibility = string.IsNullOrWhiteSpace(instruction) ? Visibility.Collapsed : Visibility.Visible;

        foreach (var prompt in prompts)
        {
            PromptsPanel.Children.Add(new TextBlock { Text = prompt.Text, Margin = new Thickness(0, 8, 0, 2), TextWrapping = TextWrapping.Wrap });
            Control input = prompt.Echo ? new System.Windows.Controls.TextBox() : new System.Windows.Controls.PasswordBox();
            _inputs.Add(input);
            PromptsPanel.Children.Add(input);
        }

        Loaded += (_, _) => _inputs.FirstOrDefault()?.Focus();
    }

    /// <summary>Réponses, à libérer par l'appelant ; valide uniquement si la boîte a été validée.</summary>
    public List<SecretValue> Responses { get; } = [];

    private void OnOk(object sender, RoutedEventArgs e)
    {
        foreach (var input in _inputs)
        {
            var text = input switch
            {
                System.Windows.Controls.PasswordBox pb => pb.Password,
                System.Windows.Controls.TextBox tb => tb.Text,
                _ => string.Empty,
            };
            Responses.Add(SecretValue.FromString(text));
        }

        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
