using System.IO;
using System.Security.Cryptography;

namespace ZeusAudioControl;

/// <summary>
/// Passo 1 (Proteção) da tela inicial de modos: antes de qualquer migração ou
/// mudança de formato, guarda uma cópia fiel dos dados salvos do usuário.
///
/// Garantias:
/// - Só lê os arquivos originais; nunca apaga, move ou reescreve um perfil salvo.
/// - Idempotente: se o backup desta versão já existe, ele não é tocado de novo
///   (nem sobrescrito), mesmo que os perfis mudem depois.
/// - A cópia é montada numa pasta temporária e só aparece pronta de uma vez
///   (Directory.Move), com manifesto SHA256SUMS.txt no mesmo formato do
///   backup manual de <see cref="UpdateFiles"/>.
/// </summary>
internal static class DataProtection
{
    /// <summary>Nome versionado do backup criado antes da tela de modos.</summary>
    public const string HomeModesBackupName = "pre-home-modes-v1";

    private const long MaximumFileBytes = 65536;

    public static string BackupDirectory(string settingsDirectory) =>
        Path.Combine(settingsDirectory, "Backups", HomeModesBackupName);

    /// <summary>
    /// Cria o backup de primeira abertura, se ainda não existir.
    /// Retorna o caminho do backup criado, ou null quando já existia
    /// (idempotente) ou quando ainda não há nenhum dado salvo para proteger.
    /// </summary>
    /// <param name="settingsDirectory">Pasta de dados atual (ex.: ...\ZeusAudioControl\Beta07).</param>
    /// <param name="legacyDirectories">
    /// Pastas antigas de onde a migração ainda pode copiar dados (ex.: Beta05 e a
    /// pasta pai). São copiadas para subpastas Legacy/&lt;nome&gt;, sem tocar nos originais.
    /// </param>
    public static string? EnsureFirstOpenBackup(string settingsDirectory, IEnumerable<string>? legacyDirectories = null)
    {
        var destination = BackupDirectory(settingsDirectory);
        if (Directory.Exists(destination))
            return null; // Já protegido nesta versão: nunca sobrescrever.

        var sources = Collect(settingsDirectory, prefix: "")
            .Concat((legacyDirectories ?? [])
                .Where(dir => !string.Equals(Path.GetFullPath(dir), Path.GetFullPath(settingsDirectory), StringComparison.OrdinalIgnoreCase))
                .SelectMany(dir => Collect(dir, prefix: "Legacy/" + Path.GetFileName(Path.TrimEndingDirectorySeparator(dir)) + "/")))
            .ToArray();
        if (sources.Length == 0)
            return null; // Instalação nova, sem dados salvos: nada a proteger.

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var staging = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        Directory.CreateDirectory(staging);
        try
        {
            var manifest = new List<string>();
            foreach (var (name, source) in sources)
            {
                var bytes = File.ReadAllBytes(source); // Somente leitura do original.
                if (bytes.Length > MaximumFileBytes)
                    throw new InvalidDataException($"Saved file exceeds the size limit: {name}");
                var hash = Convert.ToHexString(SHA256.HashData(bytes));
                var target = Path.Combine(staging, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                // CreateNew: jamais sobrescreve um arquivo já copiado.
                using (var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    stream.Write(bytes, 0, bytes.Length);
                manifest.Add($"{hash}  {name}");
            }
            File.WriteAllLines(Path.Combine(staging, "SHA256SUMS.txt"), manifest);
            File.WriteAllText(Path.Combine(staging, "backup-info.txt"),
                $"ZEUS backup before home modes screen ({HomeModesBackupName})\n" +
                $"Created (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}\n" +
                "Originals were only read, never modified. This backup is never overwritten.\n");
            if (Directory.Exists(destination))
                return null; // Outra instância criou primeiro: manter o dela.
            Directory.Move(staging, destination);
            return destination;
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }

    private static IEnumerable<(string Name, string Source)> Collect(string directory, string prefix)
    {
        if (!Directory.Exists(directory)) yield break;
        foreach (var name in UpdateFiles.Settings)
        {
            var path = Path.Combine(directory, name);
            if (File.Exists(path)) yield return (prefix + name, path);
        }
        var profiles = Path.Combine(directory, "Profiles");
        if (!Directory.Exists(profiles)) yield break;
        foreach (var file in Directory.EnumerateFiles(profiles, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            yield return (prefix + "Profiles/" + Path.GetFileName(file), file);
    }
}
