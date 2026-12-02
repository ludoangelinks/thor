using Microsoft.Web.WebView2.Core;

namespace MremoteLP.Protocols;

public class WebView2RuntimeMissingException : Exception
{
    public WebView2RuntimeMissingException()
        : base("Le runtime Microsoft Edge WebView2 est introuvable. Installez-le depuis " + IWebView2EnvironmentProvider.RuntimeDownloadUrl)
    {
    }

    public WebView2RuntimeMissingException(Exception inner)
        : base("Le runtime Microsoft Edge WebView2 est introuvable. Installez-le depuis " + IWebView2EnvironmentProvider.RuntimeDownloadUrl, inner)
    {
    }
}

public interface IWebView2EnvironmentProvider
{
    const string RuntimeDownloadUrl = "https://developer.microsoft.com/microsoft-edge/webview2/";

    bool TryGetRuntimeVersion(out string? version);

    Task<CoreWebView2Environment> GetEnvironmentAsync();
}
