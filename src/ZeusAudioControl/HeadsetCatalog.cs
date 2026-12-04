using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ZeusAudioControl;

internal sealed record HeadsetEndpoint(string Id, string Name, string Label);
internal sealed record HeadsetColor(string Id, string Name, string Shell, string Accent);
internal sealed record HeadsetModel(string Id, string Name, string Variant);
internal sealed record HeadsetAppearance(
    string Model = "auto", string Physical = "factory", string Preview = "physical",
    string Shell = "#24252B", string Accent = "#ED173C", string Name = "",
    string PhysicalShell = "#24252B", string PhysicalAccent = "#ED173C");

internal sealed record HeadsetAppearanceFile(
    HeadsetColor[]? ImportedColors = null, HeadsetModel[]? ImportedModels = null,
    Dictionary<string, HeadsetAppearance>? Devices = null)
{
    [JsonIgnore] public IEnumerable<HeadsetColor> Colors => HeadsetCatalog.BuiltInColors.Concat(ImportedColors ?? []);
    [JsonIgnore] public IEnumerable<HeadsetModel> Models => HeadsetCatalog.BuiltInModels.Concat(ImportedModels ?? []);

    public static HeadsetAppearanceFile Load(string path)
    {
        var state = ProfileFile.Read<HeadsetAppearanceFile>(path);
        var catalog = HeadsetCatalog.Validate(state.ImportedColors ?? [], state.ImportedModels ?? []);
        if (state.Devices is { Count: > 48 } || state.Devices?.Any(pair =>
            pair.Key is not { Length: > 0 and <= 512 } || !IsValid(pair.Value)) == true)
            throw new InvalidDataException("O arquivo de aparência contém personalizações inválidas.");
        return state with { ImportedColors = catalog.Colors, ImportedModels = catalog.Models };
    }

    private static bool IsValid(HeadsetAppearance? appearance) => appearance is
        { Model.Length: > 0 and <= 36, Physical.Length: > 0 and <= 36, Preview.Length: > 0 and <= 36, Name.Length: <= 56 } &&
        HeadsetCatalog.Hex(appearance.Shell) && HeadsetCatalog.Hex(appearance.Accent) &&
        HeadsetCatalog.Hex(appearance.PhysicalShell) && HeadsetCatalog.Hex(appearance.PhysicalAccent);

    public HeadsetAppearance Get(string? device) =>
        device is not null && Devices?.GetValueOrDefault(device) is { } appearance ? appearance : new();

    public HeadsetEndpoint? ChooseDisplayEndpoint(IEnumerable<HeadsetEndpoint> endpoints, string? selectedId)
    {
        var connected = endpoints as HeadsetEndpoint[] ?? endpoints.ToArray();
        var selected = connected.FirstOrDefault(endpoint => endpoint.Id == selectedId);
        if (selected is not null && (Get(selected.Id).Model != "auto" || HeadsetCatalog.Detect(selected.Name) == HeadsetCatalog.H510))
            return selected;
        return connected.FirstOrDefault(endpoint => HeadsetCatalog.Detect(endpoint.Name) == HeadsetCatalog.H510) ?? selected;
    }

    public HeadsetAppearanceFile WithDevice(string device, HeadsetAppearance appearance)
    {
        if (!IsValid(appearance)) throw new InvalidDataException("A aparência do headset é inválida.");
        var preferences = new Dictionary<string, HeadsetAppearance>(Devices ?? []);
        if (!preferences.ContainsKey(device) && preferences.Count >= 48)
            throw new InvalidDataException("O limite de dispositivos personalizados foi atingido.");
        preferences[device] = appearance;
        return this with { Devices = preferences };
    }

    public HeadsetAppearanceFile WithCatalog(HeadsetCatalog imported)
    {
        var colors = (ImportedColors ?? []).Concat(imported.Colors).DistinctBy(color => color.Id).ToArray();
        var models = (ImportedModels ?? []).Concat(imported.Models).DistinctBy(model => model.Id).ToArray();
        if (colors.Length > HeadsetCatalog.MaximumEntries || models.Length > HeadsetCatalog.MaximumEntries)
            throw new InvalidDataException("O limite de opções do catálogo local foi atingido.");
        return this with { ImportedColors = colors, ImportedModels = models };
    }

    public HeadsetColor DisplayColor(HeadsetAppearance preference)
    {
        if (preference.Preview == "physical" && preference.Physical == "custom" &&
            HeadsetCatalog.Hex(preference.PhysicalShell) && HeadsetCatalog.Hex(preference.PhysicalAccent))
            return new("custom", "Hex", preference.PhysicalShell, preference.PhysicalAccent);
        if (preference.Preview == "custom" && HeadsetCatalog.Hex(preference.Shell) && HeadsetCatalog.Hex(preference.Accent))
            return new("custom", "Hex", preference.Shell, preference.Accent);
        var id = preference.Preview == "physical" ? preference.Physical : preference.Preview;
        return Colors.FirstOrDefault(color => color.Id == id && HeadsetCatalog.Hex(color.Shell) && HeadsetCatalog.Hex(color.Accent))
            ?? HeadsetCatalog.BuiltInColors[0];
    }

    public HeadsetModel DisplayModel(HeadsetAppearance preference, string deviceName)
    {
        var id = preference.Model == "auto" ? HeadsetCatalog.Detect(deviceName) : preference.Model;
        return Models.FirstOrDefault(model => model.Id == id) ?? HeadsetCatalog.BuiltInModels[1];
    }
}

internal sealed record HeadsetCatalog(HeadsetColor[] Colors, HeadsetModel[] Models)
{
    public const string H510 = "h510-pro-wireless";
    public const string Generic = "generic";
    public const int MaximumBytes = 16 * 1024;
    public const int MaximumEntries = 48;

    public static readonly HeadsetModel[] BuiltInModels =
    [
        new(H510, "Redragon H510-PRO Wireless", H510),
        new(Generic, "Headset over-ear", Generic)
    ];

    public static readonly HeadsetColor[] BuiltInColors =
    [
        new("factory", "Preto com vermelho", "#24252B", "#ED173C"),
        new("graphite", "Grafite", "#30323A", "#A9ADB8"),
        new("silver", "Prata", "#C4C8D0", "#40454F"),
        new("crimson", "Vermelho ZEUS", "#8E1733", "#FF4A61")
    ];

    private static readonly Regex H510Name = new(
        @"\bh510[\s-]*pro\b|\bzeus[\s-]*pro\b.*\bwireless\b|\bwireless\b.*\bzeus[\s-]*pro\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string Detect(string name) => H510Name.IsMatch(name.Replace("sem fio", "wireless", StringComparison.OrdinalIgnoreCase)) ? H510 : Generic;

    public static bool Hex(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);

    private static bool ValidId(string? id) =>
        id is { Length: > 0 and <= 36 } && id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');

    private static bool ValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 56 && !name.Any(char.IsControl);

    private sealed record Manifest(int Version, HeadsetColor[]? Colors = null, HeadsetModel[]? Models = null);

    public static HeadsetCatalog Read(Stream stream)
    {
        var data = new byte[MaximumBytes + 1];
        return Parse(data.AsSpan(0, stream.ReadAtLeast(data, data.Length, throwOnEndOfStream: false)));
    }

    public static async Task<HeadsetCatalog> ReadAsync(Stream stream, CancellationToken token)
    {
        var data = new byte[MaximumBytes + 1];
        var read = await stream.ReadAtLeastAsync(data, data.Length, throwOnEndOfStream: false, cancellationToken: token);
        return Parse(data.AsSpan(0, read));
    }

    private static HeadsetCatalog Parse(ReadOnlySpan<byte> contents)
    {
        if (contents.Length > MaximumBytes) throw new InvalidDataException("O catálogo excede o limite de 16 KiB.");
        if (contents.StartsWith(new byte[] { 0xef, 0xbb, 0xbf })) contents = contents[3..];
        Manifest? manifest;
        try { manifest = JsonSerializer.Deserialize<Manifest>(contents, new JsonSerializerOptions(JsonSerializerDefaults.Web) { MaxDepth = 8 }); }
        catch (JsonException error) { throw new InvalidDataException("O catálogo precisa ser um arquivo JSON válido.", error); }
        if (manifest is not { Version: 1 }) throw new InvalidDataException("O catálogo precisa declarar a versão 1.");

        var colors = manifest.Colors ?? [];
        var models = manifest.Models ?? [];
        if (colors.Length + models.Length == 0) throw new InvalidDataException("O catálogo está vazio.");
        return Validate(colors, models);
    }

    internal static HeadsetCatalog Validate(HeadsetColor[] colors, HeadsetModel[] models)
    {
        var reservedColors = BuiltInColors.Select(color => color.Id).Concat(["physical", "custom"]).ToHashSet();
        var reservedModels = BuiltInModels.Select(model => model.Id).Append("auto").ToHashSet();
        if (colors.Length > MaximumEntries || models.Length > MaximumEntries ||
            colors.Any(color => color is null || !ValidId(color.Id) || !reservedColors.Add(color.Id) ||
                !ValidName(color.Name) || !Hex(color.Shell) || !Hex(color.Accent)) ||
            models.Any(model => model is null || !ValidId(model.Id) || !reservedModels.Add(model.Id) ||
                !ValidName(model.Name) || model.Variant is not (H510 or Generic)))
            throw new InvalidDataException("O catálogo contém identificadores, nomes, cores ou modelos inválidos.");
        return new(colors.Select(color => color with
        {
            Name = color.Name.Trim(), Shell = color.Shell.ToUpperInvariant(), Accent = color.Accent.ToUpperInvariant()
        }).ToArray(), models.Select(model => model with { Name = model.Name.Trim() }).ToArray());
    }
}
