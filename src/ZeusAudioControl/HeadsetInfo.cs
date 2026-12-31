using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ZeusAudioControl;

// Identificação genérica do fone/dispositivo de saída a partir do nome do
// endpoint WASAPI e do transporte inferido da árvore PnP. Lógica pura e
// testável: nenhuma chamada ao Windows aqui. A ideia é o ZEUS reconhecer
// qualquer fone (JBL, Sony, HyperX, dongle 2.4 GHz, cabo, earbuds) e
// mostrar nome, tipo e um modelo 3D genérico com a cor da marca — sem
// foto/logo proprietário e sem depender de assinatura digital.
internal enum HeadsetLink
{
    Unknown,
    Bluetooth,
    Usb,
    Wired,
    Virtual
}

internal enum HeadsetForm
{
    OverEar,
    Earbuds,
    Speaker
}

internal sealed record HeadsetIdentity(
    string DisplayName,
    string? Brand,
    HeadsetLink Transport,
    HeadsetForm Form,
    string ShellHex,
    string AccentHex,
    bool IsH510)
{
    public bool IsVirtual => Transport == HeadsetLink.Virtual;

    // Só Bluetooth (clássico via HFP ou LE via GATT) expõe bateria ao
    // Windows. Dongle 2.4 GHz, USB e cabo não expõem: estado honesto.
    public bool BatteryMayBeAvailable => Transport == HeadsetLink.Bluetooth;
}

internal static partial class HeadsetInfo
{
    // Paletas genéricas por marca (cor da carcaça/detalhe do modelo 3D).
    // Não são logos nem fotos: só uma variação visual reconhecível.
    private static readonly (string[] Keys, string Brand, string Shell, string Accent)[] Brands =
    [
        (["jbl"], "JBL", "#26262B", "#FF6A00"),
        (["sony", "wh-1000", "wf-1000"], "Sony", "#232329", "#C8CBD4"),
        (["bose"], "Bose", "#2A2A2E", "#9AA3B2"),
        (["hyperx"], "HyperX", "#242428", "#E01E37"),
        (["razer"], "Razer", "#1E2126", "#44D62C"),
        (["logitech", "g pro", "g435", "g733", "g935"], "Logitech", "#26282E", "#00B8FC"),
        (["redragon", "h510", "zeus pro"], "Redragon", "#24252B", "#ED173C"),
        (["corsair"], "Corsair", "#23262B", "#FFD200"),
        (["steelseries", "arctis"], "SteelSeries", "#26282C", "#FF7900"),
        (["sennheiser", "epos"], "Sennheiser", "#2B2B30", "#3E7CB1"),
        (["philips"], "Philips", "#26262B", "#0B5FFF"),
        (["soundcore", "anker"], "Soundcore", "#262A30", "#00C2A8"),
        (["airpods", "apple"], "Apple", "#E8E9EC", "#8E8E96"),
        (["galaxy buds", "samsung"], "Samsung", "#2A2C33", "#7C6FF0"),
        (["xiaomi", "redmi buds"], "Xiaomi", "#26262B", "#FF6900"),
        (["edifier"], "Edifier", "#2B2723", "#C9A227"),
        (["havit"], "Havit", "#242428", "#FFC400"),
        (["astro"], "Astro", "#26262B", "#E31837"),
        (["beats"], "Beats", "#26262B", "#E01E37"),
        (["jabra"], "Jabra", "#26262B", "#F2A900"),
        (["plantronics", "poly"], "Poly", "#2A2A2E", "#00A3E0"),
    ];

    private static readonly string[] VirtualKeys =
        ["cable input", "cable output", "vb-audio", "virtual", "steam streaming",
         "voicemeeter", "vb cable", "vb-cable", "dts", "nahimic", "sonic studio"];

    private static readonly string[] EarbudKeys =
        ["buds", "airpods", "freebuds", "earbuds", "in-ear", "tws", "galaxy buds",
         "redmi buds", "wf-1000", "linkbuds", "pixel buds", "nothing ear"];

    private static readonly string[] SpeakerKeys =
        ["alto-falante", "alto falante", "speaker", "realtek", "monitor", "tv ",
         "hdmi", "display audio", "usb audio device", "caixa de som", "soundbar"];

    /// <summary>
    /// Interpreta o nome amigável do endpoint (ex.: "Fones de ouvido
    /// (JBL Tune 510BT)", "Headset (2- H510-PRO USB)") e o transporte
    /// inferido ("Bluetooth", "USB", "HD Audio" ou null).
    /// </summary>
    public static HeadsetIdentity Parse(string? endpointName, string? transportHint)
    {
        var raw = (endpointName ?? "").Trim();
        var name = ExtractDeviceName(raw);
        var lower = Normalize(name);
        var rawLower = Normalize(raw);

        var isH510 = lower.Contains("h510");
        var brand = Brands.FirstOrDefault(entry =>
            entry.Keys.Any(key => lower.Contains(Normalize(key))));
        var transport = DetectTransport(rawLower, lower, transportHint);
        var form = DetectForm(rawLower, lower);

        return new HeadsetIdentity(
            DisplayName: name.Length > 0 ? name : "Dispositivo de áudio",
            Brand: brand.Brand,
            Transport: transport,
            Form: form,
            ShellHex: brand.Shell ?? "#26282E",
            AccentHex: brand.Accent ?? "#FF526D",
            IsH510: isH510);
    }

    // "Fones de ouvido (JBL Tune 510BT)" -> "JBL Tune 510BT";
    // "Headset (2- H510-PRO USB)" -> "H510-PRO USB";
    // sem parênteses, o próprio nome (sem prefixo numérico do Windows).
    public static string ExtractDeviceName(string endpointName)
    {
        var name = endpointName.Trim();
        var open = name.LastIndexOf('(');
        if (open >= 0 && name.EndsWith(')') && open < name.Length - 2)
            name = name[(open + 1)..^1].Trim();
        name = NumericPrefix().Replace(name, "").Trim();
        // Sufixos de perfil Bluetooth não fazem parte do nome do fone.
        foreach (var suffix in new[] { " Hands-Free AG", " Hands-Free", " Stereo", " A2DP", " AVRCP" })
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                name = name[..^suffix.Length].Trim();
        return name;
    }

    private static HeadsetLink DetectTransport(string rawLower, string lower, string? hint)
    {
        if (VirtualKeys.Any(key => lower.Contains(Normalize(key))))
            return HeadsetLink.Virtual;
        if (hint is not null && hint.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase))
            return HeadsetLink.Bluetooth;
        if (rawLower.Contains("bluetooth") || lower.Contains("hands-free") ||
            lower.Contains("hands free") || lower.Contains("a2dp"))
            return HeadsetLink.Bluetooth;
        if (hint is not null && hint.Contains("USB", StringComparison.OrdinalIgnoreCase))
            return HeadsetLink.Usb;
        if (lower.Contains("usb") || lower.Contains("wireless") || lower.Contains("dongle"))
            return HeadsetLink.Usb;
        if (hint is not null && hint.Contains("HD Audio", StringComparison.OrdinalIgnoreCase))
            return HeadsetLink.Wired;
        return HeadsetLink.Unknown;
    }

    private static HeadsetForm DetectForm(string rawLower, string lower)
    {
        if (EarbudKeys.Any(key => lower.Contains(Normalize(key))))
            return HeadsetForm.Earbuds;
        // Alto-falante só quando o nome não parece fone de marca conhecida:
        // "Alto-falantes (Realtek...)" é caixa; "Fones (JBL...)" é fone.
        var looksLikeHeadphone = rawLower.Contains("fone") || rawLower.Contains("headphone") ||
            rawLower.Contains("headset") || rawLower.Contains("auricular");
        if (!looksLikeHeadphone && SpeakerKeys.Any(key => rawLower.Contains(Normalize(key))))
            return HeadsetForm.Speaker;
        return HeadsetForm.OverEar;
    }

    /// <summary>
    /// Casa o nome do fone (endpoint) com o nome de um dispositivo
    /// Bluetooth pareado / nó PnP ("JBL Tune 510BT Hands-Free AG").
    /// Comparação sem acento/caixa/pontuação, por contenção.
    /// </summary>
    public static bool NamesMatch(string? headsetName, string? deviceName)
    {
        var a = Normalize(ExtractDeviceName(headsetName ?? ""));
        var b = Normalize(ExtractDeviceName(deviceName ?? ""));
        if (a.Length < 3 || b.Length < 3) return false;
        return a == b || b.Contains(a) || a.Contains(b);
    }

    // Minúsculas, sem acentos, só letras/números/espaço, espaços únicos.
    public static string Normalize(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
        }
        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Sugestão neutra de primeira abertura a partir do fone detectado:
    /// preset de EQ existente e uma nota curta. Não altera nada sozinha;
    /// quem chama decide aplicar/mostrar.
    /// </summary>
    public static (string EqPreset, string NotePt, string NoteEn) FirstRunSuggestion(HeadsetIdentity identity)
    {
        if (identity.IsVirtual)
            return ("flat",
                "Saída virtual detectada: escolha seu fone em Dispositivos para o ZEUS reconhecer o modelo e a bateria.",
                "Virtual output detected: pick your headset under Devices so ZEUS can recognize the model and battery.");
        return identity.Form switch
        {
            HeadsetForm.Earbuds => ("music",
                $"{identity.DisplayName} detectado. EQ de música sugerido para earbuds; ajuste em Equalizador quando quiser.",
                $"{identity.DisplayName} detected. Music EQ suggested for earbuds; tweak it under Equalizer anytime."),
            HeadsetForm.Speaker => ("flat",
                $"{identity.DisplayName} detectado. EQ neutro sugerido para alto-falantes.",
                $"{identity.DisplayName} detected. Neutral EQ suggested for speakers."),
            _ when identity.Transport == HeadsetLink.Bluetooth => ("music",
                $"{identity.DisplayName} detectado via Bluetooth. A bateria aparece no Dashboard quando o Windows a expõe.",
                $"{identity.DisplayName} detected over Bluetooth. Battery shows on the Dashboard when Windows exposes it."),
            _ => ("fps",
                $"{identity.DisplayName} detectado. EQ Gaming FPS sugerido para headset; troque em Equalizador quando quiser.",
                $"{identity.DisplayName} detected. Gaming FPS EQ suggested for a headset; change it under Equalizer anytime.")
        };
    }

    [GeneratedRegex(@"^\d+\s*-\s*")]
    private static partial Regex NumericPrefix();
}
