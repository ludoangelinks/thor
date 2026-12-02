using Microsoft.Web.WebView2.Core;
using MremoteLP.Core.Logging;

namespace MremoteLP.Protocols;

/// <summary>Fournit l'unique CoreWebView2Environment de l'application, créé paresseusement (thread UI).</summary>
public sealed class WebView2EnvironmentProvider(string userDataFolder) : IWebView2EnvironmentProvider
{
    private readonly object _gate = new();
    private Task<CoreWebView2Environment>? _environment;

    public bool TryGetRuntimeVersion(out string? version)
    {
        try
        {
            version = CoreWebView2Environment.GetAvailableBrowserVersionString();
            return !string.IsNullOrEmpty(version);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            version = null;
            return false;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Détection du runtime WebView2", ex);
            version = null;
            return false;
        }
    }

    public Task<CoreWebView2Environment> GetEnvironmentAsync()
    {
        lock (_gate)
        {
            return _environment ??= CreateAsync();
        }
    }

    private async Task<CoreWebView2Environment> CreateAsync()
    {
        try
        {
            if (!TryGetRuntimeVersion(out _))
            {
                throw new WebView2RuntimeMissingException();
            }

            Directory.CreateDirectory(userDataFolder);
            return await CoreWebView2Environment.CreateAsync(null, userDataFolder);
        }
        catch (WebView2RuntimeNotFoundException ex)
        {
            Reset();
            throw new WebView2RuntimeMissingException(ex);
        }
        catch (Exception)
        {
            // ne pas mémoriser l'échec : le runtime peut être installé ensuite
            Reset();
            throw;
        }
    }

    private void Reset()
    {
        lock (_gate)
        {
            _environment = null;
        }
    }
}
