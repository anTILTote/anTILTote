using System.Text.Json;
using System.Text.Json.Serialization;
using AnTiltOte.Models;

namespace AnTiltOte.Engine;

/// <summary>
/// Atomic offline persistence for user settings (%LOCALAPPDATA%\anTILTote\config.json),
/// daily stats (stats.json), and optional donate_wallets.json alongside the executable.
/// </summary>
public sealed class ConfigStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string DataDirectory { get; }
    public string ConfigPath { get; }
    public string StatsPath { get; }
    public string AtestadosDirectory { get; }

    public ConfigStore(string? dataDirectoryOverride = null)
    {
        string baseDir = dataDirectoryOverride
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "anTILTote");

        DataDirectory = baseDir;
        ConfigPath = Path.Combine(baseDir, "config.json");
        StatsPath = Path.Combine(baseDir, "stats.json");
        AtestadosDirectory = Path.Combine(baseDir, "Atestados");
    }

    public AppConfig LoadConfig()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                AppConfig? parsed = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (parsed is not null)
                {
                    parsed.Sanitize();
                    return parsed;
                }
            }
        }
        catch
        {
            // Fall back to clean defaults if file is malformed.
        }

        AppConfig defaults = new();
        defaults.Sanitize();
        return defaults;
    }

    public void SaveConfig(AppConfig config)
    {
        config.Sanitize();
        WriteAtomicJson(ConfigPath, config);
    }

    public DailyStats LoadStats(DateOnly? todayOverride = null)
    {
        try
        {
            if (File.Exists(StatsPath))
            {
                string json = File.ReadAllText(StatsPath);
                DailyStats? parsed = JsonSerializer.Deserialize<DailyStats>(json, JsonOptions);
                if (parsed is not null)
                {
                    parsed.EnsureCurrentDate(todayOverride);
                    return parsed;
                }
            }
        }
        catch
        {
            // Fall back to fresh stats.
        }

        DailyStats fresh = new();
        fresh.EnsureCurrentDate(todayOverride);
        return fresh;
    }

    public void SaveStats(DailyStats stats)
    {
        stats.EnsureCurrentDate();
        WriteAtomicJson(StatsPath, stats);
    }

    public DonateWalletsConfig LoadDonateWallets(string? directoryOverride = null)
    {
        string searchDir = directoryOverride ?? AppContext.BaseDirectory;
        string path = Path.Combine(searchDir, "donate_wallets.json");
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                DonateWalletsConfig? parsed = JsonSerializer.Deserialize<DonateWalletsConfig>(json, JsonOptions);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
        }
        catch
        {
            // Ignore malformed optional file.
        }

        return DonateWalletsConfig.CreateDefaultTemplate();
    }

    public string ResolveWritableAtestadosDirectory()
    {
        // Prefer portable Atestados/ folder next to EXE if writable; otherwise %LOCALAPPDATA%\anTILTote\Atestados
        try
        {
            string portableDir = Path.Combine(AppContext.BaseDirectory, "Atestados");
            Directory.CreateDirectory(portableDir);
            string probe = Path.Combine(portableDir, ".writecheck");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return portableDir;
        }
        catch
        {
            Directory.CreateDirectory(AtestadosDirectory);
            return AtestadosDirectory;
        }
    }

    private static void WriteAtomicJson<T>(string destinationPath, T payload)
    {
        string? dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        string json = JsonSerializer.Serialize(payload, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, destinationPath, overwrite: true);
    }
}
