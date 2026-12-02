using MremoteLP.Core.Security;

namespace MremoteLP.App.Services;

public enum DialogSeverity { Info, Success, Warning, Error }

public enum ConflictChoice { Reload, Overwrite, Cancel }

public record CredentialDialogResult(string Username, string? Domain, SecretValue Password, bool SaveToSession);

public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message, string confirmText = "OK", string cancelText = "Annuler", bool isDestructive = false);

    Task AlertAsync(string title, string message, DialogSeverity severity = DialogSeverity.Info);

    Task<string?> PromptTextAsync(string title, string label, string? initialValue = null);

    Task<SecretValue?> PromptSecretAsync(string title, string label);

    Task<CredentialDialogResult?> PromptCredentialsAsync(string title, string message, string? username, string? domain, bool showDomain, bool allowSave);

    Task<ConflictChoice> AskSaveConflictAsync(string filePath);

    string? PickOpenFile(string title, string filter);

    string[]? PickOpenFiles(string title, string filter);

    string? PickFolder(string title);

    string? PickSaveFile(string title, string filter, string? defaultName = null);

    void ShowToast(string message, DialogSeverity severity = DialogSeverity.Info);
}
