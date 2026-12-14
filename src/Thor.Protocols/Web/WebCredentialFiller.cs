using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Thor.Core.Logging;
using Thor.Core.Security;

namespace Thor.Protocols;

/// <summary>
/// Injecte l'identifiant et le mot de passe de la session dans les pages de l'hôte de la session uniquement :
/// réponse à l'authentification HTTP (Basic/NTLM) puis remplissage du formulaire de connexion (sans validation),
/// y compris dans un cadre de la page (iLO charge son formulaire dans une iframe).
/// </summary>
internal sealed class WebCredentialFiller
{
    private const string FillScriptTemplate = """
        (function (user, pass) {
          if (window.__thorFill) { return; }
          window.__thorFill = true;
          function visible(el) {
            if (!el || el.disabled || el.readOnly) { return false; }
            var r = el.getBoundingClientRect(), s = getComputedStyle(el);
            if (s.visibility === 'hidden' || s.display === 'none') { return false; }
            // vue pas encore dimensionnée (onglet en cours d'affichage) : tout élément rendu compte
            return (r.width > 0 && r.height > 0) || (!shown() && el.getClientRects().length > 0);
          }
          function shown() { return document.visibilityState === 'visible' && window.innerWidth > 0 && window.innerHeight > 0; }
          function setValue(el, v) {
            var proto = Object.getPrototypeOf(el);
            var setter = Object.getOwnPropertyDescriptor(proto, 'value') || Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
            el.focus();
            setter.set.call(el, v);
            notify(el);
            // pages qui branchent leurs gestionnaires après le chargement (vCenter réactive « Login » sur keyup/blur)
            [400, 1200, 3000, 6000, 10000, 20000].forEach(function (ms) { setTimeout(function () { if (el.value === v) { notify(el); } }, ms); });
          }
          function notify(el) {
            el.dispatchEvent(new Event('input', { bubbles: true }));
            el.dispatchEvent(new Event('change', { bubbles: true }));
            ['keydown', 'keypress', 'keyup'].forEach(function (t) {
              el.dispatchEvent(new KeyboardEvent(t, { bubbles: true, key: 'Unidentified' }));
            });
            el.dispatchEvent(new FocusEvent('blur'));
            el.dispatchEvent(new FocusEvent('focusout', { bubbles: true }));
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
          // au premier chargement (cache vide, appliance lente), la page peut vider les champs bien après le remplissage
          // (vCenter) : on surveille 60 s et on remplit de nouveau un formulaire vidé, jusqu'à ce que l'utilisateur tape ou clique
          var userDone = false, touched = false, pending = false;
          ['keydown', 'mousedown', 'pointerdown', 'touchstart'].forEach(function (t) {
            document.addEventListener(t, function (e) { if (e.isTrusted) { touched = true; } }, true);
          });
          function tryFill() {
            if (touched) { return true; }
            var pw = Array.prototype.slice.call(document.querySelectorAll('input[type="password"]')).filter(visible)[0];
            var u = pw ? userField(pw) : document.querySelector('input[autocomplete="username"], input[type="email"], input[name*="user" i], input[id*="user" i], input[name*="login" i]');
            // sans champ mot de passe, l'identifiant n'est rempli qu'une fois (champ de recherche d'une page applicative)
            if (user && u && visible(u) && !u.value && (pw || !userDone)) { setValue(u, user); userDone = true; }
            if (pass && pw && !pw.value) { setValue(pw, pass); }
            return false;
          }
          tryFill();
          var obs, timer;
          function stop() { obs.disconnect(); clearInterval(timer); }
          obs = new MutationObserver(function () {
            if (pending) { return; }
            pending = true;
            setTimeout(function () { pending = false; if (tryFill()) { stop(); } }, 200);
          });
          obs.observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['style', 'class', 'hidden', 'type'] });
          timer = setInterval(function () { if (tryFill()) { stop(); } }, 500);
          // les 60 s ne courent qu'une fois la page affichée (onglet ouvert en arrière-plan ou vue encore à 0×0)
          var armed = false;
          function arm() { if (!armed && shown()) { armed = true; setTimeout(stop, 60000); } }
          arm();
          document.addEventListener('visibilitychange', arm);
          window.addEventListener('resize', arm);
          setTimeout(stop, 300000);
        })(__USER__, __PASS__);
        """;

    private readonly string? _username;
    private readonly SecretValue? _password;
    private readonly HashSet<string> _hosts;
    private readonly HashSet<string> _basicAuthAttempts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<CoreWebView2Frame, string?> _frames = [];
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
        webView.FrameCreated += OnFrameCreated;
    }

    // le mot de passe est effacé même si le contrôle WebView2 est déjà détruit (désabonnement alors impossible)
    public void Detach()
    {
        try
        {
            if (_webView is not null)
            {
                _webView.BasicAuthenticationRequested -= OnBasicAuthenticationRequested;
                _webView.NavigationCompleted -= OnNavigationCompleted;
                _webView.FrameCreated -= OnFrameCreated;
            }

            foreach (var frame in _frames.Keys)
            {
                UnhookFrame(frame);
            }
        }
        catch (InvalidOperationException)
        {
            // contrôle déjà détruit : ses abonnements disparaissent avec lui
        }
        finally
        {
            _webView = null;
            _frames.Clear();
            _password?.Dispose();
        }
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

        await FillAsync(webView.ExecuteScriptAsync, webView.Source);
    }

    private void OnFrameCreated(object? sender, CoreWebView2FrameCreatedEventArgs e)
    {
        var frame = e.Frame;
        _frames[frame] = null;
        frame.NavigationStarting += OnFrameNavigationStarting;
        frame.NavigationCompleted += OnFrameNavigationCompleted;
        frame.Destroyed += OnFrameDestroyed;
    }

    private void OnFrameNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (sender is CoreWebView2Frame frame && _frames.ContainsKey(frame))
        {
            _frames[frame] = e.Uri;
        }
    }

    private async void OnFrameNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_webView is null || !e.IsSuccess || sender is not CoreWebView2Frame frame
            || !_frames.TryGetValue(frame, out var uri) || !IsSessionHost(uri))
        {
            return;
        }

        await FillAsync(frame.ExecuteScriptAsync, uri);
    }

    private void OnFrameDestroyed(object? sender, object e)
    {
        if (sender is CoreWebView2Frame frame && _frames.Remove(frame))
        {
            UnhookFrame(frame);
        }
    }

    private void UnhookFrame(CoreWebView2Frame frame)
    {
        frame.NavigationStarting -= OnFrameNavigationStarting;
        frame.NavigationCompleted -= OnFrameNavigationCompleted;
        frame.Destroyed -= OnFrameDestroyed;
    }

    // journalise l'hôte et le chemin seulement (jamais la requête, qui peut porter des jetons)
    private async Task FillAsync(Func<string, Task<string>> execute, string? uri)
    {
        try
        {
            var script = FillScriptTemplate
                .Replace("__USER__", JsonSerializer.Serialize(_username))
                .Replace("__PASS__", JsonSerializer.Serialize(_password?.Reveal()));
            await execute(script);
            var where = Uri.TryCreate(uri, UriKind.Absolute, out var parsed) ? parsed.Host + parsed.AbsolutePath : "?";
            AppLog.Info($"Identifiants Web : remplissage lancé sur {where} (identifiant {(_username is null ? "absent" : "présent")}, mot de passe {(_password is null ? "absent" : "présent")})");
        }
        catch (Exception ex)
        {
            AppLog.Warn("Remplissage des identifiants Web impossible", ex);
        }
    }
}
