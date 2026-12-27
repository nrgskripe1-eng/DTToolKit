#nullable enable

using System;

namespace DTToolKit.Services.DTOSUpdate
{
    public static class DTOSReleaseUrl
    {
        /// <summary>
        /// Always returns the fixed DTOS releases list URL.
        /// API/cached <c>html_url</c> values (including tag-pinned pages) are ignored.
        /// </summary>
        public static string ResolveSafeOpenUrl(string? htmlUrl = null)
        {
            _ = htmlUrl;
            string constant = DTOSUpdateConstants.ReleasesPageUrl;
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

            if (!string.Equals(uri.Host, "dynamictweaks.netlify.app", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string path = uri.AbsolutePath.TrimEnd('/');
            if (!path.Equals("", StringComparison.Ordinal))
            {
                return false;
            }

            // Navigation always uses the list page, never a tag-specific path.
            validated = DTOSUpdateConstants.ReleasesPageUrl;
            return true;
        }
    }
}
