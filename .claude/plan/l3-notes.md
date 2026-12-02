# Notes L3 (SSH / SFTP / tunnels) — font foi pour L5, L6, L7
- Namespace `MremoteLP.Protocols`. Publics : SshProtocolFactory, SshConnection, TunnelManager, TransferQueue, TcpLatencyProbe, PermissionsFormatter. Internes : SshClientFactory, SshAuthBuilder, SftpSession, ProgressStream, FreePort.
- `SshConnection.ConnectAsync` NE LÈVE PAS en cas d'échec : State=Failed et LastError (FR). Seule l'annulation relance OperationCanceledException (State revient à Disconnected). Côté UI : tester State/LastError.
- Échec de rebond : OpenJumpChainAsync lève InvalidOperationException (FR).
- `DataReceived` est émis sur un thread dédié (ShellPump) → marshaller vers le Dispatcher côté UI.
- Timeout de connexion SSH 120 s (la confirmation TOFU bloque le thread de connexion) : l'UI doit offrir l'annulation.
- Auth : mot de passe (+ repli KI répondu avec ce mot de passe) ; Auto = clé, mot de passe, KI ; secrets manquants/verrouillés → RequestCredentialsAsync ; passphrase → RequestKeyPassphraseAsync (3 essais) ; annulation → OperationCanceledException.
- SFTP : SftpClient sur la même ConnectionInfo, seule la clé d'hôte déjà validée est acceptée.
- PPK : SSH.NET 2026.0.1 lit le format PuTTY (RSA, ECDSA, Ed25519, aes256-cbc) ; sinon message FR de conversion PuTTYgen.
