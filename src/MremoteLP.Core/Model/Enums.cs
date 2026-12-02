namespace MremoteLP.Core.Model;

public enum ProtocolKind { Ssh, Rdp, Web }

public enum SshAuthMethod { Auto, Password, PrivateKey, KeyboardInteractive }

public enum RdpResolutionMode { FitToWindow, Fixed, FullScreen }

public enum RdpAudioMode { Local, Remote, None }

public enum TunnelKind { Local, Remote, Dynamic }

public enum ProtectionMode { Default, Master }

public enum FingerprintKind { SshHostKey, WebCertificate }
