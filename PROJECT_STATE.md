# MremoteLP — état du projet
Stack : .NET 10 (SDK %LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe, hors PATH), WPF + WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2, WebView2 1.0.4370.26, SSH.NET 2026.0.1, xUnit 2.9.3 ; win-x64 ; pas de git.
Solution : MremoteLP.sln — src\MremoteLP.Core (modèle, persistance, crypto, héritage, import), src\MremoteLP.Protocols (SSH, SFTP, tunnels, RDP ActiveX lib\*.dll, Web), src\MremoteLP.App (WPF, exe MremoteLP), tests\MremoteLP.Tests (xUnit sur Core).
Modèle : SessionDocument (schemaVersion 2, security, credentialProfiles, root FolderNode, knownHosts, trustedCertificates) ; TreeNode (Icon string? = id de catalogue, omis si null) → FolderNode | SessionNode ; ConnectionSettings (nullable = hérite) ; CredentialProfile ; TunnelDefinition.
Héritage : IInheritanceResolver → ResolvedSession (session → dossiers → Root, profil par niveau, puis ConnectionDefaults).
Sécurité : SecretVault (ISecretProtector + IMasterPasswordService), secrets « enc:v1:base64(nonce|ct|tag) » AES-256-GCM, PBKDF2-SHA256 600 000 ; modes default/master ; clé mémorisée DPAPI %APPDATA%\MremoteLP\masterkey.dpapi.
Persistance : JsonSessionStore (temp+replace, 10 sauvegardes %APPDATA%\MremoteLP\backups, conflit SHA-256, migration v1→v2) ; AppSettingsStore %APPDATA%\MremoteLP\settings.json.
Protocoles : IProtocolConnection + IProtocolFactory découverts par ProtocolRegistry ; ISshConnection, IRdpConnection, IWebConnection ; ITunnelManager (rebonds, -L/-R/-D) ; ISftpSession + ITransferQueue ; IWebView2EnvironmentProvider (environnement unique, %LOCALAPPDATA%\MremoteLP\WebView2).
Import : IImportService → MremoteNgImporter (GCM nonce 16 o / CBC legacy), MobaXtermImporter (MobaXtermTypeTable, surcharge %APPDATA%\MremoteLP\mobaxterm-types.json).
App : App.xaml.cs découvre les IAppModule → ShellModule (0, composition + MainWindow), TabsModule (100, ITabService, terminal xterm.js), ToolsModule (200, SFTP, tunnels, import, paramètres) ; AppHost = registre de services.
Terminal : Assets\Terminal (xterm 6.0.0 + terminal.html + terminal-bridge.js) embarqués, servis via https://mremotelp.terminal/ ; protocole JSON input/output(base64)/resize/copy/paste/search/hotkey.
Icônes : Resources\NodeIcons.xaml (24 géométries NodeIcon.<id> + accents, DataTemplate NodeIconGlyph) ; Icons\NodeIconCatalog.Resolve(node) = icône choisie seulement ; sans choix, symbole Fluent NodeIconCatalog.DefaultSymbol (Rdp Desktop, Ssh WindowConsole, Web Globe, dossier Folder) ; choix via menu contextuel « Icône » ou éditeur.
Coloration terminal : Assets\Terminal\terminal-highlight.js (invite/commande/mots-clés, respecte les couleurs serveur et l’écran alterné, suivi SGR par attribut).
Panneau Fichiers SFTP : rail « Fichiers » des onglets SSH (Ctrl+Maj+E) → FilesPanelViewModel (réutilise ISshConnection.OpenSftpAsync) + Views\Sftp\SftpPanelView ; suit le dossier du terminal (message bridge « cwd » : invite user@hôte:chemin ou OSC 7).
Logs : %LOCALAPPDATA%\MremoteLP\logs\app-yyyyMMdd.log (AppLog), jamais de secret.
Build : build.ps1 → dist\MremoteLP.exe (single-file self-contained, IncludeNativeLibrariesForSelfExtract).
Tests : dotnet test tests\MremoteLP.Tests\MremoteLP.Tests.csproj --filter "FullyQualifiedName~MremoteLP.Tests.<Inheritance|Security|Persistence|Import|QuickConnect>".
