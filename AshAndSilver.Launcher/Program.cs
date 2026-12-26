using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace AshAndSilver.Launcher;

public sealed record ReleaseManifest(
    string Version,
    string DownloadUrl,
    string Sha256,
    string? EntryExe);

public static class Program
{
    private const string ManifestUrl =
        "https://github.com/TugberkAlp/AshAndSilver/releases/latest/download/manifest.json";

    private static readonly string[] PreservedFiles =
    [
        "host_steam_id.txt",
        "settings.json"
    ];

    public static async Task<int> Main()
    {
        string baseDir = AppContext.BaseDirectory;
        string gameDir = Path.Combine(baseDir, "game");
        string localVersionPath = Path.Combine(baseDir, "launcher_version.json");
        string entryExe = "AshAndSilverGame.exe";

        Directory.CreateDirectory(gameDir);

        string localVersion = ReadLocalVersion(localVersionPath);
        Console.WriteLine($"Mevcut surum: {localVersion}");
        Console.WriteLine("Guncelleme kontrol ediliyor...");

        ReleaseManifest? manifest = await TryFetchManifestAsync();

        if (manifest is not null)
        {
            if (!string.IsNullOrWhiteSpace(manifest.EntryExe))
            {
                entryExe = manifest.EntryExe;
            }

            bool hasGameExe = File.Exists(Path.Combine(gameDir, entryExe));
            bool needsUpdate = !hasGameExe ||
                               !string.Equals(manifest.Version, localVersion, StringComparison.OrdinalIgnoreCase);

            if (needsUpdate)
            {
                Console.WriteLine($"Yeni surum indiriliyor: {manifest.Version}");
                string tempZip = Path.Combine(Path.GetTempPath(), $"AshAndSilver_{manifest.Version}_{Guid.NewGuid():N}.zip");
                string stagingDir = Path.Combine(Path.GetTempPath(), $"AshAndSilver_stage_{Guid.NewGuid():N}");

                try
                {
                    await DownloadWithProgressAsync(manifest.DownloadUrl, tempZip);

                    if (!string.IsNullOrWhiteSpace(manifest.Sha256) &&
                        !VerifySha256(tempZip, manifest.Sha256))
                    {
                        Console.WriteLine("HATA: SHA-256 dogrulamasi basarisiz. Guncelleme iptal edildi.");
                    }
                    else
                    {
                        Directory.CreateDirectory(stagingDir);
                        ZipFile.ExtractToDirectory(tempZip, stagingDir, overwriteFiles: true);

                        // ZIP icinde tek bir alt klasor varsa (ornegin publish_game/) icerigini yukari al
                        string sourceDir = UnwrapSingleRootFolderIfNeeded(stagingDir, entryExe);

                        Dictionary<string, byte[]> backups = BackupUserFiles(gameDir);
                        CopyDirectoryRecursive(sourceDir, gameDir);
                        RestoreUserFiles(gameDir, backups);

                        File.WriteAllText(
                            localVersionPath,
                            JsonSerializer.Serialize(new { version = manifest.Version }, new JsonSerializerOptions { WriteIndented = true }));

                        Console.WriteLine("Guncelleme tamamlandi.");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Guncelleme hatasi: {ex.Message}");
                }
                finally
                {
                    if (File.Exists(tempZip)) File.Delete(tempZip);
                    if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, recursive: true);
                }
            }
            else
            {
                Console.WriteLine("Oyun guncel.");
            }
        }
        else
        {
            Console.WriteLine("GitHub'a ulasilamadi, mevcut kurulum aciliyor.");
        }

        string exePath = Path.Combine(gameDir, entryExe);
        if (!File.Exists(exePath))
        {
            Console.WriteLine($"Oyun bulunamadi: {exePath}");
            Console.WriteLine("Cikmak icin bir tusa bas...");
            Console.ReadKey();
            return 1;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = gameDir,
            UseShellExecute = true
        });

        return 0;
    }

    private static string ReadLocalVersion(string path)
    {
        if (!File.Exists(path)) return "0.0.0";
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty("version", out JsonElement v)
                ? v.GetString() ?? "0.0.0"
                : "0.0.0";
        }
        catch
        {
            return "0.0.0";
        }
    }

    private static async Task<ReleaseManifest?> TryFetchManifestAsync()
    {
        try
        {
            using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("AshAndSilverLauncher/1.0");
            return await http.GetFromJsonAsync<ReleaseManifest>(ManifestUrl);
        }
        catch
        {
            return null;
        }
    }

    private static async Task DownloadWithProgressAsync(string url, string destinationPath)
    {
        using HttpClient http = new() { Timeout = TimeSpan.FromMinutes(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AshAndSilverLauncher/1.0");

        using HttpResponseMessage response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        long? totalBytes = response.Content.Headers.ContentLength;
        await using Stream input = await response.Content.ReadAsStreamAsync();
        await using FileStream output = File.Create(destinationPath);

        byte[] buffer = new byte[81920];
        long readTotal = 0;
        int lastPercent = -1;
        int read;

        while ((read = await input.ReadAsync(buffer)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read));
            readTotal += read;

            if (totalBytes is > 0)
            {
                int percent = (int)((readTotal * 100) / totalBytes.Value);
                if (percent != lastPercent && percent % 5 == 0)
                {
                    lastPercent = percent;
                    Console.WriteLine($"Indiriliyor: %{percent} ({readTotal / 1024 / 1024} MB / {totalBytes.Value / 1024 / 1024} MB)");
                }
            }
        }
    }

    private static bool VerifySha256(string filePath, string expectedHex)
    {
        using SHA256 sha = SHA256.Create();
        using FileStream stream = File.OpenRead(filePath);
        string actual = Convert.ToHexString(sha.ComputeHash(stream));
        return string.Equals(actual, expectedHex.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string UnwrapSingleRootFolderIfNeeded(string stagingDir, string entryExe)
    {
        if (File.Exists(Path.Combine(stagingDir, entryExe)))
            return stagingDir;

        string[] subDirs = Directory.GetDirectories(stagingDir);
        if (subDirs.Length == 1 && File.Exists(Path.Combine(subDirs[0], entryExe)))
            return subDirs[0];

        return stagingDir;
    }

    private static Dictionary<string, byte[]> BackupUserFiles(string gameDir)
    {
        var backups = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (string relative in PreservedFiles)
        {
            string full = Path.Combine(gameDir, relative);
            if (File.Exists(full))
                backups[relative] = File.ReadAllBytes(full);
        }
        return backups;
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destinationDir)
    {
        foreach (string dir in Directory.GetDirectories(sourceDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(sourceDir, dir);
            Directory.CreateDirectory(Path.Combine(destinationDir, rel));
        }

        foreach (string file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(sourceDir, file);
            string target = Path.Combine(destinationDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static void RestoreUserFiles(string gameDir, Dictionary<string, byte[]> backups)
    {
        foreach (var (relative, bytes) in backups)
        {
            string full = Path.Combine(gameDir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
        }
    }
}