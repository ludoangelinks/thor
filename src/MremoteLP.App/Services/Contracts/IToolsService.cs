using MremoteLP.Core.Model;

namespace MremoteLP.App.Services;

public interface IToolsService
{
    Task OpenSftpAsync(ISessionTab sshTab, CancellationToken ct = default);

    void ShowTunnels();

    Task ShowImportAsync(FolderNode? targetFolder = null);

    void ShowSettings(string? section = null);
}
