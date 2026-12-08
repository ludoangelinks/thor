using System.Windows;
using Thor.App.Composition;
using Thor.App.Views.Dialogs;
using Thor.Core.Logging;
using Thor.Core.Persistence;
using Thor.Core.Security;
using Thor.Protocols;

namespace Thor.App.Services.Tabs;

/// <summary>Dialogues demandés par les connexions (identifiants, empreintes…), toujours affichés sur le thread UI.</summary>
public sealed class ConnectionInteractionService(AppHost host) : IConnectionInteraction
{
    private static Task<T> OnUi<T>(Func<Task<T>> action)
    {
        var dispatcher = Application.Current.Dispatcher;
        return dispatcher.CheckAccess() ? action() : dispatcher.InvokeAsync(action).Task.Unwrap();
    }

    private static Window? ActiveWindow() =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current.MainWindow;

    private static T Own<T>(T window) where T : Window
    {
        var owner = ActiveWindow();
        if (owner is { IsVisible: true } && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
        }

        return window;
    }

    public Task<CredentialResponse?> RequestCredentialsAsync(CredentialRequest request, CancellationToken ct) =>
        OnUi(async () =>
        {
            var dialogs = host.Get<IDialogService>();
            var result = await dialogs.PromptCredentialsAsync(
                "Identifiants — " + request.SessionName,
                request.Reason,
                request.Username,
                request.Domain,
                request.IncludeDomain,
                allowSave: request.SessionId.HasValue);
            if (result is null)
            {
                return null;
            }

            if (result.SaveToSession && request.SessionId is { } id)
            {
                await SaveToSessionAsync(id, result, request.IncludeDomain);
            }

            return new CredentialResponse(result.Username, result.Domain, result.Password);
        });

    private async Task SaveToSessionAsync(Guid sessionId, CredentialDialogResult result, bool includeDomain)
    {
        try
        {
            var node = host.Get<ISessionStore>().Document.FindSession(sessionId);
            if (node is null)
            {
                return;
            }

            node.Settings.Username = result.Username;
            if (includeDomain)
            {
                node.Settings.Domain = result.Domain;
            }

            node.Settings.PasswordEnc = host.Get<ISecretProtector>().Protect(result.Password.Reveal());
            await host.Get<IDocumentSaver>().SaveAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Enregistrement des identifiants dans la session impossible", ex);
            host.Get<IDialogService>().ShowToast("Identifiants non enregistrés dans la session.", DialogSeverity.Warning);
        }
    }

    public Task<SecretValue?> RequestKeyPassphraseAsync(string sessionName, string keyPath, CancellationToken ct) =>
        OnUi(() => host.Get<IDialogService>().PromptSecretAsync(
            "Phrase secrète — " + sessionName,
            "Phrase secrète de la clé « " + keyPath + " »"));

    public Task<IReadOnlyList<SecretValue>?> RespondKeyboardInteractiveAsync(
        string sessionName,
        string? name,
        string? instruction,
        IReadOnlyList<KeyboardPrompt> prompts,
        CancellationToken ct) =>
        OnUi(() =>
        {
            var window = Own(new KeyboardInteractiveWindow(sessionName, name, instruction, prompts));
            IReadOnlyList<SecretValue>? answers = window.ShowDialog() == true ? window.Responses : null;
            return Task.FromResult(answers);
        });

    public Task<bool> ConfirmNewFingerprintAsync(FingerprintPrompt prompt, CancellationToken ct) =>
        OnUi(() => Task.FromResult(Own(new FingerprintDialogWindow(prompt)).ShowDialog() == true));

    public Task ShowFingerprintMismatchAsync(FingerprintPrompt prompt, CancellationToken ct) =>
        OnUi(async () =>
        {
            var shown = prompt with { KnownFingerprint = prompt.KnownFingerprint ?? "(inconnue)" };
            if (Own(new FingerprintDialogWindow(shown)).ShowDialog() != true)
            {
                return true;
            }

            // changement légitime (certificat renouvelé, serveur réinstallé) : la nouvelle empreinte sera de nouveau
            // présentée pour vérification à la prochaine connexion, jamais acceptée d'office
            var target = $"{prompt.Host}:{prompt.Port}";
            var confirmed = await host.Get<IDialogService>().ConfirmAsync(
                "Oublier l'ancienne empreinte",
                $"L'empreinte mémorisée pour {target} sera supprimée. À la prochaine connexion, la nouvelle empreinte vous sera présentée : "
                + "vérifiez-la auprès de l'administrateur du serveur avant de l'accepter.",
                "Oublier",
                isDestructive: true);
            if (confirmed)
            {
                await host.Get<IFingerprintStore>().ForgetAsync(prompt.Kind, prompt.Host, prompt.Port, CancellationToken.None);
                AppLog.Info($"Empreinte oubliée pour {target} ({prompt.Kind})");
            }

            return true;
        });
}
