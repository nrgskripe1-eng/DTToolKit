#nullable enable

using System;

namespace DTToolKit.Services.DTOSUpdate
{
    /// <summary>
    /// Pure update availability — never considers dismissed, snoozed, skipped, or session state.
    /// </summary>
    public enum DTOSUpdateAvailability
    {
        UpdateAvailable,
        UpToDate,
        Unknown,
        CheckFailed
    }

    public enum DTOSUpdateNotifyReason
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

    public static class DTOSUpdateDecision
    {
        /// <summary>
        /// Compares installed vs latest release only. Does not read dismiss/snooze/skip/session.
        /// </summary>
        public static DTOSUpdateAvailability GetUpdateStatus(
            string? installedVersion,
            DTOSCachedRelease? latestRelease)
        {
            if (string.IsNullOrWhiteSpace(installedVersion) ||
                !DTOSSemVer.TryParse(installedVersion, out _))
            {
                return DTOSUpdateAvailability.Unknown;
            }

            if (latestRelease is null ||
                string.IsNullOrWhiteSpace(latestRelease.Version) ||
                !DTOSSemVer.TryParse(latestRelease.Version, out _))
            {
                return DTOSUpdateAvailability.Unknown;
            }

            return DTOSSemVer.IsNewer(latestRelease.Version, installedVersion)
                ? DTOSUpdateAvailability.UpdateAvailable
                : DTOSUpdateAvailability.UpToDate;
        }

        /// <summary>
        /// Whether the in-app notice should appear. Applies dismiss/snooze/skip/session after
        /// <see cref="GetUpdateStatus"/>.
        /// </summary>
        public static bool ShouldShowNotice(
            string? installedVersion,
            DTOSCachedRelease? latest,
            DTOSUpdateSettingsDocument settings,
            DateTimeOffset utcNow,
            bool updatesEnabled,
            bool notifiedThisSession)
        {
            if (!updatesEnabled || notifiedThisSession)
            {
                return false;
            }

            if (GetUpdateStatus(installedVersion, latest) != DTOSUpdateAvailability.UpdateAvailable)
            {
                return false;
            }

            DTOSUpdateNotifyReason reason = ShouldNotify(
                installedVersion,
                latest,
                settings,
                utcNow,
                updatesEnabled);
            return reason == DTOSUpdateNotifyReason.Notify;
        }

        public static DTOSUpdateNotifyReason ShouldNotify(
            string? installedVersion,
            DTOSCachedRelease? latest,
            DTOSUpdateSettingsDocument settings,
            DateTimeOffset utcNow,
            bool updatesEnabled)
        {
            if (!updatesEnabled)
            {
                return DTOSUpdateNotifyReason.Disabled;
            }

            DTOSUpdateAvailability availability = GetUpdateStatus(installedVersion, latest);
            if (availability == DTOSUpdateAvailability.Unknown)
            {
                if (string.IsNullOrWhiteSpace(installedVersion) ||
                    !DTOSSemVer.TryParse(installedVersion, out _))
                {
                    return DTOSUpdateNotifyReason.InstalledUnknown;
                }

                return DTOSUpdateNotifyReason.LatestUnknown;
            }

            if (availability == DTOSUpdateAvailability.UpToDate)
            {
                return DTOSUpdateNotifyReason.NotNewer;
            }

            // availability == UpdateAvailable — apply skip / snooze only here.
            if (!string.IsNullOrWhiteSpace(settings.SkippedVersion) &&
                DTOSSemVer.CompareVersions(latest!.Version, settings.SkippedVersion) == 0)
            {
                return DTOSUpdateNotifyReason.SkippedVersion;
            }

            if (!string.IsNullOrWhiteSpace(settings.SnoozedVersion) &&
                DTOSSemVer.CompareVersions(latest!.Version, settings.SnoozedVersion) == 0 &&
                settings.SnoozeUntilUtc is DateTimeOffset snoozeUntil &&
                utcNow < snoozeUntil)
            {
                return DTOSUpdateNotifyReason.Snoozed;
            }

            return DTOSUpdateNotifyReason.Notify;
        }

        public static bool IsVersionSkipped(
            DTOSCachedRelease? latest,
            DTOSUpdateSettingsDocument settings) =>
            latest is not null &&
            !string.IsNullOrWhiteSpace(settings.SkippedVersion) &&
            DTOSSemVer.CompareVersions(latest.Version, settings.SkippedVersion) == 0;

        /// <summary>
        /// Formats Settings-row status text. "You're up to date" only when status is UpToDate.
        /// </summary>
        public static string FormatSettingsStatusText(
            DTOSUpdateAvailability status,
            string? installedVersion,
            DTOSCachedRelease? latest,
            bool isSkipped,
            Func<string, string> getString)
        {
            return status switch
            {
                DTOSUpdateAvailability.UpdateAvailable when latest is not null =>
                    FormatAvailable(installedVersion, latest.Version, isSkipped, getString),
                DTOSUpdateAvailability.UpToDate =>
                    getString("DTOSUpdate_UpToDate"),
                DTOSUpdateAvailability.CheckFailed =>
                    getString("DTOSUpdate_CouldNotCheck"),
                _ => getString("DTOSUpdate_VersionUnknown"),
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
                getString("DTOSUpdate_AvailableStatus"),
                latestVersion,
                installed);
            if (isSkipped)
            {
                text += " " + getString("DTOSUpdate_SkippedMarker");
            }

            return text;
        }

        public static bool IsWithinCheckInterval(
            DateTimeOffset? lastSuccessfulCheckUtc,
            DateTimeOffset utcNow,
            int intervalHours = DTOSUpdateConstants.CheckIntervalHours)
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
