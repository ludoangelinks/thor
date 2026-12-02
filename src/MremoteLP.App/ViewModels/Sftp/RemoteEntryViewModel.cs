using MremoteLP.App.Converters;
using MremoteLP.Protocols;

namespace MremoteLP.App.ViewModels.Sftp;

/// <summary>Ligne de la liste SFTP (objet immuable, virtualisé par la vue).</summary>
public sealed class RemoteEntryViewModel(RemoteEntry entry)
{
    public RemoteEntry Entry { get; } = entry;

    public string Name => Entry.Name;

    public bool IsDirectory => Entry.IsDirectory;

    public string IconGlyph => Entry.IsDirectory ? "\uE8B7" : Entry.IsSymlink ? "\uE71B" : "\uE8A5";

    public string SizeText => Entry.IsDirectory ? string.Empty : ByteFormat.Size(Entry.Size);

    public string DateText => Entry.LastWriteTimeUtc.ToLocalTime().ToString("g");

    public string Permissions => Entry.Permissions;
}
