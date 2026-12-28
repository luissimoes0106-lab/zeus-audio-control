namespace ZeusAudioControl;

// Passo 4 (Persistência: nunca mais desconfigurar).
//
// Problema real (26-27/12 no PC do Luis): após reiniciar, o ZEUS abria
// sozinho e o perfil persistia, mas a rota virtual voltava inativa, o tipo
// resetava para "Áudio de aplicativos" e os endpoints sumiam — o Discord
// ficava sem entrada até reativar tudo na mão.
//
// Este arquivo é a lógica pura (sem WPF/NAudio) por trás da restauração:
// - estado completo da sessão (modo/opção, rotas, dispositivos) em
//   session.json, com identidade estável do endpoint (ID do Windows +
//   nome + container), nunca só índice de lista;
// - confirmação de endpoints amarrada à combinação exata (fingerprint):
//   confirmação dada para uma combinação NÃO vale para outra;
// - decisão de restauração: reativar sozinho só quando a rota estava ativa,
//   os endpoints existem, a combinação é a mesma já confirmada e
//   RouteSafety aprova (nunca fecha ciclo). Qualquer dúvida vira
//   "pronta, falta confirmar" na home, com um clique — nunca fingimos a
//   confirmação de segurança;
// - cabo x wireless do H510-PRO: endpoint USB presente significa headset
//   cabeado (o wireless fica mudo cabeado); só wireless presente significa
//   sem cabo. Ambiguidade de verdade (duplicados do mesmo transporte)
//   mantém a escolha atual e avisa;
// - alerta de microfone mudo: silêncio digital contínuo com rota ativa;
// - autosave com debounce: mexeu, salvou sozinho.

internal sealed record EndpointIdentity(string Id, string Name, string? ContainerId = null);

internal sealed record SavedRouteState(
    RouteKind Kind,
    EndpointIdentity? Input,
    EndpointIdentity? Output,
    bool WasActive,
    string? ConfirmedFingerprint,
    bool LowLatency = false,
    bool Compressor = false,
    bool SmartVolume = false,
    bool MonitorOriginal = false,
    bool Spatial = false)
{
    // A confirmação do usuário vale para ESTA combinação de endpoints.
    // Mudou entrada ou saída, mudou o fingerprint, confirmação não reaproveita.
    public string Fingerprint => Persistence.RouteFingerprint(Kind, Input?.Id, Output?.Id);
    public bool ConfirmationMatches =>
        ConfirmedFingerprint is not null &&
        string.Equals(ConfirmedFingerprint, Fingerprint, StringComparison.Ordinal);
}

internal sealed record SavedSessionState(
    int Version,
    string? HomeModeId,
    int JogarOption,
    RouteKind SelectedRouteKind,
    SavedRouteState[] Routes,
    EndpointIdentity? PreferredInput,
    EndpointIdentity? PreferredOutput,
    DateTimeOffset SavedAtUtc)
{
    public const int CurrentVersion = 1;

    public static SavedSessionState Empty => new(
        CurrentVersion, null, (int)global::ZeusAudioControl.JogarOption.Equilibrado,
        RouteKind.Playback, [], null, null, DateTimeOffset.MinValue);

    public SavedRouteState? Route(RouteKind kind) =>
        Routes.FirstOrDefault(route => route.Kind == kind);
}

internal enum RouteRestoreAction
{
    // Rota estava desligada por escolha do usuário: só restaurar seleção.
    RestoreSelectionOnly,
    // Mesma combinação já confirmada, endpoints presentes e segura:
    // reativar sozinho na abertura / quando o endpoint voltar.
    AutoStart,
    // Endpoints presentes mas combinação diferente da confirmada (ou nunca
    // confirmada): deixar pronta e pedir um clique de confirmação.
    NeedsConfirmation,
    // Endpoint salvo não está presente agora: aguardar plug/reconexão.
    MissingEndpoint,
    // Combinação fecharia ciclo ou é insegura: nunca iniciar.
    BlockedUnsafe
}

internal sealed record RouteRestoreDecision(
    RouteRestoreAction Action,
    EndpointIdentity? Input,
    EndpointIdentity? Output,
    string Reason);

internal enum HeadsetTransport { Unknown, Usb, Wireless }

internal sealed record HeadsetChoice(
    EndpointIdentity? Endpoint,
    HeadsetTransport Transport,
    bool Ambiguous,
    bool Changed);

internal static class Persistence
{
    public const string SessionFileName = "session.json";

    public static string RouteFingerprint(RouteKind kind, string? inputId, string? outputId) =>
        $"{kind}|{inputId ?? ""}|{outputId ?? ""}";

    // Resolve um endpoint salvo entre os presentes: primeiro pelo ID estável
    // do Windows; se o ID mudou (reinstalação de driver etc.), pelo nome
    // somente quando o nome é único. Nome ambíguo não resolve: melhor pedir
    // confirmação do que ligar a rota no endpoint errado.
    public static EndpointIdentity? ResolveEndpoint(
        EndpointIdentity? saved, IReadOnlyList<EndpointIdentity> available)
    {
        if (saved is null) return null;
        var byId = available.FirstOrDefault(endpoint =>
            string.Equals(endpoint.Id, saved.Id, StringComparison.OrdinalIgnoreCase));
        if (byId is not null) return byId;
        var byName = available.Where(endpoint =>
            string.Equals(endpoint.Name, saved.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
        return byName.Length == 1 ? byName[0] : null;
    }

    public static RouteRestoreDecision DecideRouteRestore(
        SavedRouteState? saved,
        IReadOnlyList<EndpointIdentity> availableInputs,
        IReadOnlyList<EndpointIdentity> availableOutputs,
        IReadOnlyList<RouteEndpoints> alreadyActive)
    {
        if (saved is null || saved.Input is null || saved.Output is null)
            return new(RouteRestoreAction.RestoreSelectionOnly, null, null, "no-saved-route");

        var input = ResolveEndpoint(saved.Input, availableInputs);
        var output = ResolveEndpoint(saved.Output, availableOutputs);
        if (input is null || output is null)
            return new(RouteRestoreAction.MissingEndpoint, input, output, "endpoint-missing");

        // Segurança primeiro: ciclo/topologia insegura nunca inicia,
        // nem com confirmação antiga.
        var proposed = new RouteEndpoints(saved.Kind, input.Id, output.Id,
            ParseContainer(input.ContainerId), ParseContainer(output.ContainerId));
        if (!RouteSafety.CanStart(proposed, alreadyActive))
            return new(RouteRestoreAction.BlockedUnsafe, input, output, "unsafe-topology");

        if (!saved.WasActive)
            return new(RouteRestoreAction.RestoreSelectionOnly, input, output, "was-inactive");

        // A confirmação só vale para a combinação exata que o usuário viu.
        // Se o endpoint resolveu para outro ID (nome igual, ID novo), a
        // combinação mudou: pede confirmação de novo, um clique na home.
        var resolvedFingerprint = RouteFingerprint(saved.Kind, input.Id, output.Id);
        if (!string.Equals(saved.ConfirmedFingerprint, resolvedFingerprint, StringComparison.Ordinal))
            return new(RouteRestoreAction.NeedsConfirmation, input, output, "confirmation-mismatch");

        return new(RouteRestoreAction.AutoStart, input, output, "confirmed-combination");
    }

    private static Guid? ParseContainer(string? value) =>
        Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;

    // ---- Cabo x wireless (H510-PRO) ----
    // Fatos do hardware do Luis: cabeado, quem manda sinal é o endpoint
    // "2- H510-PRO USB Gaming Headset" e o wireless fica mudo; sem cabo, o
    // USB some e vale o "3- H510-PRO Wireless headset". Logo, USB presente
    // = cabeado (escolha determinística, sem cair no endpoint mudo);
    // só wireless = sem cabo. Ambiguidade real é duplicado do mesmo
    // transporte: aí mantém a escolha atual e avisa.
    public static HeadsetTransport ClassifyHeadset(string? endpointName)
    {
        if (string.IsNullOrWhiteSpace(endpointName)) return HeadsetTransport.Unknown;
        var name = endpointName;
        var isHeadset = name.Contains("H510-PRO", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("H510 PRO", StringComparison.OrdinalIgnoreCase);
        if (!isHeadset) return HeadsetTransport.Unknown;
        if (name.Contains("Wireless", StringComparison.OrdinalIgnoreCase))
            return HeadsetTransport.Wireless;
        if (name.Contains("USB", StringComparison.OrdinalIgnoreCase))
            return HeadsetTransport.Usb;
        return HeadsetTransport.Unknown;
    }

    public static HeadsetChoice ChooseHeadsetEndpoint(
        IReadOnlyList<EndpointIdentity> available, string? currentId)
    {
        var headsets = available
            .Select(endpoint => (Endpoint: endpoint, Transport: ClassifyHeadset(endpoint.Name)))
            .Where(item => item.Transport != HeadsetTransport.Unknown)
            .ToArray();
        if (headsets.Length == 0)
            return new(null, HeadsetTransport.Unknown, false, false);

        foreach (var transport in new[] { HeadsetTransport.Usb, HeadsetTransport.Wireless })
        {
            var matches = headsets.Where(item => item.Transport == transport).ToArray();
            if (matches.Length == 0) continue;
            if (matches.Length > 1)
            {
                // Duplicados do mesmo transporte: não adivinhar.
                var current = matches.FirstOrDefault(item =>
                    string.Equals(item.Endpoint.Id, currentId, StringComparison.OrdinalIgnoreCase));
                return current.Endpoint is not null
                    ? new(current.Endpoint, transport, true, false)
                    : new(null, transport, true, false);
            }
            var chosen = matches[0].Endpoint;
            return new(chosen, transport, false,
                !string.Equals(chosen.Id, currentId, StringComparison.OrdinalIgnoreCase));
        }
        return new(null, HeadsetTransport.Unknown, false, false);
    }

    // ---- Autosave com debounce ----
    // Mexeu em qualquer ajuste, agenda salvamento; rajada de mudanças vira
    // uma escrita só. Flush imediato ao fechar garante que nada se perde
    // mesmo fechando logo depois de mexer.
    internal sealed class AutosaveScheduler(TimeSpan delay)
    {
        private DateTimeOffset? _dueAt;

        public bool Pending => _dueAt is not null;

        public void MarkDirty(DateTimeOffset now) => _dueAt = now + delay;

        public bool ShouldSave(DateTimeOffset now) => _dueAt is { } due && now >= due;

        public void Saved() => _dueAt = null;
    }

    // ---- Alerta de microfone mudo ----
    // Silêncio digital (pico em -120 dBFS, ou abaixo do limiar) contínuo com
    // a rota de microfone ativa indica endpoint mudo (wireless cabeado, mute
    // físico, dongle). Ambiente real fica bem acima do limiar, então falar
    // baixo não dispara. Alerta uma vez até o sinal voltar: sem spam e sem
    // desligar nada sozinho.
    internal sealed class MicSilenceMonitor(
        TimeSpan silenceLimit, double silenceThresholdDb = -90)
    {
        private DateTimeOffset? _silentSince;
        private bool _alerted;

        public bool AlertVisible { get; private set; }

        public bool Observe(bool routeActive, double peakDb, DateTimeOffset now)
        {
            if (!routeActive || peakDb > silenceThresholdDb)
            {
                _silentSince = null;
                _alerted = false;
                AlertVisible = false;
                return false;
            }
            _silentSince ??= now;
            if (!_alerted && now - _silentSince.Value >= silenceLimit)
            {
                _alerted = true;
                AlertVisible = true;
                return true; // acabou de disparar
            }
            return false;
        }

        // Variante por "último sinal acima do limiar" (telemetria da rota):
        // silêncio contínuo desde o último sinal (ou desde o início da rota).
        public bool ObserveLastSignal(bool routeActive, DateTimeOffset? lastSignalAt,
            DateTimeOffset routeStartedAt, DateTimeOffset now)
        {
            if (!routeActive)
            {
                _silentSince = null;
                _alerted = false;
                AlertVisible = false;
                return false;
            }
            var reference = lastSignalAt is { } signal && signal > routeStartedAt
                ? signal
                : routeStartedAt;
            if (now - reference < silenceLimit)
            {
                if (lastSignalAt is { } recent && now - recent < silenceLimit)
                {
                    _alerted = false;
                    AlertVisible = false;
                }
                return false;
            }
            if (_alerted) return false;
            _alerted = true;
            AlertVisible = true;
            return true;
        }
    }
}
