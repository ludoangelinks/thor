using System.Text;
using System.Windows;
using Thor.Core.Model;
using Thor.Protocols;

namespace Thor.App.Views.Dialogs;

/// <summary>Confirmation d'une nouvelle empreinte (TOFU) ou alerte de changement d'empreinte.</summary>
public partial class FingerprintDialogWindow : Wpf.Ui.Controls.FluentWindow
{
    public FingerprintDialogWindow(FingerprintPrompt prompt)
    {
        InitializeComponent();
        var mismatch = prompt.KnownFingerprint is not null && prompt.KnownFingerprint != prompt.Fingerprint;
        var isCert = prompt.Kind == FingerprintKind.WebCertificate;
        var target = $"{prompt.Host}:{prompt.Port}";

        if (mismatch)
        {
            HeadlineText.Text = "ATTENTION : l'empreinte a changé";
            MessageText.Text = $"L'empreinte {(isCert ? "du certificat" : "de la clé d'hôte")} de {target} ne correspond plus à celle mémorisée. "
                + "Quelqu'un peut usurper ce serveur ; la connexion est refusée. Si le changement est légitime (certificat renouvelé, serveur réinstallé), "
                + "oubliez l'ancienne empreinte puis reconnectez-vous : la nouvelle vous sera présentée pour vérification.";
            AcceptButton.Content = "Oublier l'ancienne empreinte…";
            CancelButton.Content = "Fermer";
        }
        else
        {
            HeadlineText.Text = isCert ? "Certificat inconnu" : "Serveur inconnu";
            MessageText.Text = $"Première connexion à {target}. Vérifiez l'empreinte SHA-256 avant de l'accepter ; elle sera mémorisée.";
        }

        DetailsBox.Text = BuildDetails(prompt, isCert, mismatch);
    }

    private static string BuildDetails(FingerprintPrompt p, bool isCert, bool mismatch)
    {
        var sb = new StringBuilder();
        if (!isCert)
        {
            sb.AppendLine("Algorithme : " + p.Algorithm);
        }

        if (p.CertificateSubject is not null) sb.AppendLine("Sujet : " + p.CertificateSubject);
        if (p.CertificateIssuer is not null) sb.AppendLine("Émetteur : " + p.CertificateIssuer);
        if (p.CertificateNotAfter is { } d) sb.AppendLine("Expire le : " + d.LocalDateTime.ToString("g"));
        if (p.CertificateError is not null) sb.AppendLine("Erreur : " + p.CertificateError);
        sb.Append("Empreinte (SHA-256) : ").AppendLine(p.Fingerprint);
        if (mismatch)
        {
            sb.Append("Empreinte mémorisée : ").AppendLine(p.KnownFingerprint);
        }

        return sb.ToString().TrimEnd();
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
