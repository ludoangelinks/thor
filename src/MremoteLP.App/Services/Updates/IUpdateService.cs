using MremoteLP.Core.Updates;

namespace MremoteLP.App.Services.Updates;

/// <summary>Recherche et installation des mises à jour de l'exécutable unique.</summary>
public interface IUpdateService
{
    bool CanSelfUpdate { get; }

    Task<ReleaseInfo?> CheckAsync(CancellationToken ct = default);

    Task CheckAndPromptAsync(bool userInitiated, CancellationToken ct = default);

    Task InstallAndRestartAsync(ReleaseInfo release, IProgress<double>? progress, CancellationToken ct);

    void OpenReleasePage(ReleaseInfo release);

    void SkipVersion(ReleaseInfo release);
}
