#nullable enable

using System;

namespace DTToolKit.Services.DtosUpdate
{
    /// <summary>
    /// Pure update availability — never considers dismissed, snoozed, skipped, or session state.
    /// </summary>
    public enum DtosUpdateAvailability
    {
        UpdateAvailable,
        UpToDate,
        Unknown,
        CheckFailed
    }

    public enum DtosUpdateNotifyReason
    {
        Notify,
        InstalledUnknown,
        LatestUnknown,
        NotNewer,
        DraftOrPrerelease,
        SkippedVersion,
        Snoozed,
        Disabled
    }

    public static class DtosUpdateDecision
    {
        /// <summary>
        /// Compares installed vs latest release only. Does not read dismiss/snooze/skip/session.
        /// </summary>
        public static DtosUpdateAvailability GetUpdateStatus(
            string? installedVersion,
            DtosCachedRelease? latestRelease)
        {
            if (string.IsNullOrWhiteSpace(installedVersion) ||
                !DtosSemVer.TryParse(installedVersion, out _))
            {
                return DtosUpdateAvailability.Unknown;
            }

            if (latestRelease is null ||
                string.IsNullOrWhiteSpace(latestRelease.Version) ||
                !DtosSemVer.TryParse(latestRelease.Version, out _))
            {
                return DtosUpdateAvailability.Unknown;
            }

            return DtosSemVer.IsNewer(latestRelease.Version, installedVersion)
                ? DtosUpdateAvailability.UpdateAvailable
                : DtosUpdateAvailability.UpToDate;
        }

        /// <summary>
        /// Whether the in-app notice should appear. Applies dismiss/snooze/skip/session after
        /// <see cref="GetUpdateStatus"/>.
        /// </summary>
        public static bool ShouldShowNotice(
            string? installedVersion,
            DtosCachedRelease? latest,
            DtosUpdateSettingsDocument settings,
            DateTimeOffset utcNow,
            bool updatesEnabled,
            bool notifiedThisSession)
        {
            if (!updatesEnabled || notifiedThisSession)
            {
                return false;
            }

            if (GetUpdateStatus(installedVersion, latest) != DtosUpdateAvailability.UpdateAvailable)
            {
                return false;
            }

            DtosUpdateNotifyReason reason = ShouldNotify(
                installedVersion,
                latest,
                settings,
                utcNow,
                updatesEnabled);
            return reason == DtosUpdateNotifyReason.Notify;
        }

        public static DtosUpdateNotifyReason ShouldNotify(
            string? installedVersion,
            DtosCachedRelease? latest,
            DtosUpdateSettingsDocument settings,
            DateTimeOffset utcNow,
            bool updatesEnabled)
        {
            if (!updatesEnabled)
            {
                return DtosUpdateNotifyReason.Disabled;
            }

            DtosUpdateAvailability availability = GetUpdateStatus(installedVersion, latest);
            if (availability == DtosUpdateAvailability.Unknown)
            {
                if (string.IsNullOrWhiteSpace(installedVersion) ||
                    !DtosSemVer.TryParse(installedVersion, out _))
                {
                    return DtosUpdateNotifyReason.InstalledUnknown;
                }

                return DtosUpdateNotifyReason.LatestUnknown;
            }

            if (availability == DtosUpdateAvailability.UpToDate)
            {
                return DtosUpdateNotifyReason.NotNewer;
            }

            // availability == UpdateAvailable — apply skip / snooze only here.
            if (!string.IsNullOrWhiteSpace(settings.SkippedVersion) &&
                DtosSemVer.CompareVersions(latest!.Version, settings.SkippedVersion) == 0)
            {
                return DtosUpdateNotifyReason.SkippedVersion;
            }

            if (!string.IsNullOrWhiteSpace(settings.SnoozedVersion) &&
                DtosSemVer.CompareVersions(latest!.Version, settings.SnoozedVersion) == 0 &&
                settings.SnoozeUntilUtc is DateTimeOffset snoozeUntil &&
                utcNow < snoozeUntil)
            {
                return DtosUpdateNotifyReason.Snoozed;
            }

            return DtosUpdateNotifyReason.Notify;
        }

        public static bool IsVersionSkipped(
            DtosCachedRelease? latest,
            DtosUpdateSettingsDocument settings) =>
            latest is not null &&
            !string.IsNullOrWhiteSpace(settings.SkippedVersion) &&
            DtosSemVer.CompareVersions(latest.Version, settings.SkippedVersion) == 0;

        /// <summary>
        /// Formats Settings-row status text. "You're up to date" only when status is UpToDate.
        /// </summary>
        public static string FormatSettingsStatusText(
            DtosUpdateAvailability status,
            string? installedVersion,
            DtosCachedRelease? latest,
            bool isSkipped,
            Func<string, string> getString)
        {
            return status switch
            {
                DtosUpdateAvailability.UpdateAvailable when latest is not null =>
                    FormatAvailable(installedVersion, latest.Version, isSkipped, getString),
                DtosUpdateAvailability.UpToDate =>
                    getString("DtosUpdate_UpToDate"),
                DtosUpdateAvailability.CheckFailed =>
                    getString("DtosUpdate_CouldNotCheck"),
                _ => getString("DtosUpdate_VersionUnknown"),
            };
        }

        private static string FormatAvailable(
            string? installedVersion,
            string latestVersion,
            bool isSkipped,
            Func<string, string> getString)
        {
            string installed = string.IsNullOrWhiteSpace(installedVersion) ? "?" : installedVersion.Trim();
            string text = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                getString("DtosUpdate_AvailableStatus"),
                latestVersion,
                installed);
            if (isSkipped)
            {
                text += " " + getString("DtosUpdate_SkippedMarker");
            }

            return text;
        }

        public static bool IsWithinCheckInterval(
            DateTimeOffset? lastSuccessfulCheckUtc,
            DateTimeOffset utcNow,
            int intervalHours = DtosUpdateConstants.CheckIntervalHours)
        {
            if (lastSuccessfulCheckUtc is null)
            {
                return false;
            }

            return utcNow - lastSuccessfulCheckUtc.Value < TimeSpan.FromHours(intervalHours);
        }

        public static bool IsRateLimited(
            DateTimeOffset? rateLimitRetryAfterUtc,
            DateTimeOffset utcNow) =>
            rateLimitRetryAfterUtc is DateTimeOffset retryAfter && utcNow < retryAfter;
    }
}
