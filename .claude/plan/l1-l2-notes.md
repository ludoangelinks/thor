# Notes L1 (persistance, sécurité, héritage)
- SecretVault s'abonne à DocumentReplaced et appelle InitializeAsync seul (sauf pendant ses re-chiffrements). En mode default, InitializeAsync attend la dérivation PBKDF2 (≈ 0,3-0,5 s) : L6 peut la lancer en tâche de fond sans bloquer l'affichage. Constructeur : paramètre `iterationsForNewHeaders` (tests seulement).
- Unprotect lève CryptographicException si la valeur ne commence pas par `enc:v1:`. Protect("") renvoie "".
- SessionTreeOperations.Move(node, newParent, index) : index = position d'insertion avant retrait (ajusté si même dossier). Add lève InvalidOperationException si dossier dans lui-même/descendant ; Remove lève sur la racine.
- ListBackups : sauvegardes régulières (≤ 10) ; sauvegardes `sessions-premigration-v{n}-…` séparées, jamais purgées. Sauvegarde avant chaque écriture si le fichier existe (y compris ReplaceDocumentAsync).
- LoadAsync ne lève pas DocumentReplaced ; ReloadAsync, ReplaceDocumentAsync (si Saved), RestoreBackupAsync le lèvent.
- InheritanceResolver : source d'une valeur propre = « Valeur propre » ; GetInheritedValue ignore la valeur propre du nœud mais tient compte de son profil d'identifiants.

# Notes L2 (import, connexion rapide)
- Dossiers mRemoteNG : seuls Username, Domain, Password sont repris (pas les ports/options RDP du conteneur).
- ImportService.Commit garde les Id de la prévisualisation : une prévisualisation ne doit être commitée qu'une fois (refaire PreviewAsync avant un second import).
- Mot de passe non déchiffrable → item Warning, mot de passe null.
- MobaXterm : codes 109=SSH, 91=RDP, 151=Navigateur, tous « à valider sur fichiers réels » ; surcharge %APPDATA%\MremoteLP\mobaxterm-types.json.
