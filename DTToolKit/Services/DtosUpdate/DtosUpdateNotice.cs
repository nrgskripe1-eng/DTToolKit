#nullable enable

using System;
using System.Globalization;

namespace DTToolKit.Services.DtosUpdate
{
    /// <summary>
    /// Presentation model for the DTOS update InfoBar. Contains only what the notice shows.
    /// </summary>
    public sealed record DtosUpdateNoticeModel(
        string Title,
        string BodyLine,
        string? PublishedLine,
        string ViewReleaseLabel,
        string RemindLaterLabel,
        string SkipVersionLabel)
    {
        public bool HasPublishedLine => !string.IsNullOrWhiteSpace(PublishedLine);
    }

    public static class DtosUpdateNotice
    {
        public static DtosUpdateNoticeModel Create(
            string latestVersion,
            string installedVersion,
            DateTimeOffset? publishedAtUtc,
            Func<string, string> getString,
            CultureInfo? culture = null)
        {
            ArgumentNullException.ThrowIfNull(getString);
            culture ??= CultureInfo.CurrentCulture;

            string title = getString("DtosUpdate_Title");
            string body = string.Format(
                culture,
                getString("DtosUpdate_Body"),
                latestVersion,
                installedVersion);

            string? publishedLine = null;
            if (publishedAtUtc is DateTimeOffset published)
            {
                string shortDate = published.ToLocalTime().ToString("MMM d, yyyy", culture);
                publishedLine = string.Format(
                    culture,
                    getString("DtosUpdate_Published"),
                    shortDate);
            }

            return new DtosUpdateNoticeModel(
                title,
                body,
                publishedLine,
                getString("DtosUpdate_ViewRelease"),
                getString("DtosUpdate_RemindLater"),
                getString("DtosUpdate_SkipVersion"));
        }
    }
}
