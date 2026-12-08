namespace Thor.Protocols;

/// <summary>Table des motifs de déconnexion RDP courants, en français.</summary>
public static class RdpDisconnectReasons
{
    private static readonly Dictionary<int, string> Table = new()
    {
        [1] = "Déconnexion locale.",
        [2] = "Session fermée à distance par l'utilisateur.",
        [3] = "Session fermée par le serveur (fermeture de session ou arrêt).",
        [260] = "La résolution du nom DNS a échoué.",
        [262] = "Mémoire insuffisante sur le poste local.",
        [264] = "Délai de connexion dépassé.",
        [516] = "Connexion impossible : le serveur est injoignable ou le service Bureau à distance est arrêté.",
        [518] = "Mémoire insuffisante sur le poste local.",
        [520] = "Hôte introuvable : vérifiez le nom ou l'adresse.",
        [772] = "Échec de l'envoi des données (connexion réseau perdue).",
        [774] = "Mémoire insuffisante sur le poste local.",
        [776] = "Adresse IP du serveur invalide.",
        [1028] = "Échec de la réception des données (connexion réseau perdue).",
        [1030] = "Erreur de sécurité des données : la session a été interrompue.",
        [1032] = "Erreur interne du client Bureau à distance.",
        [1286] = "Méthode de chiffrement non prise en charge.",
        [1288] = "Le serveur a refusé le niveau de chiffrement demandé.",
        [1540] = "Échec de la reconnexion automatique.",
        [1542] = "Erreur de connexion au serveur.",
        [1544] = "Erreur de connexion au serveur.",
        [1796] = "Délai d'attente dépassé lors de la connexion.",
        [1798] = "Le serveur a fermé la connexion de façon inattendue.",
        [2052] = "Adresse du serveur invalide.",
        [2308] = "La connexion a été fermée par le serveur ou le réseau.",
        [2310] = "Erreur de protocole : la connexion a été interrompue.",
        [2311] = "Échec de la connexion sécurisée.",
        [2312] = "La licence du serveur Bureau à distance a expiré ou est invalide.",
        [2567] = "Identifiants refusés : nom d'utilisateur ou mot de passe incorrect.",
        [2822] = "Erreur de chiffrement : la connexion a été interrompue.",
        [2823] = "Le compte est verrouillé ou désactivé.",
        [3078] = "Erreur de décompression des données.",
        [3080] = "Erreur de décompression des données.",
        [2055] = "Échec de l'ouverture de session : identifiant ou mot de passe incorrect.",
        [3079] = "Restriction de compte (mot de passe vide refusé, horaires ou postes non autorisés).",
        [8455] = "Le serveur exige de nouveaux identifiants.",
        [3335] = "Le compte est verrouillé.",
        [3591] = "Le compte a expiré.",
        [3847] = "Le mot de passe a expiré.",
        [4615] = "Le mot de passe doit être changé avant de se connecter.",
        [3848] = "Échec de l'authentification : le certificat ou le compte n'est pas valide.",
    };

    public static bool IsNormalDisconnect(int reason) => reason is 0 or 1 or 2 or 3;

    public static bool IsAuthenticationFailure(int reason) => reason is 2055 or 2567 or 3079 or 8455;

    /// <summary>Plage supposée des codes RD Gateway : sert seulement au message de repli, après la description fournie par Windows.</summary>
    public static bool IsGatewayFailure(int reason) => reason is >= 5000 and < 8000 && reason != 8455;

    public static string? TryGet(int reason) => Table.GetValueOrDefault(reason);

    public static string Describe(int reason, string? systemDescription, bool viaGateway = false)
    {
        var known = TryGet(reason);
        if (known is not null)
        {
            return known;
        }

        if (!string.IsNullOrWhiteSpace(systemDescription))
        {
            return systemDescription.Trim();
        }

        if (viaGateway && IsGatewayFailure(reason))
        {
            return $"Échec de la connexion via la passerelle Bureau à distance (code {reason}).";
        }

        return $"Connexion RDP interrompue (code {reason}).";
    }
}
