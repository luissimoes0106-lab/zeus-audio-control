using System.IO;
using System.Security.Cryptography;

namespace ZeusAudioControl;

internal static class UpdateFiles
{
    public const long MaximumPackage = 256L * 1024 * 1024;
    public static readonly string[] Settings = ["devices.json", "studio.json", "eq.json", "aliases.json", "preferences.json", "intelligence.json", "session.json", "theme.txt", "update-check.txt"];

    public static string HashFor(string manifest, string name)
    {
        var matching = manifest.Split('\n').Select(line => line.TrimEnd('\r').Split(' ', 2))
            .Where(fields => fields.Length == 2 && fields[1].TrimStart(' ', '*') == name).ToArray();
        if (matching.Length != 1 || matching[0][0].Length != 64 || !matching[0][0].All(Uri.IsHexDigit))
            throw new InvalidDataException("Missing, duplicate or invalid SHA-256 entry.");
        return matching[0][0];
    }

    public static async Task<string> CopyVerified(Stream stream, string file, string hash, long maximum, CancellationToken token, Action<long>? progress = null)
    {
        var temporary = file + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var destination = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                var buffer = new byte[65536];
                long total = 0;
                int count;
                while ((count = await stream.ReadAsync(buffer, token)) != 0)
                {
                    total += count;
                    if (total > maximum) throw new InvalidDataException("Package exceeds the size limit.");
                    digest.AppendData(buffer, 0, count);
                    await destination.WriteAsync(buffer.AsMemory(0, count), token);
                    progress?.Invoke(total);
                }
            }
            if (!string.Equals(Convert.ToHexString(digest.GetHashAndReset()), hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SHA-256 mismatch.");
            token.ThrowIfCancellationRequested();
            File.Move(temporary, file);
            return file;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private const string ExecutableName = "ZeusAudioControl.exe";
    private const string ProfilePrefix = "Profiles/";
    private const long MaximumSettingsFile = 65536;

    private static bool IsProfileEntry(string name)
    {
        if (!name.StartsWith(ProfilePrefix, StringComparison.Ordinal)) return false;
        var file = name[ProfilePrefix.Length..];
        return file.Length is > 5 and <= 75 && file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
            file.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !file.Contains('/') && !file.Contains('\\') && !file.Contains(':');
    }

    private static long FileLimit(string name) => name == ExecutableName ? MaximumPackage : MaximumSettingsFile;

    public static async Task Backup(string? executable, string settingsPath, string destination, CancellationToken token)
    {
        var profilesPath = Path.Combine(settingsPath, "Profiles");
        var profiles = Directory.Exists(profilesPath)
            ? Directory.EnumerateFiles(profilesPath, "*.json").Select(file => ProfilePrefix + Path.GetFileName(file)).Where(IsProfileEntry)
            : [];
        var settings = Settings.Concat(profiles);
        var files = executable is null ? settings : settings.Prepend(ExecutableName);
        var staging = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        Directory.CreateDirectory(staging);
        try
        {
            var manifest = new List<string>();
            foreach (var name in files)
            {
                var source = name == ExecutableName ? executable! : Path.Combine(settingsPath, name);
                if (!File.Exists(source)) continue;
                await using var data = File.OpenRead(source);
                if (data.Length > FileLimit(name)) throw new InvalidDataException("Backup file exceeds the size limit.");
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(data, token));
                data.Position = 0;
                var target = Path.Combine(staging, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await CopyVerified(data, target, hash, FileLimit(name), token);
                manifest.Add($"{hash}  {name}");
            }
            if (manifest.Count == 0) throw new InvalidDataException("No ZEUS settings were available to back up.");
            await File.WriteAllLinesAsync(Path.Combine(staging, "SHA256SUMS.txt"), manifest, token);
            Directory.Move(staging, destination);
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }

    public static async Task Recover(string backup, string destination, CancellationToken token, bool includeExecutable = true)
    {
        var manifestPath = Path.Combine(backup, "SHA256SUMS.txt");
        if (new FileInfo(manifestPath).Length > 1024 * 1024)
            throw new InvalidDataException("The backup manifest is too large.");
        var manifest = await File.ReadAllTextAsync(manifestPath, token);
        var listed = manifest.Split('\n').Select(line => line.TrimEnd('\r').Split(' ', 2))
            .Where(fields => fields.Length == 2).Select(fields => fields[1].TrimStart(' ', '*')).ToArray();
        var settings = Settings.Where(listed.Contains).Concat(listed.Where(IsProfileEntry));
        var files = (includeExecutable ? settings.Prepend(ExecutableName) : settings).ToArray();
        if (files.Length == 0) throw new InvalidDataException("The backup contains no ZEUS settings.");
        var staging = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        Directory.CreateDirectory(staging);
        try
        {
            foreach (var name in files)
            {
                var file = Path.Combine(backup, name);
                var target = Path.Combine(staging, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await using var data = File.OpenRead(file);
                await CopyVerified(data, target, HashFor(manifest, name), FileLimit(name), token);
            }
            Directory.Move(staging, destination);
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }
}
