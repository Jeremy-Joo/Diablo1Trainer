using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace Diablo1Trainer.Engine;

public sealed class SaveFolderCandidate
{
    public string Label { get; init; } = "";
    public string Path { get; init; } = "";
    public int SaveCount { get; init; }

    public string DisplayText => $"{Label} ({SaveCount} saves) — {Path}";
}

public sealed class UserSettings
{
    public string Language { get; set; } = "ko";
    public string EngineRuleMode { get; set; } = "ORIG";
    public string LastSaveDirectory { get; set; } = "";
    public string LastSaveFilePath { get; set; } = "";
    public string LastLuaExportDirectory { get; set; } = "";
    public List<string> RecentSaveFolders { get; set; } = new();

    public static string SettingsFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Diablo1Trainer", "settings.json");

    public static UserSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
                var loaded = JsonSerializer.Deserialize<UserSettings>(json);
                if (loaded != null)
                {
                    loaded.RecentSaveFolders ??= new List<string>();
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults on corrupted config
        }
        return new UserSettings();
    }

    public void Save()
    {
        try
        {
            string? dir = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFilePath, json, Encoding.UTF8);
        }
        catch
        {
            // Non-fatal if settings path is read-only
        }
    }

    public void RememberSaveFolder(string? folder, string? filePath = null)
    {
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
        {
            string norm = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
            LastSaveDirectory = norm;
            RecentSaveFolders.RemoveAll(f => string.Equals(f, norm, StringComparison.OrdinalIgnoreCase));
            RecentSaveFolders.Insert(0, norm);
            if (RecentSaveFolders.Count > 8)
                RecentSaveFolders.RemoveRange(8, RecentSaveFolders.Count - 8);
        }
        if (!string.IsNullOrWhiteSpace(filePath))
            LastSaveFilePath = filePath;
        Save();
    }

    public void RememberLuaExportFolder(string? folder)
    {
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
        {
            LastLuaExportDirectory = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
            Save();
        }
    }

    /// <summary>
    /// Universal save-folder discovery that works on any Windows PC without hardcoded personal paths.
    /// </summary>
    public List<SaveFolderCandidate> DiscoverSaveFolders()
    {
        var results = new List<SaveFolderCandidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string label, string? path, bool allowEmpty = false)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
                if (!Directory.Exists(full) || !seen.Add(full)) return;
                int count = CountSaves(full);
                if (!allowEmpty && count == 0) return;
                results.Add(new SaveFolderCandidate { Label = label, Path = full, SaveCount = count });
            }
            catch
            {
                // Ignore inaccessible paths
            }
        }

        // 1. User's last used & recent folders (always shown if existing)
        if (!string.IsNullOrWhiteSpace(LastSaveDirectory))
            TryAdd("Last Used", LastSaveDirectory, allowEmpty: true);
        foreach (string recent in RecentSaveFolders)
            TryAdd("Recent", recent, allowEmpty: true);

        // 2. DevilutionX standard AppData / LocalAppData folders
        TryAdd("DevilutionX (AppData)", DevilutionXBridge.GetDefaultDataFolder(), allowEmpty: true);
        TryAdd("DevilutionX (LocalAppData)",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "diasurgical", "devilution"),
            allowEmpty: false);

        // 3. Running Diablo.exe / devilutionx.exe directories
        foreach (string procName in new[] { "Diablo", "devilutionx" })
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(procName))
                {
                    string? exeDir = Path.GetDirectoryName(p.MainModule?.FileName);
                    TryAdd($"Running {procName}", exeDir, allowEmpty: true);
                }
            }
            catch { }
        }

        // 4. Windows Registry (Original Diablo 1 & GOG Diablo)
        TryAdd("Diablo (Registry)", ReadRegistryPath(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Blizzard Entertainment\Diablo", "InstallPath"), allowEmpty: true);
        TryAdd("Diablo (Registry)", ReadRegistryPath(RegistryHive.CurrentUser, @"SOFTWARE\Blizzard Entertainment\Diablo", "InstallPath"), allowEmpty: true);
        TryAdd("Diablo GOG (Registry)", ReadRegistryPath(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\GOG.com\Games\1412601690", "path"), allowEmpty: true);

        // 5. Common standard install locations (only if they exist and contain saves or Diablo.exe)
        foreach (string common in new[]
        {
            @"C:\Diablo",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Diablo"),
            @"C:\GOG Games\Diablo",
            AppContext.BaseDirectory
        })
        {
            TryAdd("Auto-Detected", common, allowEmpty: false);
        }

        return results;
    }

    public string GetBestInitialSaveDirectory()
    {
        if (!string.IsNullOrWhiteSpace(LastSaveDirectory) && Directory.Exists(LastSaveDirectory))
            return LastSaveDirectory;

        string devx = DevilutionXBridge.GetDefaultDataFolder();
        if (Directory.Exists(devx))
            return devx;

        var discovered = DiscoverSaveFolders();
        if (discovered.Count > 0)
            return discovered[0].Path;

        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    private static int CountSaves(string dir)
    {
        try
        {
            return Directory.GetFiles(dir, "*.sv").Length + Directory.GetFiles(dir, "*.hsv").Length;
        }
        catch
        {
            return 0;
        }
    }

    private static string? ReadRegistryPath(RegistryHive hive, string subKey, string valueName)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            using var key = baseKey.OpenSubKey(subKey);
            return key?.GetValue(valueName) as string;
        }
        catch
        {
            return null;
        }
    }
}
