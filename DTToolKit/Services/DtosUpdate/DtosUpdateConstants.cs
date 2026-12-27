#nullable enable

namespace DTToolKit.Services.DTOSUpdate
{
    /// <summary>
    /// Single source of truth for DTOS release checks.
    /// </summary>
    public static class DTOSUpdateConstants
    {
        // Keep release checks off until a Dynamic Tweaks release feed is
        // configured. Never query the former project's releases.
        public const string ReleasesApiUrl = "";

        /// <summary>
        /// Fixed releases list page. Never a /tag/ or /latest redirect URL.
        /// </summary>
        public const string ReleasesPageUrl =
            "https://dynamictweaks.netlify.app/";

        /// <summary>
        /// Kept for callers that still reference the old name; same as <see cref="ReleasesPageUrl"/>.
        /// </summary>
        public const string ReleasesLatestPageUrl = ReleasesPageUrl;

        public const string ReleasesPathPrefix =
            "/";

        public const int CheckIntervalHours = 24;
        public const int RequestTimeoutSeconds = 10;
        public const int SnoozeDays = 3;

        public const string UserAgent = "DTToolKit";
        public const string AcceptHeader = "application/vnd.github+json";
        public const string ApiVersionHeader = "2022-11-28";
    }
}
