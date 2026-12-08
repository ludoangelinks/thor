# Thor

Gestionnaire de connexions SSH / RDP / Web / SFTP pour Windows (WPF, .NET 10), dans l'esprit de mRemoteNG et MobaXterm.

## Prérequis

- Windows 10 22H2 ou Windows 11, x64.
- WebView2 Runtime (terminal, onglets Web) : <https://developer.microsoft.com/microsoft-edge/webview2/>. S'il est absent, l'application affiche un message dans l'onglet concerné.
- L'exécutable est autonome : aucun runtime .NET à installer.

## Installation

1. Télécharger `Thor.exe` depuis la dernière release : <https://github.com/ludoangelinks/thor/releases/latest/download/Thor.exe>.
2. Le placer dans un dossier où l'utilisateur peut écrire (par exemple `%LOCALAPPDATA%\Programs\Thor\`), sinon la mise à jour automatique ouvre seulement la page de la release.
3. Le lancer ; si SmartScreen s'affiche : « Informations complémentaires » puis « Exécuter quand même ».

Les versions suivantes s'installent ensuite toutes seules (vérification au démarrage, ou Paramètres › « Rechercher des mises à jour »).

## Compilation

SDK .NET 10 requis (trouvé dans `%LOCALAPPDATA%\Microsoft\dotnet` puis dans le PATH).

```powershell
.\build.ps1                 # publie dist\Thor.exe (single-file, autonome, win-x64)
.\build.ps1 -RunTests       # lance d'abord les tests
.\build.ps1 -DryRun         # affiche les commandes sans rien exécuter
```

Codes de sortie : 0 OK, 1 dotnet introuvable, 2 tests KO, 3 publication KO, 4 exe absent.

La publication est en ReadyToRun (démarrage plus rapide) avec les bibliothèques natives incluses : l'exe pèse environ 195 Mio et `dist\` ne contient que `Thor.exe`. Le tout premier lancement extrait les bibliothèques natives (environ 4 s), les suivants démarrent en environ 2 s.

L'exécutable n'est pas signé : SmartScreen peut afficher un avertissement. Cliquez sur « Informations complémentaires » puis « Exécuter quand même ».

### Interop RDP

Les assemblies `lib\MSTSCLib.dll` et `lib\AxMSTSCLib.dll` (équivalent tlbimp/aximp) se régénèrent avec `tools\gen-rdp-interop.ps1`, à lancer avec `powershell.exe` 5.1 (pas pwsh).

## Emplacements des données

| Donnée | Emplacement |
|---|---|
| Sessions | `%APPDATA%\Thor\sessions.json` (chemin configurable dans Paramètres, y compris un partage réseau) |
| Paramètres | `%APPDATA%\Thor\settings.json` |
| Sauvegardes (10 conservées) | `%APPDATA%\Thor\backups\` |
| Clé mémorisée (DPAPI) | `%APPDATA%\Thor\masterkey.dpapi` |
| Surcharge des types MobaXterm | `%APPDATA%\Thor\mobaxterm-types.json` |
| Logs quotidiens | `%LOCALAPPDATA%\Thor\logs\app-yyyyMMdd.log` (jamais de secret) |
| Données WebView2 | `%LOCALAPPDATA%\Thor\WebView2` |
| Fichiers temporaires | `%TEMP%\Thor` |

## Mot de passe maître

Optionnel. Deux modes :

- `default` : protection par défaut, sans saisie (clé dérivée d'une constante interne ; protège contre la lecture directe du fichier, pas contre un attaquant qui connaît l'application).
- `master` : les secrets sont chiffrés avec une clé dérivée de votre mot de passe.

Points à connaître :

- « Mémoriser sur ce poste » conserve la clé chiffrée via DPAPI (compte Windows courant) pour ne plus saisir le mot de passe.
- Sans saisie (ni clé mémorisée), les paramètres de connexion restent lisibles, mais pas les secrets : ils sont demandés à la connexion.
- Perte du mot de passe = secrets irrécupérables.
- Activer, changer ou supprimer le mot de passe re-chiffre tous les secrets de façon atomique (document cloné, sauvegarde, remplacement du fichier ; la clé en mémoire ne change qu'après réussite).

## Format des secrets

`enc:v1:` + base64(nonce 12 o | texte chiffré | tag 16 o), AES-256-GCM, clé dérivée par PBKDF2-SHA256 (600 000 itérations, sel 16 o stocké dans `sessions.json`).

## Raccourcis

| Raccourci | Action |
|---|---|
| Ctrl+K | Palette de commandes |
| Ctrl+Tab | Onglet suivant |
| Ctrl+W | Fermer l'onglet |
| Ctrl+Shift+T | Rouvrir le dernier onglet fermé |

Dans le terminal, ces raccourcis sont relayés à l'application plutôt que transmis à la session.

## Import

- mRemoteNG (`confCons.xml`) : mots de passe importés (moteur AES-GCM et ancien format CBC, fichier protégé ou chiffré), re-chiffrés immédiatement.
- MobaXterm (`.ini`, `.mxtsessions`, Windows-1252 ou UTF-8) : sans les mots de passe. Le protocole vient du type de session (`#<icône>#<type>%…` : 0 SSH, 4 RDP, 11 navigateur), quelle que soit l'icône choisie. Sont repris l'hôte, le port, l'utilisateur (`DOMAINE\utilisateur` séparé en RDP), la clé privée SSH et, en RDP, console, lecteurs, presse-papiers, CredSSP, résolution (ajustée ou plein écran), son et couleurs. Ajout d'autres types via `%APPDATA%\Thor\mobaxterm-types.json` :

```json
[{"type":5,"protocol":"ssh","hostIndex":1,"portIndex":2,"userIndex":3,"label":"Type perso","validated":true}]
```

Les types non pris en charge (VNC, FTP, série, WSL…) sont ignorés et listés dans le rapport.

## Checklist de tests manuels

### Déjà vérifié sur l'exe publié

- Démarrage sans création du dossier WebView2 avant le premier onglet Web.
- Web : certificat auto-signé (TOFU) demandé, accepté puis mémorisé ; refus → page « Certificat refusé », « Actualiser » redemande.
- Terminal xterm.js chargé depuis les ressources embarquées ; échec de connexion SSH affiché avec bouton de reconnexion.
- RDP : contrôle ActiveX chargé depuis l'exe unique, dialogue d'identifiants, fond sombre pendant la connexion, négociation jusqu'à NLA sur 127.0.0.2.
- Palette Ctrl+K, éditeur de session, paramètres, état de sécurité, assistant d'import MobaXterm (aperçu + rapport).
- Journaux sans secret (`enc:v1:`, `password=` absents).

### Reste à vérifier en conditions réelles

Vérifié le 2026-12-08 contre un OpenSSH de test (WSL Debian) et une page HTTPS auto-signée locale, Thor isolé par
`THOR_DATA_DIR` :

- [x] SSH : mot de passe (refus explicite si faux), clé OpenSSH avec/sans passphrase (demandée si absente), keyboard-interactive, clé PPK avec/sans passphrase.
- [x] TOFU : première empreinte demandée (identique à celle du serveur) puis mémorisée ; changement d'empreinte refusé et signalé, « Oublier l'ancienne empreinte » redemande la nouvelle.
- [x] Terminal : copier, coller (une seule fois), recherche, redimensionnement (`stty size`), changement de police à chaud.
- [x] Coloration syntaxique : invite, commande, mots-clés d'erreur, IP ; écran alterné (vim) non altéré.
- [x] Keepalive (session inactive conservée) et reconnexion après coupure (détectée en moins d'une seconde).
- [x] Web : certificat auto-signé accepté puis mémorisé ; changement d'empreinte signalé ; remplissage des identifiants ; popup écrite par script.
- [x] SFTP : navigation, upload, download, file de transferts, chmod (y compris setuid), annulation d'un transfert (fichier partiel supprimé).
- [x] Rebond (jump host) en SSH et Web.
- [x] Tunnels -L, -R, -D (SOCKS5) et vue des tunnels actifs (arrêt d'un tunnel).
- [x] Imports mRemoteNG (GCM et CBC legacy, dossiers et héritage) et MobaXterm (.ini et .mxtsessions) : aperçu, destination, rapport.
- [x] Mot de passe maître : activer, mémoriser (DPAPI), changer (ancien refusé), déverrouiller au démarrage, supprimer.
- [x] Conflit multi-poste : « Recharger » et « Écraser ».
- [x] Restauration des onglets au démarrage.
- [x] WebView2 absent : message explicite et lien de téléchargement du runtime.
- [ ] RDP : NLA, redimensionnement dynamique, déconnexion (motif affiché) + reconnexion, plein écran, presse-papiers, lecteurs.
- [ ] Rebond (jump host) en RDP.
- [ ] Web : console ESXi (wss) ; « ouvrir dans le navigateur système ».
- [ ] SFTP : glisser-déposer depuis l'Explorateur.
- [ ] Détachement d'un onglet dans une fenêtre ; menu de l'onglet au clavier (Maj+F10).
- [ ] Airspace : menus, palette et dialogues visibles au-dessus d'un onglet RDP.

Pour un test SSH local rapide : activer le serveur OpenSSH de Windows (Paramètres › Fonctionnalités facultatives) ou `sudo apt install openssh-server` dans WSL, puis `ssh <utilisateur>@localhost` dans la barre de connexion rapide.

## Limites connues

- Import MobaXterm : les options RDP (console, redirections, résolution, son, couleurs) suivent le format public des `.mxtsessions` ; seules des sessions SSH ont été vérifiées sur un vrai fichier.
