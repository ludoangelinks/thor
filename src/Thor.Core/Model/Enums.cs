namespace Thor.Core.Model;

public enum ProtocolKind { Ssh, Rdp, Web }

public enum SshAuthMethod { Auto, Password, PrivateKey, KeyboardInteractive }

public enum RdpResolutionMode { FitToWindow, Fixed, FullScreen }

public enum RdpAudioMode { Local, Remote, None }

/// <summary>Usage de la passerelle Bureau à distance (Detect = automatique, contourne les adresses locales).</summary>
public enum RdpGatewayUsage { Never, Always, Detect }

/// <summary>Origine des identifiants présentés à la passerelle Bureau à distance.</summary>
public enum RdpGatewayCredentialsMode { SameAsSession, Own, Prompt }

public enum TunnelKind { Local, Remote, Dynamic }

public enum ProtectionMode { Default, Master }

public enum FingerprintKind { SshHostKey, WebCertificate }
