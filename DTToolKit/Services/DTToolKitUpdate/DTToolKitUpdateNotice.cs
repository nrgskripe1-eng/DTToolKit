#nullable enable

using System;
using System.Globalization;

namespace DTToolKit.Services.DTToolKitUpdate
{
    public sealed record DTToolKitUpdateNoticeModel(
        string Title,
        string BodyLine,
        string? PublishedLine,
        string ViewReleaseLabel,
        string RemindLaterLabel,
        string SkipVersionLabel)
    {
        public bool HasPublishedLine => !string.IsNullOrWhiteSpace(PublishedLine);
    }

    public static class DTToolKitUpdateNotice
    {
        public static DTToolKitUpdateNoticeModel Create(
            string latestVersion,
            string installedVersion,
            DateTimeOffset? publishedAtUtc,
            Func<string, string> getString,
            CultureInfo? culture = null)
        {
            ArgumentNullException.ThrowIfNull(getString);
            culture ??= CultureInfo.CurrentCulture;

            string title = getString("DTToolKitUpdate_Title");
            string body = string.Format(
                culture,
                getString("DTToolKitUpdate_Body"),
                latestVersion,
                installedVersion);

            string? publishedLine = null;
            if (publishedAtUtc is DateTimeOffset published)
            {
                string shortDate = published.ToLocalTime().ToString("MMM d, yyyy", culture);
                publishedLine = string.Format(
                    culture,
                    getString("DTToolKitUpdate_Published"),
                    shortDate);
            }

            return new DTToolKitUpdateNoticeModel(
                title,
                body,
                publishedLine,
                getString("DTToolKitUpdate_ViewRelease"),
                getString("DTToolKitUpdate_RemindLater"),
                getString("DTToolKitUpdate_SkipVersion"));
        }
    }
}
