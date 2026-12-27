#nullable enable

using System;
using System.Globalization;

namespace DTToolKit.Services.DTOSUpdate
{
    /// <summary>
    /// Presentation model for the DTOS update InfoBar. Contains only what the notice shows.
    /// </summary>
    public sealed record DTOSUpdateNoticeModel(
        string Title,
        string BodyLine,
        string? PublishedLine,
        string ViewReleaseLabel,
        string RemindLaterLabel,
        string SkipVersionLabel)
    {
        public bool HasPublishedLine => !string.IsNullOrWhiteSpace(PublishedLine);
    }

    public static class DTOSUpdateNotice
    {
        public static DTOSUpdateNoticeModel Create(
            string latestVersion,
            string installedVersion,
            DateTimeOffset? publishedAtUtc,
            Func<string, string> getString,
            CultureInfo? culture = null)
        {
            ArgumentNullException.ThrowIfNull(getString);
            culture ??= CultureInfo.CurrentCulture;

            string title = getString("DTOSUpdate_Title");
            string body = string.Format(
                culture,
                getString("DTOSUpdate_Body"),
                latestVersion,
                installedVersion);

            string? publishedLine = null;
            if (publishedAtUtc is DateTimeOffset published)
            {
                string shortDate = published.ToLocalTime().ToString("MMM d, yyyy", culture);
                publishedLine = string.Format(
                    culture,
                    getString("DTOSUpdate_Published"),
                    shortDate);
            }

            return new DTOSUpdateNoticeModel(
                title,
                body,
                publishedLine,
                getString("DTOSUpdate_ViewRelease"),
                getString("DTOSUpdate_RemindLater"),
                getString("DTOSUpdate_SkipVersion"));
        }
    }
}
