using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thor.App.Composition;
using Thor.Core.Logging;
using Thor.Core.QuickConnect;

namespace Thor.App.ViewModels.Shell;

/// <summary>Barre de connexion rapide : « ssh user@host:port », « rdp host », « https://host ».</summary>
public sealed partial class QuickConnectViewModel(AppHost host) : ObservableObject
{
    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    private string? _error;

    /// <summary>Champ de saisie déroulé (replié par défaut, et après une connexion réussie).</summary>
    [ObservableProperty]
    private bool _isExpanded;

    [RelayCommand]
    private async Task Connect()
    {
        if (string.IsNullOrWhiteSpace(Text))
        {
            return;
        }

        if (!QuickConnectParser.TryParse(Text.Trim(), out var request, out var error))
        {
            Error = error;
            return;
        }

        Error = null;
        try
        {
            if (await host.Get<Services.ITabService>().OpenAdHocAsync(request) is not null)
            {
                Text = "";
                IsExpanded = false;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Connexion rapide en échec", ex);
            Error = $"Connexion impossible : {ex.Message}";
        }
    }

    partial void OnTextChanged(string value) => Error = null;
}
