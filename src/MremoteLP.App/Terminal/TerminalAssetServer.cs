using System.IO;
using System.Reflection;
using Microsoft.Web.WebView2.Core;

namespace MremoteLP.App.Terminal;

/// <summary>Sert terminal.html, xterm et le pont JS depuis les ressources embarquées.</summary>
public static class TerminalAssetServer
{
    public const string Host = "mremotelp.terminal";
    public const string PageUrl = "https://mremotelp.terminal/terminal.html";

    private static readonly Assembly Assembly = typeof(TerminalAssetServer).Assembly;

    public static void Install(CoreWebView2 webView)
    {
        webView.AddWebResourceRequestedFilter("https://" + Host + "/*", CoreWebView2WebResourceContext.All);
        webView.WebResourceRequested += (_, e) => OnRequested(webView, e);
    }

    private static void OnRequested(CoreWebView2 webView, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var uri = new Uri(e.Request.Uri);
        if (!string.Equals(uri.Host, Host, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var name = Path.GetFileName(uri.AbsolutePath);
        var stream = Assembly.GetManifestResourceStream("Terminal/" + name);
        if (stream is null)
        {
            e.Response = webView.Environment.CreateWebResourceResponse(null, 404, "Not Found", string.Empty);
            return;
        }

        var headers = "Content-Type: " + ContentTypeOf(name) + "\r\nCache-Control: no-store";
        e.Response = webView.Environment.CreateWebResourceResponse(stream, 200, "OK", headers);
    }

    private static string ContentTypeOf(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".html" => "text/html; charset=utf-8",
        ".js" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        _ => "application/octet-stream",
    };
}
