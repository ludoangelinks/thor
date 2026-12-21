# Journal des versions

La version est définie dans `Directory.Build.props` (`<Version>`), affichée dans la barre de titre et les
paramètres, et visible dans les propriétés de `Thor.exe` (onglet Détails).
Pour partager une version : écrire la section ci-dessous, puis `.\build.ps1 -Bump minor -Release`
(`-Bump patch` pour un correctif, `-Bump major` pour une rupture). Le script publie la release GitHub (tag `vX.Y.Z`,
exe, notes de cette section) et les utilisateurs reçoivent la mise à jour automatiquement.

## 1.6.30 — 2026-12-21

- Diagnostic des gels : le journal note désormais une interface qui ne répond plus (plus de 10 s), une fenêtre
  principale bloquée par une boîte modale (plus de 60 s, avec la liste des fenêtres ouvertes), la veille et le
  verrouillage de Windows, ainsi que chaque connexion et déconnexion RDP avec son code.

## 1.6.29 — 2026-12-17

- Onglets : la latence affichée est mesurée par ping. Thor n'ouvre plus de connexion TCP de mesure toutes les
  10 s vers les hôtes SSH (les routeurs Cisco journalisaient « Connection closed by… » à chaque mesure) ;
  RDP et web reviennent à la mesure TCP si le ping est bloqué.

## 1.6.28 — 2026-12-17

- SSH : case « Sans keepalive » (Configuration, et section Avancé de l'éditeur) pour ne plus envoyer de paquets
  de maintien de connexion aux équipements qui les supportent mal. Décochée, la session reprend la valeur de son dossier.

## 1.6.27 — 2026-12-14

- SSH : la bannière de connexion envoyée par certains équipements (Cisco) n'ouvre plus une fenêtre vide
  d'authentification à valider ; Thor y répond seul.

## 1.6.26 — 2026-12-14

- SSH : Thor n'ouvre plus de connexion de test juste avant la vraie connexion. Certains routeurs (Cisco)
  refusaient la seconde connexion arrivée aussitôt après la première (« ConnectionReset ») ; la connexion rapide
  marchait seulement grâce au délai de saisie du mot de passe. Un hôte muet est toujours abandonné au bout de 5 s.
- SSH : un équipement qui ferme la connexion avant de s'annoncer est désormais signalé clairement.

## 1.6.25 — 2026-12-14

- SSH : si un équipement (routeur Cisco…) coupe la connexion quand on lui envoie le mot de passe directement,
  Thor réessaie une fois en question-réponse avec le mot de passe enregistré. Une coupure pendant
  l'authentification est désormais signalée comme telle au lieu de « ConnectionReset ».
- Démarrage : un fichier de Thor tenu ouvert un instant (antivirus, OneDrive) ne fait plus échouer le démarrage
  ni l'enregistrement ; Thor réessaie, et ne perd plus la nouvelle version si Windows a déjà écarté l'ancienne.

## 1.6.24 — 2026-12-14

- Onglets web : au premier chargement d'une page de connexion lente (vCenter), l'identifiant et le mot de passe
  restent remplis sans avoir à rafraîchir. Thor surveille le formulaire 60 s (au lieu de 10) et le remplit de
  nouveau s'il est vidé, tant que tu n'as ni tapé ni cliqué dans la page.

## 1.6.23 — 2026-12-11

- Onglets web : le texte du bouton « Ouvrir dans le navigateur » n'est plus coupé en bas.

## 1.6.22 — 2026-12-09

- Recherche façon mRemoteNG : l'arbre se filtre au lieu d'afficher une liste à part. Les sessions trouvées restent dans
  leurs dossiers parents (dépliés le temps de la recherche) et Thor se place sur la première. Entrée la connecte,
  Flèche bas passe dans l'arbre ; en effaçant la recherche, l'arbre retrouve ses dossiers ouverts ou fermés.
  Le filtre favoris s'affiche de la même façon.

## 1.6.21 — 2026-12-08

- Barre d'outils : l'icône « Importer » a sa flèche vers le haut.

## 1.6.20 — 2026-12-08

- Palette de recherche : un double clic sur la loupe ne renvoie plus Thor derrière les autres applications (la palette
  attend la fin de l'activation de la fenêtre avant de se fermer).

## 1.6.19 — 2026-12-08

- Onglets : la fermeture est instantanée. L'onglet disparaît et son voisin s'affiche tout de suite ; la déconnexion
  (RDP surtout) se termine ensuite en arrière-plan, sans l'état « Déconnexion… » visible ni gel de l'écran.

## 1.6.18 — 2026-12-08

- RDP via broker (collection RDS) : correction de fond de l'erreur intermittente « impossible de vérifier que les
  ordinateurs appartiennent à la même batterie ». Après la redirection, Thor s'authentifie auprès de l'hôte de session
  sous son propre nom (équivalent de `use redirection server name:i:1` des fichiers .rdp) au lieu de celui du broker,
  que Kerberos refusait.

## 1.6.17 — 2026-12-08

- Arbre des sessions : « Trier de A à Z » et « Trier de Z à A » dans le menu clic droit (dossier visé et ses
  sous-dossiers ; « Tout trier » sur la zone vide). Dossiers d'abord, ordre naturel (srv2 avant srv10), enregistré.

## 1.6.16 — 2026-12-08

- RDP via broker (collection RDS) : la redirection vers l'hôte de session n'est plus refusée (« impossible de vérifier
  que les ordinateurs appartiennent à la même batterie »). Pour ces sessions seulement, la vérification du serveur est
  désactivée, comme dans mRemoteNG ; les autres sessions gardent l'avertissement de certificat.

## 1.6.15 — 2026-12-08

- RDP : Thor ne plante plus quand Windows affiche l'avertissement de certificat du serveur (premier accès à un
  serveur, redirection par un broker RDS…). L'avertissement s'affiche et la connexion continue après acceptation.

## 1.6.14 — 2026-12-08

- Terminal SSH : Ctrl+C copie la sélection (sans sélection, il interrompt la commande comme avant) et Ctrl+V colle le
  presse-papiers. Ctrl+Maj+C et Ctrl+Maj+V restent disponibles.
- Onglets Web : la lecture du presse-papiers est accordée sans invite, pour coller dans les consoles Web (vCenter,
  noVNC…).

## 1.6.13 — 2026-12-08

- Menus contextuels, sous-menus et infobulles : retour du thème sombre (la 1.6.12 affichait le menu clair de Windows,
  avec sa barre verticale à gauche). Ils suivent toujours la police et la taille choisies.

## 1.6.12 — 2026-12-08

- Paramètres › Général : choix de la police de l'application (polices d'interface installées, avec aperçu) et de sa
  taille (11 à 16 px), appliqués aussitôt à toutes les fenêtres et mémorisés. La police du terminal reste séparée.
- Interface plus dense par défaut, proche de mRemoteNG : Segoe UI 12 px, lignes de l'arbre, barre d'outils, champs et
  listes resserrés ; tout suit la taille choisie.
- Panneau Configuration resserré : Nom, Hôte / IP, Identifiant, Mot de passe et Domaine en tête, puis Protocole, Port,
  Profil ; affichage (icône, couleur, favori) et notes à la fin.
- RDP via broker et passerelle : « Broker / collection » (LoadBalanceInfo ; un simple nom de collection devient
  `tsv://MS Terminal Services Plugin.1.<collection>`) et passerelle RD Gateway (hôte[:port], jamais / toujours /
  automatique, identifiants identiques à la session, propres ou demandés à la connexion). Réglages héritables par dossier,
  dans l'éditeur et le panneau Configuration ; mot de passe de passerelle chiffré comme les autres ; passerelle
  injoignable signalée avant la connexion ; un rebond SSH reste prioritaire sur la passerelle.
- Import mRemoteNG : passerelle RD (hôte, mode, identifiants) et LoadBalanceInfo repris.
- Clic molette n'importe où sur un onglet : il se ferme (au relâchement du bouton, comme dans un navigateur).

## 1.6.11 — 2026-12-08

- Panneau « Configuration » sous l'arbre, à la manière de mRemoteNG : propriétés de la session ou du dossier
  sélectionné (affichage, connexion, SSH, RDP, Web, notes), modifiables sur place et enregistrées dès qu'un champ est
  validé (sortie du champ ou Entrée). La case à droite d'un champ le fait hériter du dossier parent (valeur héritée en
  info-bulle) ; le crayon ouvre l'éditeur complet (rebonds, tunnels). Afficher / masquer : bouton ⓘ de la barre
  d'outils ou Ctrl+Maj+B ; hauteur réglable par glisser, mémorisée.
- Barre d'état du bas supprimée (les tunnels restent accessibles par la barre d'outils, la sécurité par les Paramètres).

## 1.6.10 — 2026-12-08

Corrections issues de la vérification en conditions réelles (SSH, SFTP, tunnels, Web, imports, mot de passe maître).

- SFTP : le chmod applique enfin le mode demandé (640 donnait un mode faux) et gère setuid, setgid et sticky ; ces bits
  sont aussi affichés à la lecture.
- Terminal : Ctrl+Maj+V ne colle plus le texte deux fois.
- Empreinte changée (clé SSH ou certificat renouvelé) : le dialogue propose « Oublier l'ancienne empreinte… » ; après
  confirmation, la reconnexion présente la nouvelle empreinte pour vérification au lieu de rester bloquée.
- Fermeture d'un onglet Web : plus d'avertissement « CoreWebView2 members cannot be accessed » et le mot de passe en
  mémoire est toujours effacé.
- Accessibilité : les lecteurs d'écran annoncent le nom des sessions de l'arbre, des onglets, des entrées de la palette,
  des tunnels, des éléments de l'aperçu d'import et des dossiers de destination (au lieu d'un nom de classe) ; champs de
  police et de keepalive nommés ; menu de l'onglet ouvrable au clavier.
- `THOR_DATA_DIR` : variable d'environnement facultative qui isole toutes les données de Thor (sessions, paramètres,
  journaux, WebView2) dans un dossier, pour tester sans toucher à l'installation habituelle.

## 1.6.9 — 2026-12-07

- Les fenêtres ouvertes par une page Web (journal des logs Sophos, `window.open`, formulaire `target=_blank`)
  s'affichent dans leur onglet : l'onglet reçoit la fenêtre créée par la page au lieu de recharger son adresse, ce qui
  laissait vide une fenêtre écrite par script ou ouverte par un envoi de formulaire.

## 1.6.8 — 2026-12-04

- Remplissage des identifiants Web : les 10 s de surveillance ne commencent qu'une fois la page réellement affichée
  (onglet ouvert pendant que la vue n'est pas encore dimensionnée), et chaque remplissage lancé est journalisé (hôte,
  présence de l'identifiant et du mot de passe, jamais leur valeur) pour diagnostiquer un échec.

## 1.6.7 — 2026-12-04

- Remplissage des identifiants Web plus fiable au premier chargement (vCenter) : si la page vide les champs après le
  remplissage, Thor les remplit de nouveau pendant 10 s, jusqu'à ce que l'utilisateur tape ou clique lui-même.

## 1.6.6 — 2026-12-04

- « Coller le presse-papiers en saisie clavier » ne faisait rien dans la console vCenter : elle s'ouvre dans un onglet
  popup, sans connexion propre, que Thor considérait comme déconnecté. La saisie y est désormais autorisée.

## 1.6.5 — 2026-12-04

- « Coller le presse-papiers en saisie clavier » fonctionne dans la console Web des VM vCenter : dans un onglet Web,
  le texte est tapé avec de vraies touches (disposition clavier de Thor, Maj/AltGr, codes de balayage) que la console
  transmet à la VM. La VM doit utiliser la même disposition clavier que le poste.

## 1.6.4 — 2026-12-04

- Ouvrir une session RDP déjà ouverte (double-clic, palette) affiche son onglet au lieu d'en ouvrir un second : une
  deuxième connexion au même serveur expulsait la première et pouvait figer Thor. Une session encore en cours de
  connexion est aussi simplement réaffichée. « Dupliquer » ouvre toujours une nouvelle connexion.

## 1.6.3 — 2026-12-04

- Sessions Web : après la saisie automatique des identifiants, la page est prévenue comme pour une frappe au
  clavier ; le bouton « Login » du vCenter, qui restait grisé, s'active.

## 1.6.2 — 2026-12-03

- Thème « Bleu nuit » : le fond des fenêtres est bien marine ; il restait gris comme le thème sombre (le fond
  Mica de Windows passait par-dessus).

## 1.6.1 — 2026-12-03

- Sessions Web : l'identifiant et le mot de passe sont aussi saisis quand le formulaire de connexion est dans un
  cadre de la page (iLO HPE, par exemple), toujours uniquement sur l'hôte de la session.

## 1.6.0 — 2026-12-03

- Nouveau thème « Bleu nuit » (Paramètres > Thème) : fonds marine, lignes bleu ardoise, accent bleu vif, terminal
  assorti ; mêmes icônes néon que le thème sombre.
- Thème clair : icônes au trait bleu marine → sarcelle → or, sans halo, bien lisibles sur fond clair. Le thème
  sombre ne change pas.
- Favoris : un dossier peut être mis en favori (menu ou éditeur). Le filtre étoile liste les dossiers favoris puis
  les sessions favorites ; un double-clic (ou Entrée) sur un dossier l'ouvre dans l'arbre. Une recherche avec le
  filtre étoile inclut les sessions rangées dans un dossier favori. Le menu indique « Ajouter aux » / « Retirer
  des favoris » et agit sur toute la sélection multiple.
- Menu de l'arbre : « Tout déplier » et « Tout replier » ; « Nouveau dossier à la racine » retiré du menu des
  éléments (il reste dans le menu du clic droit dans le vide) ; « Connecter » et « Dupliquer » masqués sur un dossier.
- Supprimer (menu ou Suppr) agit sur toute la sélection multiple, avec une seule confirmation.
- Raccourcis : Ctrl+Maj+W (fermer l'onglet) et Ctrl+Maj+K (palette) fonctionnent partout, y compris dans le
  terminal où Ctrl+W et Ctrl+K restent au shell ; le menu de l'onglet affiche Ctrl+Maj+W.

## 1.5.12 — 2026-12-03

- Connexion rapide animée : le champ glisse en s'élargissant avec un fondu et un léger rebond, les icônes voisines
  suivent en douceur, et l'éclair du bouton pivote ; la fermeture se replie de la même façon.

## 1.5.11 — 2026-12-03

- Barre du haut : les icônes (nouvelle session, dossier, import, tunnels, palette, paramètres) suivent directement
  le bouton « Connexion rapide » et se décalent à droite du champ quand il se déroule.

## 1.5.10 — 2026-12-03

- Séparation entre l'arbre et les onglets : une simple ligne plus contrastée, sans la poignée grise centrale qui
  ressemblait à une barre de défilement ; elle passe en couleur d'accent au survol et pendant le redimensionnement.

## 1.5.9 — 2026-12-03

- Connexion rapide : texte d'aide plus clair, avec des exemples au choix (« rdp srv01 », « ssh root@srv01 » ou
  « https://site ») au lieu d'une liste qui laissait croire qu'il fallait tout taper.

## 1.5.8 — 2026-12-03

- Connexion rapide : un bouton « Connexion rapide » à gauche déroule un champ deux fois plus court ; Entrée ou le
  bouton connecte, Échap (ou le bouton avec un champ vide) le replie ; Ctrl+L le déroule directement.
- Arbre : une session ouverte dans un onglet a son nom en gras et une pastille d'état sur son icône (vert
  connecté, orange en cours, rouge en échec, gris déconnecté) ; un dossier affiche un badge vert avec le nombre de
  sessions ouvertes qu'il contient. Visible aussi dans les résultats de recherche.

## 1.5.7 — 2026-12-02

- Arbre : la barre de défilement ne saute plus en bas après la création, la modification ou le déplacement d'un
  élément ; elle reste où elle était.
- Arbre : déplier un dossier n'ouvre plus ses sous-dossiers ; replier un dossier replie aussi ses sous-dossiers.

## 1.5.6 — 2026-12-02

- Thème clair : textes nettement plus foncés (principal, secondaire et tertiaire) pour une meilleure lisibilité.
- Arbre, glisser-déposer moins sensible : le déplacement ne démarre qu'après 14 px et un bref appui, un clic qui
  bouge un peu reste un clic.
- Arbre, déplacement visible : l'élément déplacé est estompé, le dossier cible est encadré ou une ligne marque
  l'insertion (avant / après), et une étiquette près du curseur indique « Déplacer « X » dans « Y » » (ou
  « Impossible ici »). Le haut et le bas d'un dossier placent avant / après lui, le centre dedans ; Échap annule.

## 1.5.5 — 2026-12-02

- Recherche : chaque résultat affiche, sous son nom, le dossier qui le contient (« Client › Site »).

## 1.5.4 — 2026-12-02

- Onglets : le nom des onglets inactifs était presque invisible (même teinte que le fond) ; il suit désormais la
  couleur de texte du thème, en clair comme en sombre, l'onglet actif restant plus contrasté.

## 1.5.3 — 2026-12-02

- Éditeur : la valeur héritée affichée dans un champ sert de proposition ; il suffit de la modifier (saisie,
  case, liste ou mot de passe) pour que « Hériter » se décoche, sans décocher la case avant.
- Nouveau dossier : le port n'est plus hérité ; il reste vide (« Port par défaut du protocole »), donc les
  sessions du dossier utilisent 22, 3389 ou 443 selon leur protocole, même sous un dossier importé qui impose un port.
- Nouvelle session : identifiant et mot de passe reprennent l'héritage du dossier ou du profil au lieu d'être vidés.

## 1.5.2 — 2026-12-02

- Recherche : le nom d'un dossier (un client, par exemple) trouve toutes les sessions qu'il contient, y compris
  dans ses sous-dossiers ; il se combine avec les autres mots (« decotec fil003 »).

## 1.5.1 — 2026-12-02

- Thème : le passage clair/sombre s'applique aussi aux fenêtres déjà ouvertes (Paramètres restait sombre).
- Création d'un dossier ou d'une session : champ « Emplacement » pour choisir la racine ou n'importe quel dossier
  de l'arborescence.

## 1.5.0 — 2026-12-02

- Thèmes adoucis : le mode sombre passe au gris anthracite, le mode clair au blanc cassé ; le terminal suit.
- Menu de l'onglet « Coller le presse-papiers en saisie clavier » : envoyé au terminal SSH, tapé caractère par
  caractère dans RDP et Web (utile sur l'écran d'ouverture de session) ; la frappe s'arrête si Thor perd le
  premier plan, et le texte n'est jamais journalisé.
- Arbre : « Nouveau dossier à la racine » dans le menu des éléments, menu du clic droit dans le vide (session ou
  dossier à la racine) ; un clic dans le vide ou hors de l'arbre annule la sélection.

## 1.4.1 — 2026-12-02

- Arbre : sélection multiple (Ctrl+clic, Maj+clic pour une plage, Échap pour annuler) ; les menus « Icône » et
  « Couleur » s'appliquent à tous les éléments sélectionnés. En recherche, la liste accepte aussi Ctrl et Maj.
- Web : une URL complète saisie dans le champ hôte (`https://hôte:port/chemin`) est acceptée ; elle plantait
  auparavant (« Invalid URI »). L'éditeur range le schéma, le port et le chemin dans leurs champs.

## 1.4.0 — 2026-12-02

- Nouvelle icône de dossier (néon), utilisée par défaut pour tous les dossiers et proposée dans le choix d'icônes.
- Icône par défaut des sessions sans icône choisie, d'après le port effectif : 22 → Terminal / console,
  3389 → Serveur Windows, 443 → Site web ; à défaut, d'après le protocole (SSH, RDP, Web).
- Import MobaXterm : le protocole vient du type de session, quelle que soit l'icône (types 0 SSH, 4 RDP,
  11 navigateur) ; reprise de la clé privée SSH, du domaine et des options RDP ; fichiers Windows-1252 et valeurs
  contenant « # » pris en charge.

## 1.3.0 — 2026-12-02

- L'application s'appelle désormais Thor partout : titre, exe `Thor.exe`, données dans `%APPDATA%\Thor` et
  `%LOCALAPPDATA%\Thor`.
- SSH et RDP : l'hôte est testé (5 s) avant de demander les identifiants ; un hôte injoignable affiche directement
  l'erreur avec « Reconnecter ».
- RDP : plus de fenêtre « Sécurité Windows » ; les identifiants sont demandés par Thor, et redemandés (3 essais) en
  cas d'identifiant ou de mot de passe refusé.
- Import mRemoteNG : les paramètres des dossiers (port, résolution, couleurs, NLA, redirections, console) sont
  importés et hérités par les sessions.
- Accessibilité : les boutons-icônes ont un nom lisible par le Narrateur.

## 1.2.2 — 2026-12-02

- L'exécutable s'appelle désormais `Thor.exe`. Une copie installée sous le nom `MremoteLP.exe` continue de se mettre
  à jour (elle garde son nom) ; renommez-la en `Thor.exe` si vous le souhaitez. Les données restent dans
  `%APPDATA%\MremoteLP`.

## 1.2.1 — 2026-12-02

- Sessions Web : l'identifiant et le mot de passe de la session sont saisis automatiquement dans le formulaire de
  connexion du site (y compris les pages qui l'affichent après coup) et utilisés pour l'authentification HTTP
  (Basic/NTLM). Uniquement sur l'hôte de la session, jamais sur un autre site ; le formulaire n'est pas validé.

## 1.2.0 — 2026-12-02

- Mise à jour automatique : vérification des releases GitHub au démarrage (désactivable dans Paramètres) et bouton « Rechercher des mises à jour » ; téléchargement vérifié (SHA-256), remplacement de l'exe et redémarrage.
- `build.ps1 -Release` publie la release GitHub (tag, exe, notes du CHANGELOG).

## 1.1.1 — 2026-12-02

- Icônes « Serveur Windows » (logo à quatre vitres en perspective) et « Serveur Linux » (manchot Tux) redessinées.

## 1.1.0 — 2026-12-02

- Nouveau pack de 29 icônes de nœuds au trait fin, dégradé bleu → turquoise → or avec halo : serveurs Windows/Linux,
  postes (écran, tour, portable), pare-feu, switch, routeur, Wi-Fi, réseau, sites web, base de données, stockage, NAS,
  hyperviseur, VM, conteneur, cloud, imprimante, téléphone IP, caméras, onduleur, terminal, bâtiment, mobile.
- L'éditeur affiche des engrenages pour « Par défaut » ; l'arborescence garde les symboles par protocole quand aucune
  icône n'est choisie.
- Les anciennes icônes « Bureau à distance » et « IoT » sont remplacées par « Poste de travail » et « Équipement réseau ».

## 1.0.0 — 2026-12-02

Première version suivie.

- Sessions SSH, RDP et Web dans des onglets, arborescence avec héritage des paramètres et profils d'identifiants.
- Terminal xterm.js avec coloration de l'invite, recherche, copier-coller.
- Panneau « Fichiers » SFTP rétractable dans les onglets SSH (Ctrl+Maj+E), qui suit le dossier du terminal.
- Explorateur SFTP, file de transferts, tunnels SSH.
- Import mRemoteNG et MobaXterm.
- Secrets chiffrés (AES-256-GCM), mode mot de passe maître.
- Icônes de nœuds style néon (serveur, Linux, switch, pare-feu, routeur, poste, bureau à distance, cloud, base de données, IoT…).
- Le message « Déconnecté » ne s'affiche plus en double.
