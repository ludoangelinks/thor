# Journal des versions

La version est définie dans `Directory.Build.props` (`<Version>`), affichée dans la barre de titre et les
paramètres, et visible dans les propriétés de `MremoteLP.exe` (onglet Détails).
Avant de partager un exe : `.\build.ps1 -Bump patch` (correctif), `-Bump minor` (fonctionnalité) ou `-Bump major`,
puis ajouter une section ci-dessous et créer le tag git `vX.Y.Z`.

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
