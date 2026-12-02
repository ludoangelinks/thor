using System.Windows;
using MremoteLP.App.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Settings;

/// <summary>Fenêtre des paramètres : Général, Terminal, Sécurité, Profils d'identifiants.</summary>
public partial class SettingsWindow : FluentWindow
{
    public SettingsWindow(SettingsViewModel settings, SecuritySettingsViewModel security, CredentialProfilesViewModel profiles)
    {
        InitializeComponent();
        DataContext = new SettingsHub(settings, security);
        ProfilesHost.Content = new CredentialProfilesView(profiles);
        Closed += (_, _) =>
        {
            security.Dispose();
            profiles.Dispose();
        };
    }

    /// <summary>Sélectionne une section : « general », « terminal », « security » ou « profiles ».</summary>
    public void SelectSection(string? section) =>
        Sections.SelectedItem = section?.ToLowerInvariant() switch
        {
            "terminal" => TerminalTab,
            "security" => SecurityTab,
            "profiles" => ProfilesTab,
            _ => GeneralTab,
        };

    private sealed record SettingsHub(SettingsViewModel Settings, SecuritySettingsViewModel Security);
}
