#nullable enable

using System;
using DTToolKit.Services.DTOSUpdate;

namespace DTToolKit.Services.DTToolKitUpdate
{
    public enum DTToolKitUpdateAvailability
    {
        UpdateAvailable,
        UpToDate,
        Unknown,
        CheckFailed
    }

    public enum DTToolKitUpdateNotifyReason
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

    public static class DTToolKitUpdateDecision
    {
        public static DTToolKitUpdateAvailability GetUpdateStatus(
            string? installedVersion,
            DTToolKitCachedRelease? latestRelease)
        {
            if (string.IsNullOrWhiteSpace(installedVersion) ||
                !DTOSSemVer.TryParse(installedVersion, out _))
            {
                return DTToolKitUpdateAvailability.Unknown;
            }

            if (latestRelease is null ||
                string.IsNullOrWhiteSpace(latestRelease.Version) ||
                !DTOSSemVer.TryParse(latestRelease.Version, out _))
            {
                return DTToolKitUpdateAvailability.Unknown;
            }

            return DTToolKitVersionSync.IsUpdateAvailable(latestRelease.Version, installedVersion)
                ? DTToolKitUpdateAvailability.UpdateAvailable
                : DTToolKitUpdateAvailability.UpToDate;
        }

        public static bool ShouldShowNotice(
            string? installedVersion,
            DTToolKitCachedRelease? latest,
            DTToolKitUpdateSettingsDocument settings,
            DateTimeOffset utcNow,
            bool updatesEnabled,
            bool notifiedThisSession)
        {
            if (!updatesEnabled || notifiedThisSession)
            {
                return false;
            }

            if (GetUpdateStatus(installedVersion, latest) != DTToolKitUpdateAvailability.UpdateAvailable)
            {
                return false;
            }

            DTToolKitUpdateNotifyReason reason = ShouldNotify(
                installedVersion,
                latest,
                settings,
                utcNow,
                updatesEnabled);
            return reason == DTToolKitUpdateNotifyReason.Notify;
        }

        public static DTToolKitUpdateNotifyReason ShouldNotify(
            string? installedVersion,
            DTToolKitCachedRelease? latest,
            DTToolKitUpdateSettingsDocument settings,
            DateTimeOffset utcNow,
            bool updatesEnabled)
        {
            if (!updatesEnabled)
            {
                return DTToolKitUpdateNotifyReason.Disabled;
            }

            DTToolKitUpdateAvailability availability = GetUpdateStatus(installedVersion, latest);
            if (availability == DTToolKitUpdateAvailability.Unknown)
            {
                if (string.IsNullOrWhiteSpace(installedVersion) ||
                    !DTOSSemVer.TryParse(installedVersion, out _))
                {
                    return DTToolKitUpdateNotifyReason.InstalledUnknown;
                }

                return DTToolKitUpdateNotifyReason.LatestUnknown;
            }

            if (availability == DTToolKitUpdateAvailability.UpToDate)
            {
                return DTToolKitUpdateNotifyReason.NotNewer;
            }

            if (!string.IsNullOrWhiteSpace(settings.SkippedVersion) &&
                DTOSSemVer.CompareVersions(latest!.Version, settings.SkippedVersion) == 0)
            {
                return DTToolKitUpdateNotifyReason.SkippedVersion;
            }

            if (!string.IsNullOrWhiteSpace(settings.SnoozedVersion) &&
                DTOSSemVer.CompareVersions(latest!.Version, settings.SnoozedVersion) == 0 &&
                settings.SnoozeUntilUtc is DateTimeOffset snoozeUntil &&
                utcNow < snoozeUntil)
            {
                return DTToolKitUpdateNotifyReason.Snoozed;
            }

            return DTToolKitUpdateNotifyReason.Notify;
        }

        public static bool IsVersionSkipped(
            DTToolKitCachedRelease? latest,
            DTToolKitUpdateSettingsDocument settings) =>
            latest is not null &&
            !string.IsNullOrWhiteSpace(settings.SkippedVersion) &&
            DTOSSemVer.CompareVersions(latest.Version, settings.SkippedVersion) == 0;

        public static string FormatSettingsStatusText(
            DTToolKitUpdateAvailability status,
            string? installedVersion,
            DTToolKitCachedRelease? latest,
            bool isSkipped,
            Func<string, string> getString)
        {
            return status switch
            {
                DTToolKitUpdateAvailability.UpdateAvailable when latest is not null =>
                    FormatAvailable(installedVersion, latest.Version, isSkipped, getString),
                DTToolKitUpdateAvailability.UpToDate =>
                    getString("DTToolKitUpdate_UpToDate"),
                DTToolKitUpdateAvailability.CheckFailed =>
                    getString("DTToolKitUpdate_CouldNotCheck"),
                _ => getString("DTToolKitUpdate_CouldNotCheck"),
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
                getString("DTToolKitUpdate_AvailableStatus"),
                latestVersion,
                installed);
            if (isSkipped)
            {
                text += " " + getString("DTToolKitUpdate_SkippedMarker");
            }

            return text;
        }

        public static bool IsWithinCheckInterval(
            DateTimeOffset? lastSuccessfulCheckUtc,
            DateTimeOffset utcNow,
            int intervalHours = DTToolKitUpdateConstants.CheckIntervalHours)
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
