using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using AnTiltOte.Models;
using AnTiltOte.Rendering;

namespace AnTiltOte.UI;

public partial class CapileModalWindow : Window
{
    private readonly AppLanguage _lang;
    private readonly List<DonateChoice> _choices = [];
    private DonateChoice? _selected;

    public CapileModalWindow(DonateWalletsConfig walletsConfig, AppLanguage language)
    {
        InitializeComponent();
        _lang = language;
        ApplyLanguage();
        PopulateOptions(walletsConfig.GetActiveLinks(), walletsConfig.GetActiveWallets());
    }

    private void ApplyLanguage()
    {
        if (_lang != AppLanguage.En) return;

        TitleText.Text = "Tip 1 BB · Anti-Badbeat Karma Chain";
        StoryText.Text = "100% free, open-source, and zero ads. Saved you from river ICU? Protected your mouse or shipped a big one with eyes closed? Scan the QR code to drop 1 BB for coffee and keep the anti-badbeat karma chain alive — legend says breaking it summons a runner-runner on the bubble! 🍀";
        NoWalletsHint.Text = "💚 No tip links or wallets are configured in this build. Sharing your Paper Medical Card with your group already pays it forward!";
        ClosingText.Text = "Or just send anTILTote to the friend who tilts the hardest in your group chat — we're already even!";
        CloseBtn.Content = "Close · Protect the EV 🍀";
        OpenLinkBtn.Content = "🌐 Open";
        CopyPayloadBtn.Content = "📋 Copy";
    }

    private void PopulateOptions(IReadOnlyList<DonateLinkEntry> links, IReadOnlyList<DonateWalletEntry> wallets)
    {
        _choices.Clear();
        OptionPillsPanel.Children.Clear();

        foreach (DonateLinkEntry link in links)
        {
            _choices.Add(new DonateChoice(
                PillLabel: $"⚡ {link.Platform}",
                Title: link.Platform,
                Note: string.IsNullOrWhiteSpace(link.Note)
                    ? (_lang == AppLanguage.En ? "Scan QR with your phone camera or click Open" : "Aponte a câmera do celular pro QR Code ou clique em Abrir")
                    : link.Note,
                Payload: link.Url.Trim(),
                IsLink: true));
        }

        foreach (DonateWalletEntry w in wallets)
        {
            string shortLabel = string.IsNullOrWhiteSpace(w.Symbol) ? w.Network : w.Symbol;
            _choices.Add(new DonateChoice(
                PillLabel: $"🪙 {shortLabel}",
                Title: w.Network,
                Note: string.IsNullOrWhiteSpace(w.Note)
                    ? (_lang == AppLanguage.En ? "Scan QR in your wallet app or copy address" : "Escaneie o QR Code na sua carteira ou copie o endereço")
                    : w.Note,
                Payload: w.Address.Trim(),
                IsLink: false));
        }

        if (_choices.Count == 0)
        {
            QrShowcasePanel.Visibility = Visibility.Collapsed;
            NoWalletsPanel.Visibility = Visibility.Visible;
            return;
        }

        NoWalletsPanel.Visibility = Visibility.Collapsed;
        QrShowcasePanel.Visibility = Visibility.Visible;

        for (int i = 0; i < _choices.Count; i++)
        {
            DonateChoice choice = _choices[i];
            RadioButton pill = new()
            {
                GroupName = "DonateChoices",
                Content = choice.PillLabel,
                Style = (Style)FindResource("PillRadio"),
                Margin = new Thickness(0, 0, 5, 5),
                IsChecked = i == 0
            };
            pill.Checked += (_, _) => SelectChoice(choice);
            OptionPillsPanel.Children.Add(pill);
        }

        SelectChoice(_choices[0]);
    }

    private void SelectChoice(DonateChoice choice)
    {
        _selected = choice;
        SelectedOptionTitle.Text = choice.Title;
        SelectedOptionNote.Text = choice.Note;
        SelectedOptionPayload.Text = choice.Payload;
        OpenLinkBtn.Visibility = choice.IsLink ? Visibility.Visible : Visibility.Collapsed;

        try
        {
            QrImage.Source = QrCodeRenderer.RenderBitmap(choice.Payload, pixelSize: 220);
        }
        catch
        {
            QrImage.Source = null;
        }
    }

    private void OpenSelectedLink_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || !_selected.IsLink) return;
        try
        {
            Process.Start(new ProcessStartInfo(_selected.Payload) { UseShellExecute = true });
            CopyFeedbackText.Text = _lang == AppLanguage.En
                ? $"🌐 Opening {_selected.Title} in your browser! Good karma activated 🍀"
                : $"🌐 Abrindo {_selected.Title} no navegador! Corrente anti-badbeat ativada 🍀";
            CopyFeedbackText.Visibility = Visibility.Visible;
        }
        catch
        {
            // Ignore shell open error
        }
    }

    private void CopySelectedPayload_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        try
        {
            Clipboard.SetText(_selected.Payload);
            CopyFeedbackText.Text = _lang == AppLanguage.En
                ? $"✅ {_selected.Title} copied! Good karma activated 🍀"
                : $"✅ {_selected.Title} copiado! Corrente anti-badbeat ativada 🍀";
            CopyFeedbackText.Visibility = Visibility.Visible;
        }
        catch
        {
            // Ignore busy clipboard
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private sealed record DonateChoice(string PillLabel, string Title, string Note, string Payload, bool IsLink);
}
