using System.Text;
using System.Text.Json;
using MremoteLP.Core.Logging;

namespace MremoteLP.Core.Persistence;

public sealed class AppSettingsStore(string settingsPath) : IAppSettingsStore
{
    private AppSettings _current = new();

    public AppSettings Current => _current;

    public event EventHandler? Changed;

    public async Task LoadAsync(CancellationToken ct = default)
    {
        if (!File.Exists(settingsPath))
        {
            _current = new AppSettings();
            return;
        }

        try
        {
            var json = await File.ReadAllTextAsync(settingsPath, ct).ConfigureAwait(false);
            _current = JsonSerializer.Deserialize<AppSettings>(json, SessionJson.Options) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            AppLog.Warn("Paramètres illisibles, valeurs par défaut utilisées.", ex);
            _current = new AppSettings();
        }
    }

    public async Task SaveAsync(CancellationToken ct = default)
    {
        var data = new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(_current, SessionJson.Options));
        await AtomicFile.WriteAllBytesAsync(settingsPath, data, ct).ConfigureAwait(false);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
