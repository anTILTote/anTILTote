using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using AnTiltOte.Audio;
using AnTiltOte.Engine;
using AnTiltOte.Interop;
using AnTiltOte.Models;
using AnTiltOte.Rendering;
using AnTiltOte.Services;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace AnTiltOte.UI;

public partial class MainWindow : Window
{
    private readonly ConfigStore _store;
    private readonly AppConfig _config;
    private readonly DailyStats _stats;
    private readonly SoundEngine _sound;
    private readonly OverlayManager _overlayManager;
    private readonly GlobalHotkeyManager _hotkeys;
    private readonly TrayService _tray;
    private readonly DispatcherTimer _toastTimer;

    private bool _suppressUiEvents = true;
    private bool _isExiting;
    private bool _trayHintShown;
    private string? _recordingPreviousValue;
    private IntPtr _hwnd;

    public MainWindow(ConfigStore store, AppConfig config, DailyStats stats, SoundEngine sound)
    {
        _store = store;
        _config = config;
        _stats = stats;
        _sound = sound;
        _sound.IsMuted = _config.AudioMuted;
        _sound.Volume = _config.AudioVolume;

        InitializeComponent();
        RestoreSavedControllerPosition();

        _overlayManager = new OverlayManager(_config, _stats, _store, _sound, () => _hwnd);
        _overlayManager.StatusMessage += ShowToast;
        _overlayManager.StatsChanged += () => Dispatcher.Invoke(RefreshStatsFooter);
        _overlayManager.AdjustModeChanged += active => Dispatcher.Invoke(() => UpdateAdjustButtonState(active));
        _overlayManager.ConfigChanged += () => Dispatcher.Invoke(SyncPresetRadios);

        _hotkeys = new GlobalHotkeyManager();
        _hotkeys.ApplyPressed += () => Dispatcher.Invoke(_overlayManager.ApplyDoseAtCursor);
        _hotkeys.ZicaPressed += () => Dispatcher.Invoke(_overlayManager.ApplyZicaStampAtCursor);
        _hotkeys.GiantCardPressed += () => Dispatcher.Invoke(_overlayManager.ApplyGiantCardShieldAtCursor);
        _hotkeys.ComboPressed += () => Dispatcher.Invoke(_overlayManager.ApplyComboAtCursor);
        _hotkeys.HideUnderCursorPressed += () => Dispatcher.Invoke(_overlayManager.HideUnderCursor);
        _hotkeys.WakeRequested += () => Dispatcher.Invoke(RestoreFromTray);

        _tray = new TrayService();
        _tray.OpenRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _tray.TestDoseRequested += () => Dispatcher.Invoke(() => _overlayManager.RunInstantDemo(this));
        _tray.AdjustRequested += () => Dispatcher.Invoke(_overlayManager.ToggleAdjustMode);
        _tray.RecordWinRequested += () => Dispatcher.Invoke(RecordWin);
        _tray.RecordBadBeatRequested += () => Dispatcher.Invoke(RecordBadBeat);
        _tray.CopyAtestadoRequested += () => Dispatcher.Invoke(CopyAtestadoCard);
        _tray.ExitRequested += () => Dispatcher.Invoke(ExitApplication);

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.2) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBanner.Visibility = Visibility.Collapsed;
        };

        PopulateDrawerDropdowns();
        LoadConfigIntoUi();
        RefreshStatsFooter();

        SourceInitialized += OnSourceInitialized;
        Closing += OnMainClosing;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _hotkeys.Attach(_hwnd);
        RegisterHotkeysAndReport();
    }

    private void OnMainClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_isExiting)
        {
            // Closing window minimizes cleanly to tray; explicit Exit via ⏻ or Tray -> Sair terminates 100%.
            e.Cancel = true;
            MinimizeToTray();
        }
    }

    private void RegisterHotkeysAndReport()
    {
        HotkeyRegistrationReport report = _hotkeys.RegisterAll(
            _config.HotkeyApply,
            _config.HotkeyZica,
            _config.HotkeyHideUnderCursor,
            _config.HotkeyPeek,
            _config.HotkeyGiantCard,
            _config.HotkeyCombo);

        if (report.Conflicts.Count > 0)
        {
            string msg = _config.Language == AppLanguage.En
                ? $"⚠️ Hotkey conflict: {string.Join(", ", report.Conflicts)}"
                : $"⚠️ Conflito de atalho: {string.Join(", ", report.Conflicts)}";
            HotkeyConflictLabel.Text = msg;
            HotkeyConflictLabel.Visibility = Visibility.Visible;
            ShowToast(msg);
        }
        else
        {
            HotkeyConflictLabel.Visibility = Visibility.Collapsed;
        }
    }

    private void PopulateDrawerDropdowns()
    {
        LuckySymbolCombo.ItemsSource = LuckySymbolsCatalog.All
            .Select(s => new ComboItem(s.Glyph, $"{s.Glyph}  {s.LabelPt}"))
            .ToList();
        LuckySymbolCombo.DisplayMemberPath = nameof(ComboItem.Label);
        LuckySymbolCombo.SelectedValuePath = nameof(ComboItem.Value);

        SymbolStyleCombo.ItemsSource = new List<ComboItem>
        {
            new(nameof(SymbolStyle.Neon), "Estilo: Neon Esmeralda"),
            new(nameof(SymbolStyle.Gold), "Estilo: Dourado Cassino"),
            new(nameof(SymbolStyle.Classic), "Estilo: Clássico Branco"),
            new(nameof(SymbolStyle.Red), "Estilo: Vermelho UTI")
        };
        SymbolStyleCombo.DisplayMemberPath = nameof(ComboItem.Label);
        SymbolStyleCombo.SelectedValuePath = nameof(ComboItem.Value);

        BorderStyleCombo.ItemsSource = new List<ComboItem>
        {
            new(nameof(BorderStyleMode.Solid), "Sólida"),
            new(nameof(BorderStyleMode.Dash), "Tracejada"),
            new(nameof(BorderStyleMode.Dot), "Pontilhada"),
            new(nameof(BorderStyleMode.None), "Sem borda")
        };
        BorderStyleCombo.DisplayMemberPath = nameof(ComboItem.Label);
        BorderStyleCombo.SelectedValuePath = nameof(ComboItem.Value);
    }

    private void LoadConfigIntoUi()
    {
        _suppressUiEvents = true;
        try
        {
            Topmost = _config.KeepControllerOnTop;
            SyncPresetRadios();

            ThemeUtiRadio.IsChecked = _config.Theme == MaskTheme.UtiSosRiver;
            ThemeLuckyRadio.IsChecked = _config.Theme == MaskTheme.RezaForte;
            ThemeCensuradoRadio.IsChecked = _config.Theme == MaskTheme.CensuradoEv;
            ThemeTantoFazRadio.IsChecked = _config.Theme == MaskTheme.ModoTantoFaz;
            ThemeZenRadio.IsChecked = _config.Theme == MaskTheme.CapaceteZen;
            ThemeImageRadio.IsChecked = _config.Theme == MaskTheme.ImagemGif;

            UpdateAdvancedPanelVisibility();
            UpdateImageDropZoneVisibility();

            DurationSlider.Value = _config.DurationSeconds;
            ZicaDurationSlider.Value = _config.ZicaDurationSeconds;
            ManualDurationCheck.IsChecked = _config.ManualDuration;
            DurationSlider.IsEnabled = !_config.ManualDuration;
            ZicaDurationSlider.IsEnabled = !_config.ManualDuration;

            ExitSqueezeRadio.IsChecked = _config.ExitAnimation == ExitAnimationMode.SqueezeThreeStage;
            ExitFadeRadio.IsChecked = _config.ExitAnimation == ExitAnimationMode.SmoothFade;
            ExitCurtainRadio.IsChecked = _config.ExitAnimation == ExitAnimationMode.Curtain;

            VolumeSlider.Value = Math.Round(_config.AudioVolume * 100.0);
            UpdateAudioUi();
            UpdateDurationLabel();
            UpdateImageCardSubtitle();

            // Drawer fields
            OnlyGameTablesCheck.IsChecked = _config.OnlyGameTableWindows;
            ClickThroughCheck.IsChecked = _config.LockClicksRequireAlt;
            AlwaysOnTopCheck.IsChecked = _config.KeepControllerOnTop;
            WindowTitleFilterBox.Text = _config.WindowTitleFilter;
            OpacitySlider.Value = Math.Round(_config.MaskOpacity * 100.0);
            OpacityLabel.Text = $"Opacidade: {Math.Round(_config.MaskOpacity * 100.0):0}%";

            LuckySymbolCombo.SelectedValue = _config.LuckySymbol;
            RandomSymbolsCheck.IsChecked = _config.RandomSymbols;
            SymbolStyleCombo.SelectedValue = _config.SymbolStyle.ToString();

            PhrasesBox.Text = string.Join(Environment.NewLine, _config.GetActivePhrases());
            PhraseFontBox.Text = _config.PhraseFontFamily;
            PhraseSizeBox.Text = _config.PhraseFontSize.ToString("0", CultureInfo.InvariantCulture);
            PhraseBoldCheck.IsChecked = _config.PhraseFontBold;
            PhraseItalicCheck.IsChecked = _config.PhraseFontItalic;
            PhraseIntervalBox.Text = _config.PhraseRotateSeconds.ToString(CultureInfo.InvariantCulture);

            ShowBorderCheck.IsChecked = _config.ShowBorder;
            BorderStyleCombo.SelectedValue = _config.BorderStyle.ToString();
            BorderWidthBox.Text = _config.BorderWidth.ToString("0", CultureInfo.InvariantCulture);
            BorderGapBox.Text = _config.BorderDashSpacing.ToString("0", CultureInfo.InvariantCulture);

            HkApplyBox.Text = _config.HotkeyApply;
            HkZicaBox.Text = _config.HotkeyZica;
            HkGiantCardBox.Text = _config.HotkeyGiantCard;
            HkComboBox.Text = _config.HotkeyCombo;
            HkHideBox.Text = _config.HotkeyHideUnderCursor;
            HkPeekBox.Text = _config.HotkeyPeek;

            ApplyLanguageText();
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void SyncPresetRadios()
    {
        _suppressUiEvents = true;
        try
        {
            PresetStandardRadio.IsChecked = _config.PresetId == CoveragePresetId.Standard;
            PresetStrongRadio.IsChecked = _config.PresetId == CoveragePresetId.Strong;
            PresetCavalarRadio.IsChecked = _config.PresetId == CoveragePresetId.Cavalar;
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void UpdateAdvancedPanelVisibility()
    {
        bool expanded = _config.AdvancedModeExpanded;
        AdvancedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        bool isEn = _config.Language == AppLanguage.En;
        AdvancedToggleBtn.Content = expanded
            ? (isEn ? "🛠️ Hide Advanced Mode ▴" : "🛠️ Recolher Modo Avançado ▴")
            : (isEn ? "🛠️ Advanced Mode (Size, Timer, Squeeze, Hotkeys…) ▾" : "🛠️ Modo Avançado (Tamanho, Tempo, Squeeze, Atalhos…) ▾");
    }

    private void UpdateImageDropZoneVisibility()
    {
        ImageDropZone.Visibility = _config.Theme == MaskTheme.ImagemGif
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void ApplyLanguageText()
    {
        bool isEn = _config.Language == AppLanguage.En;
        LangToggleBtn.Content = isEn ? "EN" : "PT";
        TarjaText.Text = isEn
            ? "✚ ADULT USE · NO PRESCRIPTION NEEDED · AGAINST 2.27% RIVER (1-OUT)"
            : "✚ USO ADULTO · VENDA SEM RECEITA · CONTRA RIVER DE 2,27% (1 OUT)";
        TaglineText.Text = isEn
            ? "Official Prescription Against the 2.27% River (1-Outer)"
            : "Receituário Oficial Contra o River de 2,27% (1-Outer)";
        TestDoseBtn.Content = isEn
            ? "💊 TAKE 1 TEST DOSE NOW!"
            : "💊 TOMAR 1 DOSE DE TESTE AGORA!";
        QuickHotkeyHint.Text = isEn
            ? $"⚡ {_config.HotkeyApply} Cover Board  ·  {_config.HotkeyZica} Jinx Stamp on %/Outs  ·  Drag/Edges to resize"
            : $"⚡ {_config.HotkeyApply} Tapa Board  ·  {_config.HotkeyZica} Carimbo Zica no %/Outs  ·  Arraste/Bordas ajusta ao vivo";
        ThemesSectionTitle.Text = isEn
            ? "PICK YOUR ANTIDOTE (CLICK & TEST):"
            : "ESCOLHA O ANTÍDOTO (CLICA E TESTA):";
        PresetsSectionTitle.Text = isEn
            ? "ONE-CLICK DOSE SIZE"
            : "TAMANHO DA DOSE EM 1 CLIQUE";
        AtestadoBtn.Content = isEn ? "🩺 Medical Card (Share)" : "🩺 Atestado pro Zap";
        CopyMsgBtn.Content = isEn ? "📋 Copy Text" : "📋 Texto Zap";
        CapileBtn.Content = isEn ? "☕ Tip 1 BB" : "☕ 1 BB";
        ResetStatsBtn.Content = isEn ? "🔄 Reset" : "🔄 Zerar";
        CustomizeBtn.Content = isEn ? "⚙ Customize All…" : "⚙ Personalizar Tudo…";
        ManualDurationCheck.Content = LocalizationService.T(_config.Language, "manual_mode");
        HotkeyLegendText.Text = isEn
            ? $"{_config.HotkeyApply} Board · {_config.HotkeyZica} Jinx · {_config.HotkeyGiantCard} Giant · {_config.HotkeyCombo} Combo · {_config.HotkeyPeek} Peek"
            : $"{_config.HotkeyApply} Board · {_config.HotkeyZica} Zica · {_config.HotkeyGiantCard} Gigante · {_config.HotkeyCombo} Combo · {_config.HotkeyPeek} Espiar";
        QuickHotkeyHint.Text = isEn
            ? $"⚡ {_config.HotkeyApply} Board · {_config.HotkeyZica} Jinx · {_config.HotkeyCombo} Combo · Hold {_config.HotkeyPeek} Peek · Click to close"
            : $"⚡ {_config.HotkeyApply} Board · {_config.HotkeyZica} Zica · {_config.HotkeyCombo} Combo · Segure {_config.HotkeyPeek} Espiar · Clique p/ fechar";
        ClearZicaAnchorsBtn.Content = isEn
            ? $"🧿 Reset Saved Jinx Spots ({_config.ZicaAnchors.Count})"
            : $"🧿 Esquecer Posições Zica Memorizadas ({_config.ZicaAnchors.Count})";
        OnlyGameTablesCheck.Content = isEn
            ? "Only trigger on game table windows (blocks chat, browser, desktop)"
            : "Só disparar em janelas de mesa (ignora chat, navegador, desktop)";
        ClickThroughCheck.Content = isEn
            ? "Lock clicks (Click-Through · hold Alt to drag/resize)"
            : "Travar cliques (Click-Through · só move segurando Alt)";
        AlwaysOnTopCheck.Content = isEn
            ? "Keep controller window always on top"
            : "Manter janela de controle sempre no topo";
        WindowTitleFilterLabel.Text = isEn ? "Window Filter (?):" : "Filtro de Janela (?):";

        // Crisp bilingual hover hints on EVERY key control (instant 120ms styled tooltips!)
        string filterTip = isEn
            ? "Leave blank to use the built-in smart table guard (Table, Blinds, Buy-in, Hold'em, PLO, Rush & Cash, Replayer…).\nOr type custom keywords separated by commas (e.g. Blinds, Table), or * to allow any window."
            : "Deixe vazio para usar o filtro inteligente de mesas (Table, Mesa, Blinds, Buy-in, Hold'em, PLO, Rush & Cash, Replayer…).\nOu digite palavras separadas por vírgula (ex.: Blinds, Table), ou * para liberar qualquer janela.";
        WindowTitleFilterLabel.ToolTip = filterTip;
        WindowTitleFilterBox.ToolTip = filterTip;
        OnlyGameTablesCheck.ToolTip = isEn
            ? "ON by default: Board (Alt+A), River Vault (Alt+S), Combo (Alt+C), and Jinx Stamps (Alt+Z) only fire over real table windows."
            : "Ligado por padrão: Board (Alt+A), Cofre (Alt+S), Combo (Alt+C) e Carimbos Zica (Alt+Z) só disparam sobre janelas de mesa.";
        ClickThroughCheck.ToolTip = isEn
            ? "Clicks pass straight through overlays to the table underneath. Hold Alt while hovering to move or resize."
            : "Cliques atravessam as máscaras direto para a mesa. Segure Alt em cima para mover ou redimensionar.";
        AlwaysOnTopCheck.ToolTip = isEn
            ? "Keeps this control panel floating above other windows."
            : "Mantém esta janela de controle sempre visível acima das demais.";

        TestDoseBtn.ToolTip = isEn
            ? "Opens a live test mask right now so you can preview themes, audio, and exit animation without needing a table."
            : "Abre uma dose de teste na hora para experimentar os temas, sons e animação sem precisar abrir mesa.";
        AtestadoBtn.ToolTip = isEn
            ? "Generates 1 of 10 funny paper ER medical cards (1200×630 PNG) directly to your clipboard — just press Ctrl+V!"
            : "Gera 1 de 10 atestados médicos de UPA em PNG (1200×630) direto no copiar/colar — basta dar Ctrl+V no Zap!";
        CopyMsgBtn.ToolTip = isEn
            ? "Copies 1 of 6 funny rotating anti-tilt status messages ready to paste in chat."
            : "Copia 1 de 6 frases zueiras rotativas prontas para colar no grupo.";
        CapileBtn.ToolTip = isEn
            ? "100% optional 1 BB tip jar — anTILTote is forever free & open-source."
            : "1 BB pro Capilé · Corrente Anti-Badbeat (100% opcional, app sempre grátis).";
        AdjustBtn.ToolTip = isEn
            ? "Opens a paused frame on screen so you can drag/resize freely and memorize the exact board coverage."
            : "Abre uma máscara pausada na tela para arrastar/redimensionar sem pressa e salvar a posição exata.";
        PresetStandardRadio.ToolTip = isEn
            ? "Covers the 5 community cards cleanly (46×22%)."
            : "Cobre exatamente as 5 cartas do board (46×22%).";
        PresetStrongRadio.ToolTip = isEn
            ? "Taller shield (49×44%) that also covers the giant slow-roll river card."
            : "Escudo mais alto (49×44%) que cobre também a carta gigante de revelação lenta.";
        PresetCavalarRadio.ToolTip = isEn
            ? "Maximum table shield (76×58%) while keeping bottom action buttons uncovered."
            : "Blindagem máxima da mesa (76×58%) mantendo os botões de ação livres embaixo.";
        DurationSlider.ToolTip = isEn
            ? "How long the Board animation (Alt+A) stays closed before revealing (2s–25s)."
            : "Tempo que a animação do Board (Alt+A) fica fechada antes de revelar (2s–25s).";
        ZicaDurationSlider.ToolTip = isEn
            ? "Independent duration for Jinx Stamps (Alt+Z) on player % bubbles (2s–25s)."
            : "Duração independente dos Carimbos Zica (Alt+Z) sobre os balões de % (2s–25s).";
        ManualDurationCheck.ToolTip = isEn
            ? "Disables auto-timer: masks stay closed until you click them or press Shift+Q."
            : "Desativa o timer automático: as máscaras ficam fechadas até você clicar nelas ou apertar Shift+Q.";
        ExitSqueezeRadio.ToolTip = isEn
            ? "3-stage cinematic river squeeze (60% → pause → 80% → tremor → 100%)."
            : "Revelação dramática em 3 tempos (60% → pausa → 80% → tremor → 100%).";
        ExitFadeRadio.ToolTip = isEn
            ? "Clean smooth fade-out reveal."
            : "Revelação suave em fade-out.";
        ExitCurtainRadio.ToolTip = isEn
            ? "Fast left-to-right theater curtain sweep."
            : "Cortina deslizando rápido da esquerda para a direita.";
        CustomizeBtn.ToolTip = isEn
            ? "Configure table filter, custom hotkeys, phrases, border style, opacity, and saved spots."
            : "Configura filtro de mesa, atalhos por tecla, frases, borda, opacidade e posições salvas.";
        ClearZicaAnchorsBtn.ToolTip = isEn
            ? "Resets all per-seat custom Jinx Stamp sizes and positions back to calibrated defaults."
            : "Volta o tamanho e a posição de todos os 8 assentos do Carimbo Zica para a calibração padrão.";
        HkApplyBox.ToolTip = isEn
            ? "Click and press your combo (e.g. Alt+A) — covers the board with 0ms gap on repeat."
            : "Clique e aperte a tecla (ex.: Alt+A) — cobre o board com troca sem gap ao repetir.";
        HkZicaBox.ToolTip = isEn
            ? "Click and press your combo (e.g. Alt+Z) — slams crooked ±15° Jinx Stamps inside player seat zones."
            : "Clique e aperte a tecla (ex.: Alt+Z) — carimba selos ±15° nas zonas dos jogadores.";
        HkGiantCardBox.ToolTip = isEn
            ? "Click and press your combo (e.g. Alt+S) — drops the spinning River Vault over the giant slow-roll card."
            : "Clique e aperte a tecla (ex.: Alt+S) — desce o Cofre do River sobre a carta gigante.";
        HkComboBox.ToolTip = isEn
            ? "Click and press your combo (e.g. Alt+C) — Board + Jinx Stamps + delayed River Vault in the final third!"
            : "Clique e aperte a tecla (ex.: Alt+C) — Board + Carimbos Zica + Cofre do River no terço final!";
        HkHideBox.ToolTip = isEn
            ? "Click and press your combo (e.g. Shift+Q) — sweeps away stamps or closes the mask under cursor."
            : "Clique e aperte a tecla (ex.: Shift+Q) — limpa carimbos ou fecha a máscara sob o cursor.";
        HkPeekBox.ToolTip = isEn
            ? "Click and press your key (e.g. F9) — hold to turn masks 95% crystal-clear glass and pause timer."
            : "Clique e aperte a tecla (ex.: F9) — segure para deixar as máscaras 95% transparentes e pausar o timer.";
        ThemeUtiRadio.ToolTip = isEn
            ? "60fps ICU ECG monitor (82→215 BPM) + heartbeat beeps + flatline + CLEAR! flash."
            : "Monitor ECG de UTI 60fps (82→215 BPM) + bipes + linha reta + flash ⚡ AFASTA!";
        ThemeLuckyRadio.ToolTip = isEn
            ? "60fps 5-reel lucky charm raffle spinning and locking one by one."
            : "Roleta Raffle Spin 60fps com 5 rolos travando os 9 símbolos da sorte.";
        ThemeCensuradoRadio.ToolTip = isEn
            ? "Animated diagonal hazard tape blocking the 1-outer zone."
            : "Fita policial diagonal animada bloqueando a área de 1-outer (2,27%).";
        ThemeTantoFazRadio.ToolTip = isEn
            ? "Rotating anti-tilt comedy quotes (100% editable in Customize All)."
            : "Frases anti-tilt hilárias rotativas (100% editáveis em Personalizar Tudo).";
        ThemeZenRadio.ToolTip = isEn
            ? "Minimalist matte obsidian shield with a 2px neon countdown bar."
            : "Preto fosco minimalista (ou cor sólida) com barra timer neon de 2px.";
        ThemeImageRadio.ToolTip = isEn
            ? "Use any local PNG, JPG, or animated GIF in 60fps (100% offline)."
            : "Use qualquer PNG, JPG ou GIF animado do seu PC em 60fps (100% offline).";

        UpdateAdjustButtonState(_overlayManager.IsAdjustModeActive);
        UpdateAdvancedPanelVisibility();
        RefreshStatsFooter();
    }

    private void RefreshStatsFooter()
    {
        _stats.EnsureCurrentDate();
        bool isEn = _config.Language == AppLanguage.En;
        StatsFooterText.Text = isEn
            ? $"💊 {_stats.DosesToday} dose(s) · Peak {_stats.PeakBpmToday} BPM"
            : $"💊 {_stats.DosesToday} dose(s) hoje · Pico {_stats.PeakBpmToday} BPM";

        WinReactionBtn.Content = $"👑 {_stats.WinsToday}";
        BadBeatReactionBtn.Content = $"💀 {_stats.BadBeatsBlockedToday}";
    }

    private void UpdateDurationLabel()
    {
        bool isEn = _config.Language == AppLanguage.En;
        CultureInfo ci = isEn ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pt-BR");
        if (_config.ManualDuration)
        {
            DurationLabel.Text = isEn ? "⏱ Board Timer (Alt+A): ∞ Manual" : "⏱ Timer do Board (Alt+A): ∞ Manual";
            ZicaDurationLabel.Text = isEn ? "🧿 Jinx Stamp Timer (Alt+Z): ∞ Manual" : "🧿 Timer do Carimbo Zica (Alt+Z): ∞ Manual";
        }
        else
        {
            string val = _config.DurationSeconds.ToString("0.0", ci);
            string zVal = _config.ZicaDurationSeconds.ToString("0.0", ci);
            DurationLabel.Text = isEn ? $"⏱ Board Timer ({_config.HotkeyApply}): {val}s" : $"⏱ Timer do Board ({_config.HotkeyApply}): {val}s";
            ZicaDurationLabel.Text = isEn ? $"🧿 Jinx Stamp Timer ({_config.HotkeyZica}): {zVal}s" : $"🧿 Timer do Carimbo Zica ({_config.HotkeyZica}): {zVal}s";
        }
    }

    private void UpdateAudioUi()
    {
        string icon = _config.AudioMuted ? "🔇" : "🔊";
        QuickMuteBtn.Content = icon;
        MuteBtn.Content = icon;
    }

    private void UpdateAdjustButtonState(bool active)
    {
        AdjustBtn.Content = active
            ? LocalizationService.T(_config.Language, "btn_adjust_done")
            : LocalizationService.T(_config.Language, "btn_adjust");
    }

    private void UpdateImageCardSubtitle()
    {
        bool isEn = _config.Language == AppLanguage.En;
        if (!string.IsNullOrWhiteSpace(_config.LocalImagePath) && File.Exists(_config.LocalImagePath))
        {
            string name = Path.GetFileName(_config.LocalImagePath);
            ImageCardSub.Text = name;
            ImageDropTitle.Text = isEn ? $"✅ Loaded: {name}" : $"✅ Carregada: {name}";
            ImageDropSub.Text = isEn
                ? "Drop another file anytime or click Choose to replace."
                : "Arraste outro arquivo quando quiser ou clique em Escolher para trocar.";
            SelectedImagePathLabel.Text = $"Arquivo: {name}";
        }
        else
        {
            ImageCardSub.Text = isEn ? "Click or drop file" : "Clique ou solte arquivo";
            ImageDropTitle.Text = isEn
                ? "📥 Drop a PNG / JPG / GIF here before taking a dose"
                : "📥 Arraste seu PNG / JPG / GIF aqui antes de rodar";
            ImageDropSub.Text = isEn
                ? "Works with any local image or animated GIF (100% offline)."
                : "Funciona com qualquer foto ou GIF animado do seu PC (100% offline).";
            SelectedImagePathLabel.Text = isEn ? "No local image selected" : "Nenhuma imagem local selecionada";
        }
    }

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        ToastBanner.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void RestoreSavedControllerPosition()
    {
        if (!_config.ControllerLeft.HasValue || !_config.ControllerTop.HasValue)
        {
            return;
        }

        double l = _config.ControllerLeft.Value;
        double t = _config.ControllerTop.Value;
        double vLeft = SystemParameters.VirtualScreenLeft;
        double vTop = SystemParameters.VirtualScreenTop;
        double vRight = vLeft + SystemParameters.VirtualScreenWidth;
        double vBottom = vTop + SystemParameters.VirtualScreenHeight;

        // Ensure at least the header stays comfortably visible if user disconnected a secondary monitor
        if (l >= vLeft - 80 && l <= vRight - 140 && t >= vTop - 20 && t <= vBottom - 100)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = l;
            Top = t;
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
            _config.ControllerLeft = Math.Round(Left, 1);
            _config.ControllerTop = Math.Round(Top, 1);
            _store.SaveConfig(_config);
        }
    }

    private void TestDose_Click(object sender, RoutedEventArgs e)
    {
        if (_config.Theme == MaskTheme.ImagemGif && (string.IsNullOrWhiteSpace(_config.LocalImagePath) || !File.Exists(_config.LocalImagePath)))
        {
            ShowToast(_config.Language == AppLanguage.En
                ? "📂 Pick a local PNG / JPG / GIF first (or drag it here)!"
                : "📂 Escolha primeiro uma foto ou GIF local (ou arraste aqui)!");
            BrowseLocalImage_Click(sender, e);
            if (string.IsNullOrWhiteSpace(_config.LocalImagePath) || !File.Exists(_config.LocalImagePath))
            {
                return;
            }
        }
        _overlayManager.RunInstantDemo(this);
    }

    private void AdjustOnScreen_Click(object sender, RoutedEventArgs e)
    {
        _overlayManager.ToggleAdjustMode();
    }

    private void ToggleAdvancedMode_Click(object sender, RoutedEventArgs e)
    {
        _config.AdvancedModeExpanded = !_config.AdvancedModeExpanded;
        _store.SaveConfig(_config);
        UpdateAdvancedPanelVisibility();
    }

    private void ToggleDrawer_Click(object sender, RoutedEventArgs e)
    {
        bool opening = CustomizeDrawerOverlay.Visibility != Visibility.Visible;
        if (opening)
        {
            LoadConfigIntoUi();
            CustomizeDrawerOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            CustomizeDrawerOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private void DrawerBackdrop_Click(object sender, MouseButtonEventArgs e)
    {
        CustomizeDrawerOverlay.Visibility = Visibility.Collapsed;
    }

    private void LangToggle_Click(object sender, RoutedEventArgs e)
    {
        _config.Language = _config.Language == AppLanguage.PtBr ? AppLanguage.En : AppLanguage.PtBr;
        _store.SaveConfig(_config);
        ApplyLanguageText();
        UpdateDurationLabel();
        UpdateAudioUi();
        UpdateImageCardSubtitle();
        _overlayManager.RefreshOpenOverlays();
    }

    private void PresetRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || _config is null || sender is not RadioButton rb || rb.Tag is not string tag) return;
        if (Enum.TryParse(tag, out CoveragePresetId id))
        {
            CoveragePreset? preset = CoveragePresets.FindById(id);
            if (preset is not null)
            {
                _config.ApplyZone(preset.Zone, preset.Id);
                _store.SaveConfig(_config);
                ShowToast(_config.Language == AppLanguage.En
                    ? $"✅ Preset applied: {preset.TitleEn}"
                    : $"✅ Dosagem selecionada: {preset.TitlePt}");
            }
        }
    }

    private void ThemeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || _config is null || sender is not RadioButton rb || rb.Tag is not string tag) return;
        if (Enum.TryParse(tag, out MaskTheme theme))
        {
            _config.Theme = theme;
            _store.SaveConfig(_config);
            UpdateImageDropZoneVisibility();
            _overlayManager.RefreshOpenOverlays();
        }
    }

    private void ThemeImageRadio_Click(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || _config is null) return;
        // If user clicks Foto/GIF and has no image chosen yet, open picker immediately for zero friction!
        if (string.IsNullOrWhiteSpace(_config.LocalImagePath) || !File.Exists(_config.LocalImagePath))
        {
            BrowseLocalImage_Click(sender, e);
        }
    }

    private void DurationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || _config is null || DurationLabel is null) return;
        _config.DurationSeconds = Math.Round(DurationSlider.Value, 1);
        UpdateDurationLabel();
        _store.SaveConfig(_config);
    }

    private void ZicaDurationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || _config is null || ZicaDurationLabel is null) return;
        _config.ZicaDurationSeconds = Math.Round(ZicaDurationSlider.Value, 1);
        UpdateDurationLabel();
        _store.SaveConfig(_config);
    }

    private void ManualDuration_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || _config is null || DurationSlider is null || ZicaDurationSlider is null) return;
        _config.ManualDuration = ManualDurationCheck.IsChecked == true;
        DurationSlider.IsEnabled = !_config.ManualDuration;
        ZicaDurationSlider.IsEnabled = !_config.ManualDuration;
        UpdateDurationLabel();
        _store.SaveConfig(_config);
    }

    private void ExitMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || _config is null || sender is not RadioButton rb || rb.Tag is not string tag) return;
        if (Enum.TryParse(tag, out ExitAnimationMode mode))
        {
            _config.ExitAnimation = mode;
            _store.SaveConfig(_config);
        }
    }

    private void MuteToggle_Click(object sender, RoutedEventArgs e)
    {
        _config.AudioMuted = !_config.AudioMuted;
        _sound.IsMuted = _config.AudioMuted;
        UpdateAudioUi();
        _store.SaveConfig(_config);
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || _config is null || _sound is null) return;
        _config.AudioVolume = Math.Clamp(VolumeSlider.Value / 100.0, 0.0, 1.0);
        _sound.Volume = _config.AudioVolume;
        _store.SaveConfig(_config);
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || OpacityLabel is null) return;
        OpacityLabel.Text = $"Opacidade: {Math.Round(OpacitySlider.Value):0}%";
    }

    private void RecordWin_Click(object sender, RoutedEventArgs e) => RecordWin();
    private void RecordBadBeat_Click(object sender, RoutedEventArgs e) => RecordBadBeat();

    private void RecordWin()
    {
        _stats.RecordWin();
        _store.SaveStats(_stats);
        _sound.Play(SoundCue.ReactionWinFanfare);
        RefreshStatsFooter();
        ShowToast(_config.Language == AppLanguage.En
            ? "👑 Shipped it! Victory logged to your Medical Card."
            : "👑 Cravei! Vitória anotada no seu Atestado.");
    }

    private void RecordBadBeat()
    {
        _stats.RecordBadBeat();
        _store.SaveStats(_stats);
        _sound.Play(SoundCue.ReactionBadBeatWomp);
        RefreshStatsFooter();
        ShowToast(_config.Language == AppLanguage.En
            ? "💀 2.27% river logged — tilt neutralized!"
            : "💀 River de 2,27% anotado — tilt neutralizado!");
    }

    private void ResetStats_Click(object sender, RoutedEventArgs e)
    {
        bool shiftHeld = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
        if (shiftHeld)
        {
            _stats.ResetAll();
            _store.SaveStats(_stats);
            RefreshStatsFooter();
            ShowToast(_config.Language == AppLanguage.En
                ? "🗑️ Today + all-time stats reset to zero!"
                : "🗑️ Placar de hoje + histórico total zerados!");
        }
        else
        {
            _stats.ResetToday();
            _store.SaveStats(_stats);
            RefreshStatsFooter();
            ShowToast(_config.Language == AppLanguage.En
                ? "🔄 Today's doses, BPM & score reset! (Shift+Click resets all-time)"
                : "🔄 Doses, BPM e placar de hoje zerados! (Shift+Clique zera tudo)");
        }
    }

    private void ClearZicaAnchors_Click(object sender, RoutedEventArgs e)
    {
        _overlayManager.ClearZicaAnchors();
        ApplyLanguageText();
        ShowToast(_config.Language == AppLanguage.En
            ? "🧿 Saved Jinx stamp spots cleared!"
            : "🧿 Posições memorizadas do Carimbo Zica limpas!");
    }

    private void ResetAllStats_Click(object sender, RoutedEventArgs e)
    {
        _stats.ResetAll();
        _store.SaveStats(_stats);
        RefreshStatsFooter();
        ShowToast(_config.Language == AppLanguage.En
            ? "🗑️ All-time history completely reset!"
            : "🗑️ Histórico completo zerado com sucesso!");
    }

    private void CopyAtestado_Click(object sender, RoutedEventArgs e) => CopyAtestadoCard();

    private void CopyAtestadoCard()
    {
        string outDir = _store.ResolveWritableAtestadosDirectory();
        (_, string? savedPath) = AtestadoCardRenderer.RenderCopyAndSave(_stats, _config.Language, outDir, copyToClipboard: true);
        _sound.Play(SoundCue.RevealCurtainDing);
        string msg = LocalizationService.T(_config.Language, "toast_atestado_copied");
        if (!string.IsNullOrEmpty(savedPath))
        {
            msg += $" ({Path.GetFileName(savedPath)})";
        }
        ShowToast(msg);
    }

    private void CopyGroupMessage_Click(object sender, RoutedEventArgs e)
    {
        string msg = LocalizationService.BuildGroupShareMessage(_config.Language, _stats);
        try
        {
            Clipboard.SetText(msg);
            ShowToast(LocalizationService.T(_config.Language, "toast_msg_copied"));
        }
        catch
        {
            ShowToast("⚠️ Área de transferência ocupada. Tente novamente.");
        }
    }

    private void OpenCapile_Click(object sender, RoutedEventArgs e)
    {
        DonateWalletsConfig wallets = _store.LoadDonateWallets();
        CapileModalWindow modal = new(wallets, _config.Language) { Owner = this };
        modal.ShowDialog();
    }

    private void PickPhraseColor_Click(object sender, RoutedEventArgs e)
    {
        string? hex = PickColorHex(_config.PhraseFontColor);
        if (hex is not null) _config.PhraseFontColor = hex;
    }

    private void PickZenColor_Click(object sender, RoutedEventArgs e)
    {
        string? hex = PickColorHex(_config.ZenBackgroundColor);
        if (hex is not null)
        {
            _config.ZenBackgroundColor = hex;
            _overlayManager.RefreshOpenOverlays();
        }
    }

    private void PickBorderColor_Click(object sender, RoutedEventArgs e)
    {
        string? hex = PickColorHex(_config.BorderColor);
        if (hex is not null) _config.BorderColor = hex;
    }

    private void BrowseLocalImage_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dlg = new()
        {
            Title = _config.Language == AppLanguage.En ? "Choose a local image or GIF" : "Escolher foto ou GIF local",
            Filter = "Imagens e GIFs (*.gif;*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.gif;*.png;*.jpg;*.jpeg;*.webp;*.bmp|Todos (*.*)|*.*"
        };

        if (dlg.ShowDialog(this) == true && File.Exists(dlg.FileName))
        {
            ApplyDroppedOrPickedImage(dlg.FileName);
        }
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (TryExtractSupportedImagePath(e.Data, out _))
        {
            e.Effects = DragDropEffects.Copy;
            ImageDropZone.Visibility = Visibility.Visible;
            e.Handled = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
    }

    private void Window_PreviewDrop(object sender, DragEventArgs e)
    {
        if (TryExtractSupportedImagePath(e.Data, out string? path) && path is not null)
        {
            ApplyDroppedOrPickedImage(path);
            e.Handled = true;
        }
    }

    private static bool TryExtractSupportedImagePath(IDataObject data, out string? path)
    {
        path = null;
        if (!data.GetDataPresent(DataFormats.FileDrop)) return false;
        if (data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return false;

        foreach (string f in files)
        {
            string ext = Path.GetExtension(f).ToLowerInvariant();
            if (ext is ".gif" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp")
            {
                path = f;
                return true;
            }
        }
        return false;
    }

    private void ApplyDroppedOrPickedImage(string path)
    {
        _config.LocalImagePath = path;
        _config.Theme = MaskTheme.ImagemGif;
        _store.SaveConfig(_config);
        _suppressUiEvents = true;
        ThemeImageRadio.IsChecked = true;
        _suppressUiEvents = false;
        UpdateImageDropZoneVisibility();
        UpdateImageCardSubtitle();
        _overlayManager.RefreshOpenOverlays();
        ShowToast(_config.Language == AppLanguage.En
            ? $"🖼️ Ready! Loaded {Path.GetFileName(path)} — click Take 1 Test Dose!"
            : $"🖼️ Pronto! Carregada: {Path.GetFileName(path)} — agora clique em Testar 1 Dose!");
    }

    private void HotkeyBox_GotFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox tb) return;
        _recordingPreviousValue = tb.Text;
        // Pause global Win32 hotkeys while recording so pressing Alt+A / F9 doesn't fire overlays mid-capture!
        _hotkeys.UnregisterAll();
        tb.Tag = "recording";
        tb.Text = _config.Language == AppLanguage.En
            ? "⌨ Press keys… (Esc cancels)"
            : "⌨ Pressione o atalho… (Esc cancela)";
        tb.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 150, 105));
    }

    private void HotkeyBox_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox tb) return;
        if (Equals(tb.Tag, "recording") && !string.IsNullOrWhiteSpace(_recordingPreviousValue))
        {
            tb.Text = _recordingPreviousValue;
        }
        tb.Tag = null;
        tb.ClearValue(Border.BorderBrushProperty);
        _recordingPreviousValue = null;
        RegisterHotkeysAndReport();
    }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox tb) return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Escape cancels recording cleanly and restores previous binding
        if (key == Key.Escape)
        {
            if (!string.IsNullOrWhiteSpace(_recordingPreviousValue))
            {
                tb.Text = _recordingPreviousValue;
            }
            tb.Tag = null;
            Keyboard.ClearFocus();
            return;
        }

        // Ignore bare modifier presses until the main key is pressed
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.DeadCharProcessed)
        {
            return;
        }

        string? keyToken = MapWpfKeyToHotkeyToken(key);
        if (keyToken is null) return;

        ModifierKeys mods = Keyboard.Modifiers;
        List<string> parts = [];
        if ((mods & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((mods & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((mods & ModifierKeys.Shift) != 0) parts.Add("Shift");
        parts.Add(keyToken);

        string candidate = string.Join("+", parts);
        if (HotkeyParser.TryParse(candidate, out ParsedHotkey parsed))
        {
            tb.Text = parsed.NormalizedDisplay;
            tb.Tag = null;
            _recordingPreviousValue = parsed.NormalizedDisplay;
            Keyboard.ClearFocus();
        }
    }

    private static string? MapWpfKeyToHotkeyToken(Key key)
    {
        if (key is >= Key.A and <= Key.Z) return key.ToString();
        if (key is >= Key.D0 and <= Key.D9) return ((char)('0' + (key - Key.D0))).ToString();
        if (key is >= Key.F1 and <= Key.F12) return key.ToString();
        return key switch
        {
            Key.Space => "Space",
            Key.Tab => "Tab",
            Key.Enter => "Enter",
            Key.Insert => "Insert",
            Key.Delete => "Delete",
            Key.Home => "Home",
            Key.End => "End",
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            Key.Pause => "Pause",
            Key.OemPlus => "=",
            Key.OemMinus => "-",
            Key.Oem3 => "`",
            Key.OemOpenBrackets => "[",
            Key.OemCloseBrackets => "]",
            _ => null
        };
    }

    private void SaveDrawer_Click(object sender, RoutedEventArgs e)
    {
        _config.OnlyGameTableWindows = OnlyGameTablesCheck.IsChecked == true;
        _config.LockClicksRequireAlt = ClickThroughCheck.IsChecked == true;
        _config.KeepControllerOnTop = AlwaysOnTopCheck.IsChecked == true;
        _config.WindowTitleFilter = WindowTitleFilterBox.Text.Trim();
        Topmost = _config.KeepControllerOnTop;
        _config.MaskOpacity = Math.Clamp(OpacitySlider.Value / 100.0, 0.35, 1.0);

        if (LuckySymbolCombo.SelectedValue is string sym)
        {
            _config.LuckySymbol = LuckySymbolsCatalog.NormalizeGlyph(sym);
        }
        _config.RandomSymbols = RandomSymbolsCheck.IsChecked == true;
        if (SymbolStyleCombo.SelectedValue is string st && Enum.TryParse(st, out SymbolStyle symStyle))
        {
            _config.SymbolStyle = symStyle;
        }

        List<string> lines = PhrasesBox.Text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        if (lines.Count > 0)
        {
            if (_config.Language == AppLanguage.En) _config.PhrasesEn = lines;
            else _config.PhrasesPt = lines;
        }

        if (!string.IsNullOrWhiteSpace(PhraseFontBox.Text)) _config.PhraseFontFamily = PhraseFontBox.Text.Trim();
        if (double.TryParse(PhraseSizeBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double fs)) _config.PhraseFontSize = fs;
        _config.PhraseFontBold = PhraseBoldCheck.IsChecked == true;
        _config.PhraseFontItalic = PhraseItalicCheck.IsChecked == true;
        if (int.TryParse(PhraseIntervalBox.Text, out int interval)) _config.PhraseRotateSeconds = interval;

        _config.ShowBorder = ShowBorderCheck.IsChecked == true;
        if (BorderStyleCombo.SelectedValue is string bs && Enum.TryParse(bs, out BorderStyleMode borderMode))
        {
            _config.BorderStyle = borderMode;
        }
        if (double.TryParse(BorderWidthBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double bw)) _config.BorderWidth = bw;
        if (double.TryParse(BorderGapBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double bg)) _config.BorderDashSpacing = bg;

        _config.HotkeyApply = HkApplyBox.Text.Trim();
        _config.HotkeyZica = HkZicaBox.Text.Trim();
        _config.HotkeyGiantCard = HkGiantCardBox.Text.Trim();
        _config.HotkeyCombo = HkComboBox.Text.Trim();
        _config.HotkeyHideUnderCursor = HkHideBox.Text.Trim();
        _config.HotkeyPeek = HkPeekBox.Text.Trim();

        _config.Sanitize();
        _store.SaveConfig(_config);
        RegisterHotkeysAndReport();
        ApplyLanguageText();
        _overlayManager.RefreshOpenOverlays();
        CustomizeDrawerOverlay.Visibility = Visibility.Collapsed;
        ShowToast("✅ Personalização salva e aplicada!");
    }

    private static string? PickColorHex(string currentHex)
    {
        using Forms.ColorDialog dlg = new() { FullOpen = true };
        try
        {
            dlg.Color = Drawing.ColorTranslator.FromHtml(currentHex);
        }
        catch
        {
            dlg.Color = Drawing.Color.FromArgb(5, 150, 105);
        }

        return dlg.ShowDialog() == Forms.DialogResult.OK
            ? $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}"
            : null;
    }

    private void MinimizeToTray_Click(object sender, RoutedEventArgs e) => MinimizeToTray();

    private void MinimizeToTray()
    {
        Hide();
        if (!_trayHintShown)
        {
            _trayHintShown = true;
            _tray.ShowBalloon(
                "anTILTote na bandeja",
                $"Continua ativo perto do relógio! Use {_config.HotkeyApply} ou clique no ícone (botão direito → Sair para encerrar).");
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = _config.KeepControllerOnTop;
    }

    private void CloseApp_Click(object sender, RoutedEventArgs e) => ExitApplication();

    public void DisposeServicesForTest()
    {
        _isExiting = true;
        _toastTimer.Stop();
        _hotkeys.Dispose();
        _overlayManager.Dispose();
        _tray.Dispose();
    }

    private void ExitApplication()
    {
        if (_isExiting) return;
        _isExiting = true;
        try
        {
            _toastTimer.Stop();
            _hotkeys.Dispose();
            _overlayManager.Dispose();
            _tray.Dispose();
            _sound.Dispose();
        }
        catch
        {
            // Ensure shutdown always completes
        }

        Application.Current?.Shutdown(0);
        // Guarantee zero ghost background process in Windows Task Manager
        Environment.Exit(0);
    }

    private sealed record ComboItem(string Value, string Label);
}
