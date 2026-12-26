#nullable enable

using System;

namespace DTToolKit.Services.DTToolKitUpdate
{
    public static class DTToolKitReleaseUrl
    {
        /// <summary>
        /// Always returns the fixed DTToolKit releases list URL.
        /// API/cached <c>html_url</c> values (including tag-pinned pages) are ignored.
        /// </summary>
        public static string ResolveSafeOpenUrl(string? htmlUrl = null)
        {
            _ = htmlUrl;
            string constant = DTToolKitUpdateConstants.ReleasesPageUrl;
            if (TryValidateReleaseUrl(constant, out string? validated) && validated is not null)
            {
                return validated;
            }

            return constant;
        }

        public static bool TryValidateReleaseUrl(string? htmlUrl, out string? validated)
        {
            validated = null;
            if (!Uri.TryCreate(htmlUrl, UriKind.Absolute, out Uri? uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string path = uri.AbsolutePath.TrimEnd('/');
            if (!path.Equals(
                    DTToolKitUpdateConstants.ReleasesPathPrefix,
                    StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith(
                    DTToolKitUpdateConstants.ReleasesPathPrefix + "/",
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            validated = DTToolKitUpdateConstants.ReleasesPageUrl;
            return true;
        }
    }
}
