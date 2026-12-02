# Journal des versions

La version est définie dans `Directory.Build.props` (`<Version>`), affichée dans la barre de titre et les
paramètres, et visible dans les propriétés de `MremoteLP.exe` (onglet Détails).
Avant de partager un exe : `.\build.ps1 -Bump patch` (correctif), `-Bump minor` (fonctionnalité) ou `-Bump major`,
puis ajouter une section ci-dessous et créer le tag git `vX.Y.Z`.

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
