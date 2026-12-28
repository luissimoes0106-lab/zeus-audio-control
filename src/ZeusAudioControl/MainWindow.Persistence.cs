using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NAudio.CoreAudioApi;

namespace ZeusAudioControl;

// Passo 4 (Persistência): estado completo em session.json e restauração
// na abertura. Regras (lógica pura em Persistence.cs):
// - rota que estava ativa volta sozinha somente com a mesma combinação de
//   endpoints já confirmada pelo usuário, endpoints presentes e
//   RouteSafety aprovando; qualquer dúvida vira "pronta, falta confirmar"
//   na home, com um clique — confirmação nunca é fingida nem reaproveitada
//   para combinação diferente;
// - cabo x wireless: USB presente = cabeado (wireless fica mudo cabeado),
//   só wireless = sem cabo; troca durante o uso reinicia a rota de
//   microfone no endpoint válido do mesmo headset, mesma saída;
// - autosave com debounce de qualquer ajuste (modo/opção, rota,
//   dispositivos, voz/EQ via PersistIfChanged), flush ao fechar;
// - alerta de microfone mudo sem spam, sem desligar nada sozinho.
public partial class MainWindow
{
    private SavedSessionState _session = SavedSessionState.Empty;
    private bool _persistenceReady;
    private bool _restoringSession;
    private bool _applyingTransport;
    private DateTimeOffset? _lastSavedAt;
    private readonly Persistence.AutosaveScheduler _autosave =
        new(TimeSpan.FromMilliseconds(700));
    private readonly HashSet<RouteKind> _userStoppedRoutes = [];
    private readonly HashSet<RouteKind> _restartingRoutes = [];
    private readonly Dictionary<RouteKind, RouteRestoreDecision> _pendingRoutes = new();
    private readonly Persistence.MicSilenceMonitor _micSilence = new(TimeSpan.FromSeconds(20));
    private DateTimeOffset _micRouteStartedAt = DateTimeOffset.MinValue;
    private bool _micSilenceAlert;
    private string _transportNote = "";
    private TextBlock? _homePersistStatus;
    private Button? _homeConfirmRouteButton;

    private string SessionPath => Path.Combine(
        Path.GetDirectoryName(_settingsPath)!, Persistence.SessionFileName);

    private void BuildPersistenceStatus(StackPanel panel)
    {
        _homePersistStatus = new TextBlock
        {
            Foreground = (Brush)FindResource("Secondary"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        };
        panel.Children.Add(_homePersistStatus);
        _homeConfirmRouteButton = new Button
        {
            Content = L("Confirmar endpoints e iniciar rota", "Confirm endpoints and start route"),
            Style = (Style)FindResource("SecondaryButton"),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 6, 0, 0),
            Visibility = Visibility.Collapsed
        };
        System.Windows.Automation.AutomationProperties.SetName(_homeConfirmRouteButton,
            L("Confirmar endpoints e iniciar rota", "Confirm endpoints and start route"));
        _homeConfirmRouteButton.Click += (_, _) => ConfirmPendingRoute();
        panel.Children.Add(_homeConfirmRouteButton);
    }

    // ---- Carga / captura / salvamento ----

    private void LoadPersistedSession()
    {
        try
        {
            if (File.Exists(SessionPath))
            {
                var loaded = ProfileFile.Read<SavedSessionState>(SessionPath);
                if (loaded.Version == SavedSessionState.CurrentVersion)
                    _session = loaded with
                    {
                        Routes = loaded.Routes ?? [],
                        JogarOption = Enum.IsDefined(typeof(JogarOption), loaded.JogarOption)
                            ? loaded.JogarOption
                            : (int)JogarOption.Equilibrado
                    };
            }
        }
        catch (Exception error) { Footer.Text = error.Message; }
        // Dispositivos preferidos da sessão como base; devices.json (legado)
        // pode sobrescrever em RestoreSelection com o mesmo valor.
        _preferredInput ??= _session.PreferredInput?.Id;
        _preferredOutput ??= _session.PreferredOutput?.Id;
    }

    private EndpointIdentity? IdentityOf(MMDevice? device) => device is null
        ? null
        : new EndpointIdentity(device.ID, device.FriendlyName, ContainerId(device)?.ToString());

    private EndpointIdentity? IdentityOfId(string? id, ComboBox box)
    {
        if (id is null) return null;
        var choice = box.Items.OfType<DeviceChoice>()
            .FirstOrDefault(item => string.Equals(item.Device.ID, id, StringComparison.OrdinalIgnoreCase));
        return choice is not null ? IdentityOf(choice.Device) : new EndpointIdentity(id, id);
    }

    private SavedSessionState CaptureSessionState()
    {
        var routes = new List<SavedRouteState>();
        foreach (var kind in new[] { RouteKind.Playback, RouteKind.Microphone, RouteKind.Headphones })
        {
            var saved = _session.Route(kind);
            if (_routes.TryGetValue(kind, out var active))
            {
                var input = IdentityOfId(active.Endpoints.Input, RouteInput) ??
                            new EndpointIdentity(active.Endpoints.Input, active.Endpoints.Input,
                                active.Endpoints.InputDevice?.ToString());
                var output = IdentityOfId(active.Endpoints.Output, RouteOutput) ??
                             new EndpointIdentity(active.Endpoints.Output, active.Endpoints.Output,
                                 active.Endpoints.OutputDevice?.ToString());
                routes.Add(new SavedRouteState(kind, input, output,
                    WasActive: !_userStoppedRoutes.Contains(kind),
                    ConfirmedFingerprint: Persistence.RouteFingerprint(kind, input.Id, output.Id),
                    LowLatency: active.Audio.OutputBufferMilliseconds == 25,
                    Compressor: active.Compressor,
                    SmartVolume: active.SmartVolume,
                    MonitorOriginal: kind == RouteKind.Headphones && MonitorOriginal.IsChecked == true,
                    Spatial: active.Spatial));
                continue;
            }
            if (kind == SelectedRouteKind && Selected(RouteInput) is { } uiInput &&
                Selected(RouteOutput) is { } uiOutput)
            {
                var input = IdentityOf(uiInput);
                var output = IdentityOf(uiOutput);
                var fingerprint = Persistence.RouteFingerprint(kind, input!.Id, output!.Id);
                var confirmed = RouteConfirm.IsChecked == true
                    ? fingerprint
                    : saved is not null && string.Equals(saved.ConfirmedFingerprint, fingerprint, StringComparison.Ordinal)
                        ? saved.ConfirmedFingerprint
                        : null;
                routes.Add(new SavedRouteState(kind, input, output,
                    // Intenção de estar ativa sobrevive a endpoint sumido,
                    // erro e fechamento do app; só o Parar do usuário desliga.
                    WasActive: saved?.WasActive == true && !_userStoppedRoutes.Contains(kind),
                    ConfirmedFingerprint: confirmed,
                    LowLatency: RouteLowLatency.IsChecked == true,
                    Compressor: RouteCompressor.IsChecked == true,
                    SmartVolume: RouteNormalizer.IsChecked == true,
                    MonitorOriginal: MonitorOriginal.IsChecked == true,
                    Spatial: RouteSpatial.IsChecked == true));
                continue;
            }
            if (saved is not null)
                routes.Add(saved with { WasActive = saved.WasActive && !_userStoppedRoutes.Contains(kind) });
        }
        return new SavedSessionState(
            SavedSessionState.CurrentVersion,
            HomeModes.Definition(_homeMode)?.Id,
            (int)_jogarOption,
            SelectedRouteKind,
            routes.ToArray(),
            IdentityOf(_input) ?? _session.PreferredInput,
            IdentityOf(_output) ?? _session.PreferredOutput,
            DateTimeOffset.UtcNow);
    }

    private void MarkSessionDirty()
    {
        if (_restoringSession) return;
        _autosave.MarkDirty(DateTimeOffset.UtcNow);
    }

    private void SaveSession()
    {
        try
        {
            var captured = CaptureSessionState();
            ProfileFile.Write(SessionPath, captured);
            _session = captured;
            _lastSavedAt = captured.SavedAtUtc;
            _autosave.Saved();
            UpdatePersistenceStatus();
        }
        catch (Exception error) { Footer.Text = error.Message; }
    }

    // Chamado a cada tick do PollAudio (150 ms): debounce do autosave e
    // vigilância do microfone mudo.
    private void PollPersistence()
    {
        if (_closing) return;
        if (_autosave.ShouldSave(DateTimeOffset.UtcNow))
        {
            PersistIfChanged();
            SaveSession();
        }
        var micRoute = _routes.GetValueOrDefault(RouteKind.Microphone);
        var fired = _micSilence.ObserveLastSignal(
            micRoute?.Running == true,
            micRoute?.Audio.Before?.LastSignalUtc,
            _micRouteStartedAt,
            DateTimeOffset.UtcNow);
        if (fired)
            Footer.Text = L("Microfone sem sinal — confere cabo/mute do headset.",
                "Microphone has no signal — check the headset cable/mute.");
        if (_micSilence.AlertVisible != _micSilenceAlert)
        {
            _micSilenceAlert = _micSilence.AlertVisible;
            UpdatePersistenceStatus();
        }
    }

    // ---- Restauração na abertura ----

    private void RestorePersistedSession()
    {
        _restoringSession = true;
        try
        {
            _jogarOption = (JogarOption)_session.JogarOption;
            var mode = HomeModes.Definition(_session.HomeModeId)?.Mode ?? HomeMode.None;
            _homeMode = mode;
            RefreshHomeLibrary();
            _homeModeEq = mode == HomeMode.Jogar
                ? ResolvedJogar().Eq.ToArray()
                : HomeModes.EqGains(mode)?.ToArray();

            RouteMode.SelectedIndex = (int)_session.SelectedRouteKind;
            foreach (var saved in _session.Routes)
                RestoreSavedRoute(saved);

            // Modo que precisa de rota mas sem rota salva: prepara como no
            // Passo 2 (pré-seleciona e pede confirmação em Rotas).
            if (mode != HomeMode.None &&
                HomeModes.Definition(mode)?.NeedsMicrophoneRoute == true &&
                _session.Route(RouteKind.Microphone) is null &&
                _routes.GetValueOrDefault(RouteKind.Microphone) is null)
                _homeModeNote = PrepareMicrophoneRoute();
        }
        catch (Exception error) { Footer.Text = error.Message; }
        finally { _restoringSession = false; }
        _persistenceReady = true;
        ApplyHeadsetTransport();
        RefreshVoiceRoutes();
        UpdatePlaybackEq();
        UpdateDashboard();
    }

    private void RestoreSavedRoute(SavedRouteState saved)
    {
        if (_routes.ContainsKey(saved.Kind)) return;
        var decision = Persistence.DecideRouteRestore(saved,
            RouteInput.Items.OfType<DeviceChoice>().Select(choice => IdentityOf(choice.Device)!).ToArray(),
            RouteOutput.Items.OfType<DeviceChoice>().Select(choice => IdentityOf(choice.Device)!).ToArray(),
            _routes.Values.Select(active => active.Endpoints).ToArray());
        switch (decision.Action)
        {
            case RouteRestoreAction.AutoStart:
                _pendingRoutes.Remove(saved.Kind);
                StartRestoredRoute(saved, decision);
                break;
            case RouteRestoreAction.NeedsConfirmation:
            case RouteRestoreAction.MissingEndpoint:
            case RouteRestoreAction.BlockedUnsafe:
                _pendingRoutes[saved.Kind] = decision;
                ShowRouteSelection(saved, decision);
                break;
            default:
                _pendingRoutes.Remove(saved.Kind);
                ShowRouteSelection(saved, decision);
                break;
        }
    }

    private void ShowRouteSelection(SavedRouteState saved, RouteRestoreDecision decision)
    {
        if (SelectedRouteKind != saved.Kind) return;
        if (decision.Input is not null)
            RouteInput.SelectedItem = FindChoice(RouteInput, decision.Input.Id, fallback: false);
        if (decision.Output is not null)
            RouteOutput.SelectedItem = FindChoice(RouteOutput, decision.Output.Id, fallback: false);
        RouteLowLatency.IsChecked = saved.LowLatency;
        RouteCompressor.IsChecked = saved.Compressor;
        RouteNormalizer.IsChecked = saved.SmartVolume;
        MonitorOriginal.IsChecked = saved.MonitorOriginal;
        RouteSpatial.IsChecked = saved.Spatial;
        // Checkbox por último: trocar seleção desmarca a confirmação.
        // Só marca quando a combinação na tela é exatamente a já confirmada.
        RouteConfirm.IsChecked = decision.Action == RouteRestoreAction.RestoreSelectionOnly &&
            saved.ConfirmationMatches &&
            Selected(RouteInput)?.ID == saved.Input?.Id &&
            Selected(RouteOutput)?.ID == saved.Output?.Id;
    }

    private void StartRestoredRoute(SavedRouteState saved, RouteRestoreDecision decision)
    {
        var input = RouteInput.Items.OfType<DeviceChoice>()
            .FirstOrDefault(choice => choice.Device.ID == decision.Input!.Id)?.Device;
        var output = RouteOutput.Items.OfType<DeviceChoice>()
            .FirstOrDefault(choice => choice.Device.ID == decision.Output!.Id)?.Device;
        if (input is null || output is null)
        {
            _pendingRoutes[saved.Kind] = decision with
            {
                Action = RouteRestoreAction.MissingEndpoint,
                Reason = "endpoint-missing"
            };
            return;
        }
        if (SelectedRouteKind == saved.Kind) ShowRouteSelection(saved, decision);
        _ = StartRouteCore(saved.Kind, input, output, saved.LowLatency,
            saved.Compressor, saved.SmartVolume, saved.MonitorOriginal, saved.Spatial);
    }

    // Um clique na home confirma a combinação pendente e inicia. É a
    // confirmação do usuário, na hora, para exatamente estes endpoints.
    private void ConfirmPendingRoute()
    {
        var pending = _pendingRoutes
            .Where(item => item.Value.Action == RouteRestoreAction.NeedsConfirmation)
            .OrderBy(item => item.Key == RouteKind.Microphone ? 0 : 1)
            .Select(item => (Kind: item.Key, Decision: item.Value))
            .FirstOrDefault();
        if (pending.Decision is null) return;
        var saved = _session.Route(pending.Kind);
        if (saved is null) return;
        RouteMode.SelectedIndex = (int)pending.Kind;
        ShowRouteSelection(saved, pending.Decision);
        RouteConfirm.IsChecked = true;
        _pendingRoutes.Remove(pending.Kind);
        StartRestoredRoute(saved with
        {
            WasActive = true,
            ConfirmedFingerprint = Persistence.RouteFingerprint(
                pending.Kind, pending.Decision.Input!.Id, pending.Decision.Output!.Id)
        }, pending.Decision);
        MarkSessionDirty();
    }

    // ---- Cabo x wireless durante o uso ----

    // Chamado após cada RefreshDevices (notificação de endpoint do Windows
    // ou varredura periódica): mantém microfone/saída do headset no
    // transporte válido e religa rota pendente quando o endpoint volta.
    private void ApplyHeadsetTransport()
    {
        if (!_persistenceReady || _applyingTransport || _closing) return;
        _applyingTransport = true;
        try
        {
            var notes = new List<string>();
            var micChoice = Persistence.ChooseHeadsetEndpoint(
                InputDevices.Items.OfType<DeviceChoice>()
                    .Select(choice => IdentityOf(choice.Device)!).ToArray(),
                _input?.ID);
            if (micChoice.Ambiguous)
                notes.Add(L("Mais de um endpoint igual do headset: mantive a seleção atual.",
                    "Duplicate headset endpoints: kept the current selection."));
            else if (micChoice.Endpoint is not null && micChoice.Changed &&
                     (_input is null || IsHeadset(_input)))
            {
                InputDevices.SelectedItem = FindChoice(InputDevices, micChoice.Endpoint.Id, fallback: false);
                notes.Add(micChoice.Transport == HeadsetTransport.Usb
                    ? L("Headset cabeado: microfone no endpoint USB.", "Headset wired: microphone on the USB endpoint.")
                    : L("Headset sem cabo: microfone no endpoint wireless.", "Headset wireless: microphone on the wireless endpoint."));
            }

            var outputChoice = Persistence.ChooseHeadsetEndpoint(
                OutputDevices.Items.OfType<DeviceChoice>()
                    .Select(choice => IdentityOf(choice.Device)!).ToArray(),
                _output?.ID);
            if (!outputChoice.Ambiguous && outputChoice.Endpoint is not null &&
                outputChoice.Changed && (_output is null || IsHeadset(_output)))
                OutputDevices.SelectedItem = FindChoice(OutputDevices, outputChoice.Endpoint.Id, fallback: false);

            _transportNote = string.Join(" ", notes);

            // Rota de microfone ativa no endpoint que acabou de ficar mudo
            // (plugou/desplugou o cabo): reinicia no endpoint válido do
            // mesmo headset, mesma saída. A confirmação original era para
            // este headset nesta saída; RouteSafety continua valendo.
            var micRoute = _routes.GetValueOrDefault(RouteKind.Microphone);
            if (micRoute is not null && micChoice.Endpoint is not null &&
                !micChoice.Ambiguous &&
                !string.Equals(micRoute.Endpoints.Input, micChoice.Endpoint.Id, StringComparison.OrdinalIgnoreCase) &&
                Persistence.ClassifyHeadset(IdentityOfId(micRoute.Endpoints.Input, RouteInput)?.Name) != HeadsetTransport.Unknown)
                _ = RestartMicrophoneRoute(micChoice.Endpoint.Id);

            // Endpoint voltou (replug, reboot de driver): rota que estava
            // ativa e confirmada religa sozinha; o resto continua pendente
            // visível na home.
            foreach (var saved in _session.Routes)
            {
                if (_routes.ContainsKey(saved.Kind) || _restartingRoutes.Contains(saved.Kind)) continue;
                if (_userStoppedRoutes.Contains(saved.Kind)) continue;
                var decision = Persistence.DecideRouteRestore(saved,
                    RouteInput.Items.OfType<DeviceChoice>().Select(choice => IdentityOf(choice.Device)!).ToArray(),
                    RouteOutput.Items.OfType<DeviceChoice>().Select(choice => IdentityOf(choice.Device)!).ToArray(),
                    _routes.Values.Select(active => active.Endpoints).ToArray());
                if (decision.Action == RouteRestoreAction.AutoStart)
                {
                    _pendingRoutes.Remove(saved.Kind);
                    StartRestoredRoute(saved, decision);
                }
                else if (saved.WasActive)
                    _pendingRoutes[saved.Kind] = decision;
            }
        }
        catch (Exception error) { Footer.Text = error.Message; }
        finally { _applyingTransport = false; }
        UpdatePersistenceStatus();
    }

    private async Task RestartMicrophoneRoute(string newInputId)
    {
        if (!_restartingRoutes.Add(RouteKind.Microphone)) return;
        try
        {
            var current = _routes.GetValueOrDefault(RouteKind.Microphone);
            if (current is null) return;
            var outputId = current.Endpoints.Output;
            var lowLatency = current.Audio.OutputBufferMilliseconds == 25;
            var compressor = current.Compressor;
            var smartVolume = current.SmartVolume;
            current.Audio.Stop();
            for (var attempt = 0; attempt < 30 && _routes.ContainsKey(RouteKind.Microphone); attempt++)
                await Task.Delay(100);
            if (_closing || _routes.ContainsKey(RouteKind.Microphone)) return;
            var input = RouteInput.Items.OfType<DeviceChoice>()
                .FirstOrDefault(choice => choice.Device.ID == newInputId)?.Device;
            var output = RouteOutput.Items.OfType<DeviceChoice>()
                .FirstOrDefault(choice => choice.Device.ID == outputId)?.Device;
            if (input is null || output is null) return;
            var proposed = new RouteEndpoints(RouteKind.Microphone, input.ID, output.ID,
                ContainerId(input), ContainerId(output));
            if (!RouteSafety.CanStart(proposed, _routes.Values.Select(active => active.Endpoints)))
            {
                _pendingRoutes[RouteKind.Microphone] = new RouteRestoreDecision(
                    RouteRestoreAction.BlockedUnsafe, IdentityOf(input), IdentityOf(output),
                    "unsafe-topology");
                return;
            }
            await StartRouteCore(RouteKind.Microphone, input, output,
                lowLatency, compressor, smartVolume, monitorOriginal: false);
        }
        catch (Exception error) { if (!_closing) Footer.Text = error.Message; }
        finally
        {
            _restartingRoutes.Remove(RouteKind.Microphone);
            MarkSessionDirty();
            UpdateDashboard();
        }
    }

    // ---- Estado visível na home ----

    private void UpdatePersistenceStatus()
    {
        if (_homePersistStatus is null) return;
        var micRoute = _routes.GetValueOrDefault(RouteKind.Microphone);
        var pending = _pendingRoutes.GetValueOrDefault(RouteKind.Microphone);
        var routeState = micRoute?.Running == true
            ? L("ativa", "active")
            : micRoute is not null
                ? L("abrindo…", "opening…")
                : pending?.Action switch
                {
                    RouteRestoreAction.NeedsConfirmation =>
                        L("pronta, falta confirmar", "ready, needs confirmation"),
                    RouteRestoreAction.MissingEndpoint =>
                        L("aguardando dispositivo", "waiting for device"),
                    RouteRestoreAction.BlockedUnsafe =>
                        L("bloqueada por segurança (ciclo)", "blocked for safety (loop)"),
                    _ => L("inativa", "inactive")
                };
        var transport = Persistence.ClassifyHeadset(_input?.FriendlyName) switch
        {
            HeadsetTransport.Usb => L("USB (cabeado)", "USB (wired)"),
            HeadsetTransport.Wireless => "Wireless",
            _ => _input is null ? L("desconectado", "disconnected") : Choice(_input).Label
        };
        var saved = _lastSavedAt is { } at
            ? L($"Último salvamento: {at.ToLocalTime():HH:mm:ss} (automático)",
                $"Last saved: {at.ToLocalTime():HH:mm:ss} (automatic)")
            : L("Salvamento automático ligado", "Autosave on");
        var parts = new List<string>
        {
            L($"Rota de microfone: {routeState}", $"Microphone route: {routeState}"),
            L($"Endpoint atual: {transport}", $"Current endpoint: {transport}"),
            saved
        };
        if (_transportNote.Length > 0) parts.Add(_transportNote);
        if (_micSilenceAlert)
            parts.Add(L("⚠ Microfone sem sinal — confere cabo/mute do headset.",
                "⚠ Microphone has no signal — check the headset cable/mute."));
        _homePersistStatus.Text = string.Join(" · ", parts);
        if (_homeConfirmRouteButton is not null)
            _homeConfirmRouteButton.Visibility =
                _pendingRoutes.Values.Any(decision =>
                    decision.Action == RouteRestoreAction.NeedsConfirmation)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
    }

    // Preset nunca sobrescreve ajuste personalizado sem aviso. Perfis da
    // biblioteca já pedem confirmação ao sobrescrever (Meus Perfis); aqui o
    // aviso protege os controles atuais, que o autosave persiste.
    private bool ConfirmReplaceCustomSettings(string what)
    {
        if (Environment.GetEnvironmentVariable("ZEUS_UI_SMOKE_PROFILE") is not null) return true;
        return MessageBox.Show(this,
            L($"Aplicar {what} substitui teu ajuste personalizado atual. Teus perfis salvos na biblioteca não são alterados. Continuar?",
                $"Applying {what} replaces your current custom settings. Saved library profiles are not changed. Continue?"),
            "ZEUS", MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;
    }
}
