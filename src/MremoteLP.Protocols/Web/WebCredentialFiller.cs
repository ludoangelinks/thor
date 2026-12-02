using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Security;

namespace MremoteLP.Protocols;

/// <summary>
/// Injecte l'identifiant et le mot de passe de la session dans les pages de l'hôte de la session uniquement :
/// réponse à l'authentification HTTP (Basic/NTLM) puis remplissage du formulaire de connexion (sans validation).
/// </summary>
internal sealed class WebCredentialFiller
{
    private const string FillScriptTemplate = """
        (function (user, pass) {
          if (window.__mremotelpFill) { return; }
          window.__mremotelpFill = true;
          function visible(el) {
            if (!el || el.disabled || el.readOnly) { return false; }
            var r = el.getBoundingClientRect(), s = getComputedStyle(el);
            return r.width > 0 && r.height > 0 && s.visibility !== 'hidden' && s.display !== 'none';
          }
          function setValue(el, v) {
            var proto = Object.getPrototypeOf(el);
            var setter = Object.getOwnPropertyDescriptor(proto, 'value') || Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
            el.focus();
            setter.set.call(el, v);
            el.dispatchEvent(new Event('input', { bubbles: true }));
            el.dispatchEvent(new Event('change', { bubbles: true }));
          }
          function userField(pw) {
            var scope = pw.form || document;
            var hint = scope.querySelector('input[autocomplete="username"], input[type="email"]');
            if (visible(hint)) { return hint; }
            var inputs = Array.prototype.slice.call(scope.querySelectorAll('input'));
            var idx = inputs.indexOf(pw), best = null;
            for (var i = 0; i < inputs.length; i++) {
              var t = (inputs[i].type || 'text').toLowerCase();
              if ((t === 'text' || t === 'email' || t === 'tel') && visible(inputs[i])) {
                if (i < idx || idx < 0) { best = inputs[i]; } else if (!best) { best = inputs[i]; break; }
              }
            }
            if (best) { return best; }
            var named = document.querySelector('input[name*="user" i], input[id*="user" i], input[name*="login" i], input[id*="login" i], input[name*="mail" i]');
            return visible(named) ? named : null;
          }
          var userDone = false, passDone = false;
          function tryFill() {
            var pw = Array.prototype.slice.call(document.querySelectorAll('input[type="password"]')).filter(visible)[0];
            var u = pw ? userField(pw) : document.querySelector('input[autocomplete="username"], input[type="email"], input[name*="user" i], input[id*="user" i], input[name*="login" i]');
            if (user && u && visible(u) && !userDone && !u.value) { setValue(u, user); userDone = true; }
            if (pass && pw && !passDone && !pw.value) { setValue(pw, pass); passDone = true; }
            return passDone || (!pass && userDone);
          }
          if (tryFill()) { return; }
          var obs = new MutationObserver(function () { if (tryFill()) { obs.disconnect(); } });
          obs.observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['style', 'class', 'hidden', 'type'] });
          setTimeout(function () { obs.disconnect(); }, 20000);
        })(__USER__, __PASS__);
        """;

    private readonly string? _username;
    private readonly SecretValue? _password;
    private readonly HashSet<string> _hosts;
    private readonly HashSet<string> _basicAuthAttempts = new(StringComparer.OrdinalIgnoreCase);
    private CoreWebView2? _webView;

    public WebCredentialFiller(string? username, SecretValue? password, IEnumerable<string> hosts)
    {
        _username = string.IsNullOrEmpty(username) ? null : username;
        _password = password is { IsEmpty: false } ? password : null;
        _hosts = new HashSet<string>(hosts.Where(h => !string.IsNullOrEmpty(h)), StringComparer.OrdinalIgnoreCase);
    }

    public bool HasCredentials => _username is not null || _password is not null;

    public void Attach(CoreWebView2 webView)
    {
        if (!HasCredentials)
        {
            return;
        }

        _webView = webView;
        webView.BasicAuthenticationRequested += OnBasicAuthenticationRequested;
        webView.NavigationCompleted += OnNavigationCompleted;
    }

    public void Detach()
    {
        if (_webView is not null)
        {
            _webView.BasicAuthenticationRequested -= OnBasicAuthenticationRequested;
            _webView.NavigationCompleted -= OnNavigationCompleted;
            _webView = null;
        }

        _password?.Dispose();
    }

    private bool IsSessionHost(string? uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && _hosts.Contains(parsed.Host);

    private void OnBasicAuthenticationRequested(object? sender, CoreWebView2BasicAuthenticationRequestedEventArgs e)
    {
        if (!IsSessionHost(e.Uri) || _username is null || !_basicAuthAttempts.Add(e.Uri))
        {
            return;
        }

        e.Response.UserName = _username;
        e.Response.Password = _password?.Reveal() ?? string.Empty;
    }

    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        var webView = _webView;
        if (webView is null || !e.IsSuccess || !IsSessionHost(webView.Source))
        {
            return;
        }

        try
        {
            var script = FillScriptTemplate
                .Replace("__USER__", JsonSerializer.Serialize(_username))
                .Replace("__PASS__", JsonSerializer.Serialize(_password?.Reveal()));
            await webView.ExecuteScriptAsync(script);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Remplissage des identifiants Web impossible", ex);
        }
    }
}
