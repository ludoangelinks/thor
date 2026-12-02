# Notes L5 (onglets, terminal, RDP, Web) — font foi pour L6 et L7
- Ajouts publics sur TabService (hors interface) : Items, DuplicateAsync, OpenSftpAsync, OpenWebPopup, SetOverlayActive(bool).
- Les onglets se connectent à leur première apparition à l'écran (WebView2/RDP créés au premier affichage) ; onglet restauré en arrière-plan = non connecté jusqu'à activation.
- Popup Web (NewWindowRequested) → nouvel onglet sur e.Uri, même environnement et même garde de certificat.
- Détachement RDP : confirmation puis recréation de la connexion dans la nouvelle fenêtre. Détachement des onglets outil désactivé (un FrameworkElement = un parent).

## Intégration L6
- `AppHost.Current.Get<ITabService>().HostView` au centre de MainWindow ; premier Get sur le thread UI (crée le DispatcherTimer de latence).
- Raccourcis : Ctrl+Tab / Ctrl+Shift+Tab → ActivateNext ; Ctrl+W → CloseActiveAsync ; Ctrl+Shift+T → ReopenLastClosedAsync ; Ctrl+K palette ; Ctrl+L connexion rapide. Quand le terminal a le focus, Ctrl+W/Ctrl+K partent au shell ; le terminal route lui-même Ctrl+Shift+W/K/T/F et Ctrl+Tab.
- Barre d'état : lire ActiveTab (State, StatusText, Latency, LatencyText), s'abonner à ActiveTabChanged.
- Overlay non fenêtré : `((TabService)tabs).SetOverlayActive(true/false)` masque l'hôte RDP.
- Fermeture : GetOpenSessionIds() → LastOpenSessionIds, puis CloseAllAsync(2 s).
- À enregistrer AVANT TabsModule (Order 100) : IAppSettingsStore, ISessionStore, IInheritanceResolver, ISecretProtector, IFingerprintStore, ITunnelManager, IWebView2EnvironmentProvider, ProtocolRegistry, ILatencyProbe, IDialogService, IDocumentSaver. IShellCommands lu en TryGet.

## Intégration L7
- IToolsService.OpenSftpAsync(ISessionTab sshTab) appelé depuis le menu de l'onglet ; l'onglet est un TerminalTabViewModel dont `Terminal` est un ISshConnection ; L7 appelle ensuite ITabService.OpenToolTab.
- Réglages terminal relus via IAppSettingsStore.Changed et appliqués en direct.
