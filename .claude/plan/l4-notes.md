# Notes L4 (RDP / Web) — font foi pour L5, L6, L7
- Namespace `MremoteLP.Protocols` partout.
- RDP : ContainerHandledFullScreen = 0 (le contrôle gère son plein écran) ; `SetFullScreen` n'agit qu'une fois connecté ; AuthenticationLevel = 2 ; mot de passe via IMsTscNonScriptable.ClearTextPassword.
- Identifiant/mot de passe absent ou secrets verrouillés → `IConnectionInteraction.RequestCredentialsAsync` ; réponse nulle → OperationCanceledException.
- Échec pendant ConnectAsync → InvalidOperationException (motif FR), State=Failed, LastError renseigné. Déconnexion normale (codes 1,2,3) → State=Disconnected, motif dans LastDisconnectReason.
- ConnectAsync rappelable après DisconnectAsync (paramètres réappliqués, rebond rouvert).
- NotifyHostResized : anti-rebond 400 ms ; FitToWindow + OnLoginComplete → UpdateSessionDisplaySettings, sinon repli SmartSizing.
- Web : WebConnection.ConnectAsync lève WebView2RuntimeMissingException si runtime absent. Avec rebond, NavigationUri = 127.0.0.1:port local, TOFU indexé sur l'hôte/port logiques. `AttachAsync` à appeler après création du CoreWebView2 (et pour chaque popup), après ConnectAsync.

## Hébergement RDP (thread UI, STA)
1. `ProtocolRegistry.Create(ctx)` sur le thread UI (l'ActiveX est créé dans le constructeur) → IRdpConnection.
2. `new WindowsFormsHost { Child = rdp.HostControl }` ajouté à l'arbre visuel.
3. Attendre que le contrôle ait un handle (Loaded du host ou HostControl.HandleCreated).
4. `NotifyHostResized` avec la taille en pixels physiques (taille WPF × DPI) au chargement puis à chaque SizeChanged.
5. `await ConnectAsync(ct)` seulement après (sinon InvalidOperationException « le contrôle n'est pas encore affiché »).
6. Reconnexion : ConnectAsync après DisconnectAsync sur le même host. Détachement d'onglet : pas de re-parentage → déconnecter, recréer connexion + host, reconnecter.
7. `await DisposeAsync()` avant de retirer le host. WebView2 : `IWebView2EnvironmentProvider.GetEnvironmentAsync()` puis `EnsureCoreWebView2Async(env)`.
