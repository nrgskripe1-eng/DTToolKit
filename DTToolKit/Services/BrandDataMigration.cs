#nullable enable
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;

namespace DTToolKit.Services;

internal static class BrandDataMigration
{
    private const string Current = @"SOFTWARE\DTToolKit";
    private const string Previous = @"SOFTWARE\SynToolkit";

    internal static void Run()
    {
        Attempt("machine settings", () => CopySettings(Registry.LocalMachine));
        Attempt("user settings", () => CopySettings(Registry.CurrentUser));
        Attempt("local files", () =>
        {
            using var key = Registry.CurrentUser.CreateSubKey(Current);
            if (key.GetValue("ImportedLocalDataV1") is int done && done == 1) return;
            CopyLocalData(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            key.SetValue("ImportedLocalDataV1", 1);
        });
        Attempt("profiles", () =>
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (string.IsNullOrWhiteSpace(root)) return;
            var result = LegacyProfileMigrationService.MigrateProfiles(
                root, Path.Combine(root, "Synergy", "Profiles"),
                root, Path.Combine(root, "DTToolKit", "Profiles"),
                Path.Combine(root, "DTToolKit", "MigrationState"), fromToolkit: true);
            if (result.Status == LegacyProfileMigrationStatus.Failed)
                App.logger.Warn($"Profile migration failed: {result.Error}");
            else if (result.Rejected > 0)
                App.logger.Warn($"Skipped {result.Rejected} invalid profile files.");
        });
    }

    private static void Attempt(string area, Action action)
    {
        try { action(); }
        catch (Exception ex) { App.logger.Warn(ex, $"Could not migrate {area}. Original data retained."); }
    }

    private static void CopySettings(RegistryKey hive)
    {
        using var source = hive.OpenSubKey(Previous);
        if (source == null) return;
        using var target = hive.CreateSubKey(Current);
        if (target.GetValue("ImportedSettingsV1") is int done && done == 1) return;
        CopyMissing(source, target, 0);
        target.SetValue("ImportedSettingsV1", 1);
    }

    private static void CopyMissing(RegistryKey source, RegistryKey target, int depth)
    {
        if (depth > 16) throw new InvalidDataException("Unexpected legacy key depth.");
        var existing = new HashSet<string>(target.GetValueNames(), StringComparer.OrdinalIgnoreCase);
        foreach (var name in source.GetValueNames())
        {
            if (existing.Contains(name) || (depth == 0 &&
                (name.Equals("Channel", StringComparison.OrdinalIgnoreCase) ||
                 name.Equals("Version", StringComparison.OrdinalIgnoreCase) ||
                 name.Equals("ImportedLocalDataV1", StringComparison.OrdinalIgnoreCase)))) continue;
            object? value = source.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value != null) target.SetValue(name, value, source.GetValueKind(name));
        }
        foreach (var child in source.GetSubKeyNames())
        {
            using var from = source.OpenSubKey(child);
            if (from == null) continue;
            using var to = target.CreateSubKey(child);
            CopyMissing(from, to, depth + 1);
        }
    }

    internal static void CopyLocalData(string root)
    {
        if (string.IsNullOrWhiteSpace(root)) return;
        string src = Path.Combine(root, "SynToolkit");
        string dst = Path.Combine(root, "DTToolKit");
        if (!Directory.Exists(src)) return;
        CheckDirectory(src);
        CheckDirectory(dst);
        foreach (var name in new[] { "audio-mixer-settings.json", "game-library.json",
            "nvidia-tweaks-backup.json", "NeedsAttentionIgnores.json", "seen-new-tabs.json",
            "previous-wallpaper.txt" })
            CopyFile(Path.Combine(src, name), Path.Combine(dst, name));
        foreach (var folder in new[] { "CustomWallpapers", "LockscreenImages", "GameIcons", "GameArtwork" })
        {
            var from = Path.Combine(src, folder);
            if (!Directory.Exists(from)) continue;
            CheckDirectory(from);
            var to = Path.Combine(dst, folder);
            CheckDirectory(to);
            foreach (string path in Directory.EnumerateFiles(from))
                if (Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".webp" or ".ico" or ".gif")
                    CopyFile(path, Path.Combine(to, Path.GetFileName(path)));
        }
    }

    private static void CheckDirectory(string path)
    {
        if ((Directory.CreateDirectory(path).Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Skipped redirected settings directory.");
    }

    private static void CopyFile(string from, string to)
    {
        if (!File.Exists(from) || File.Exists(to) ||
            (File.GetAttributes(from) & FileAttributes.ReparsePoint) != 0) return;
        string temporary = to + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.Copy(from, temporary, overwrite: false);
        try { File.Move(temporary, to, overwrite: false); }
        finally { File.Delete(temporary); }
    }
}

