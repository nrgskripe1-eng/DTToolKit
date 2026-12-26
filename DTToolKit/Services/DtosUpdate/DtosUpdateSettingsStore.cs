#nullable enable

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DTToolKit.Services.DtosUpdate
{
    public sealed class DtosCachedRelease
    {
        public string Version { get; set; } = string.Empty;
        public string HtmlUrl { get; set; } = string.Empty;
        public DateTimeOffset? PublishedAtUtc { get; set; }
    }

    public sealed class DtosUpdateSettingsDocument
    {
        public bool Enabled { get; set; } = true;
        public DateTimeOffset? LastSuccessfulCheckUtc { get; set; }
        public string? ETag { get; set; }
        public DtosCachedRelease? CachedRelease { get; set; }
        public string? SkippedVersion { get; set; }
        public string? SnoozedVersion { get; set; }
        public DateTimeOffset? SnoozeUntilUtc { get; set; }
        public DateTimeOffset? RateLimitRetryAfterUtc { get; set; }
    }

    public sealed class DtosUpdateSettingsStore
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly object _lock = new();
        private readonly string _settingsPath;
        private DtosUpdateSettingsDocument _document;

        public DtosUpdateSettingsStore(string? settingsPath = null)
        {
            _settingsPath = settingsPath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DTToolKit",
                "dtos-update-settings.json");
            _document = Load();
        }

        public DtosUpdateSettingsDocument Snapshot()
        {
            lock (_lock)
            {
                return Clone(_document);
            }
        }

        public bool IsEnabled
        {
            get
            {
                lock (_lock)
                {
                    return _document.Enabled;
                }
            }
            set
            {
                lock (_lock)
                {
                    _document.Enabled = value;
                    SaveUnlocked();
                }
            }
        }

        public void MarkSuccessfulCheck(DateTimeOffset utcNow, string? etag, DtosCachedRelease? release)
        {
            lock (_lock)
            {
                _document.LastSuccessfulCheckUtc = utcNow;
                if (!string.IsNullOrWhiteSpace(etag))
                {
                    _document.ETag = etag;
                }

                if (release is not null)
                {
                    _document.CachedRelease = CloneRelease(release);
                }

                SaveUnlocked();
            }
        }

        public void SetRateLimitRetryAfter(DateTimeOffset retryAfterUtc)
        {
            lock (_lock)
            {
                _document.RateLimitRetryAfterUtc = retryAfterUtc;
                SaveUnlocked();
            }
        }

        public void ClearRateLimitRetryAfter()
        {
            lock (_lock)
            {
                _document.RateLimitRetryAfterUtc = null;
                SaveUnlocked();
            }
        }

        public void SkipVersion(string version)
        {
            lock (_lock)
            {
                _document.SkippedVersion = version;
                if (string.Equals(_document.SnoozedVersion, version, StringComparison.OrdinalIgnoreCase))
                {
                    _document.SnoozedVersion = null;
                    _document.SnoozeUntilUtc = null;
                }

                SaveUnlocked();
            }
        }

        public void SnoozeVersion(string version, DateTimeOffset untilUtc)
        {
            lock (_lock)
            {
                _document.SnoozedVersion = version;
                _document.SnoozeUntilUtc = untilUtc;
                SaveUnlocked();
            }
        }

        private DtosUpdateSettingsDocument Load()
        {
            try
            {
                if (!File.Exists(_settingsPath))
                {
                    return new DtosUpdateSettingsDocument();
                }

                string json = File.ReadAllText(_settingsPath);
                DtosUpdateSettingsDocument? document =
                    JsonSerializer.Deserialize<DtosUpdateSettingsDocument>(json, SerializerOptions);
                if (document is null)
                {
                    return new DtosUpdateSettingsDocument();
                }

                // Migrate legacy cached tag-pinned urls so they can never be opened.
                if (document.CachedRelease is not null)
                {
                    document.CachedRelease.HtmlUrl = DtosUpdateConstants.ReleasesPageUrl;
                }

                return document;
            }
            catch
            {
                return new DtosUpdateSettingsDocument();
            }
        }

        private void SaveUnlocked()
        {
            try
            {
                string? directory = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(
                    _settingsPath,
                    JsonSerializer.Serialize(_document, SerializerOptions));
            }
            catch
            {
                // Persistence failures must never crash the app.
            }
        }

        private static DtosUpdateSettingsDocument Clone(DtosUpdateSettingsDocument source) =>
            new()
            {
                Enabled = source.Enabled,
                LastSuccessfulCheckUtc = source.LastSuccessfulCheckUtc,
                ETag = source.ETag,
                CachedRelease = CloneRelease(source.CachedRelease),
                SkippedVersion = source.SkippedVersion,
                SnoozedVersion = source.SnoozedVersion,
                SnoozeUntilUtc = source.SnoozeUntilUtc,
                RateLimitRetryAfterUtc = source.RateLimitRetryAfterUtc
            };

        private static DtosCachedRelease? CloneRelease(DtosCachedRelease? source) =>
            source is null
                ? null
                : new DtosCachedRelease
                {
                    Version = source.Version,
                    HtmlUrl = DtosUpdateConstants.ReleasesPageUrl,
                    PublishedAtUtc = source.PublishedAtUtc
                };
    }
}
