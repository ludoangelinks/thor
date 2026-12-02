using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using MremoteLP.Core.Logging;
using MremoteLP.Protocols;

namespace MremoteLP.App.Views.Tabs;

/// <summary>Message affiché quand le runtime WebView2 est absent (aucun plantage).</summary>
public partial class WebView2MissingPanel : UserControl
{
    public WebView2MissingPanel()
    {
        InitializeComponent();
    }

    public void SetDetail(string? detail)
    {
        if (!string.IsNullOrWhiteSpace(detail))
        {
            MessageText.Text = detail;
        }
    }

    private void OnDownload(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(IWebView2EnvironmentProvider.RuntimeDownloadUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Ouverture du lien de téléchargement WebView2 impossible", ex);
        }
    }
}
