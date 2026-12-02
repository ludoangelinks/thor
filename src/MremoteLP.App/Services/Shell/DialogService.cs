using System.Windows;
using Microsoft.Win32;
using MremoteLP.App.Views.Dialogs;
using MremoteLP.Core.Security;

namespace MremoteLP.App.Services.Shell;

/// <summary>Dialogues : uniquement des fenêtres distinctes (jamais de surcouche dans l'arbre visuel, à cause de l'airspace RDP).</summary>
public sealed class DialogService : IDialogService
{
    private readonly ToastPresenter _toast = new();

    public static Window? ActiveOwner()
    {
        var app = Application.Current;
        return app?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible)
            ?? (app?.MainWindow is { IsVisible: true } main ? main : null);
    }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText = "OK", string cancelText = "Annuler", bool isDestructive = false) =>
        OnUi(() => ShowMessage(title, message, DialogSeverity.Warning, confirmText, cancelText, isDestructive, null) == 1);

    public Task AlertAsync(string title, string message, DialogSeverity severity = DialogSeverity.Info) =>
        OnUi(() => ShowMessage(title, message, severity, "OK", null, false, null));

    public Task<string?> PromptTextAsync(string title, string label, string? initialValue = null) =>
        OnUi(() =>
        {
            var window = new PromptDialogWindow(title, label, initialValue, false) { Owner = ActiveOwner() };
            return window.ShowDialog() == true ? window.Text : null;
        });

    public Task<SecretValue?> PromptSecretAsync(string title, string label) =>
        OnUi(() =>
        {
            var window = new PromptDialogWindow(title, label, null, true) { Owner = ActiveOwner() };
            if (window.ShowDialog() != true || window.Secret is null)
            {
                return null;
            }

            var secret = SecretValue.FromChars(window.Secret);
            Array.Clear(window.Secret);
            return secret;
        });

    public Task<CredentialDialogResult?> PromptCredentialsAsync(string title, string message, string? username, string? domain, bool showDomain, bool allowSave) =>
        OnUi(() =>
        {
            var window = new CredentialDialogWindow(title, message, username, domain, showDomain, allowSave) { Owner = ActiveOwner() };
            return window.ShowDialog() == true ? window.Result : null;
        });

    public Task<ConflictChoice> AskSaveConflictAsync(string filePath) =>
        OnUi(() => ShowMessage(
            "Conflit d'enregistrement",
            $"Le fichier de sessions a été modifié depuis son chargement (autre poste ou autre instance) :\n{filePath}\n\n« Recharger » abandonne vos modifications non enregistrées ; « Écraser » remplace le fichier par votre version.",
            DialogSeverity.Warning, "Recharger", "Annuler", false, "Écraser") switch
        {
            1 => ConflictChoice.Reload,
            2 => ConflictChoice.Overwrite,
            _ => ConflictChoice.Cancel,
        });

    public string? PickOpenFile(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter };
        return dialog.ShowDialog(ActiveOwner()) == true ? dialog.FileName : null;
    }

    public string[]? PickOpenFiles(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, Multiselect = true };
        return dialog.ShowDialog(ActiveOwner()) == true ? dialog.FileNames : null;
    }

    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return dialog.ShowDialog(ActiveOwner()) == true ? dialog.FolderName : null;
    }

    public string? PickSaveFile(string title, string filter, string? defaultName = null)
    {
        var dialog = new SaveFileDialog { Title = title, Filter = filter, FileName = defaultName ?? "" };
        return dialog.ShowDialog(ActiveOwner()) == true ? dialog.FileName : null;
    }

    public void ShowToast(string message, DialogSeverity severity = DialogSeverity.Info)
    {
        var dispatcher = Application.Current?.Dispatcher;
        dispatcher?.InvokeAsync(() =>
        {
            if (ActiveOwner() is { } owner)
            {
                _toast.Show(owner, message, severity);
            }
        });
    }

    private static int ShowMessage(string title, string message, DialogSeverity severity, string primary, string? cancel, bool destructive, string? secondary)
    {
        var window = new MessageDialogWindow(title, message, severity, primary, cancel, destructive, secondary) { Owner = ActiveOwner() };
        window.ShowDialog();
        return window.Choice;
    }

    private static Task<T> OnUi<T>(Func<T> action)
    {
        var dispatcher = Application.Current.Dispatcher;
        return dispatcher.CheckAccess() ? Task.FromResult(action()) : dispatcher.InvokeAsync(action).Task;
    }

    private static Task OnUi(Action action) => OnUi(() =>
    {
        action();
        return true;
    });
}
