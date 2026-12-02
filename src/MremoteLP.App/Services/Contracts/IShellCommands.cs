using MremoteLP.Core.Model;

namespace MremoteLP.App.Services;

public interface IShellCommands
{
    void OpenCommandPalette();

    void FocusQuickConnect();

    void ToggleTree();

    Task NewSessionAsync(FolderNode? parent, ProtocolKind protocol = ProtocolKind.Ssh);

    Task NewFolderAsync(FolderNode? parent);

    Task EditNodeAsync(TreeNode node);

    void RevealInTree(Guid sessionId);

    /// <summary>Reconstruit l'arbre après une modification externe du document (import…).</summary>
    void RefreshTree();
}
