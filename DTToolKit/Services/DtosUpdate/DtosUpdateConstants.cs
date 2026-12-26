#nullable enable

namespace DTToolKit.Services.DtosUpdate
{
    /// <summary>
    /// Single source of truth for DTOS GitHub release checks.
    /// </summary>
    public static class DtosUpdateConstants
    {
        // API paths keep the historical Unconfigured casing; page opens use the
        // fixed releases list URL (GitHub paths are case-insensitive).
        public const string GithubOwner = "Unconfigured";
        public const string GithubRepo = "DTOS";

        public const string ReleasesApiUrl =
            "https://api.github.com/repos/" + GithubOwner + "/" + GithubRepo + "/releases/latest";

        /// <summary>
        /// Fixed releases list page. Never a /tag/ or /latest redirect URL.
        /// </summary>
        public const string ReleasesPageUrl =
            "https://github.com/unconfigured/dtos/releases";

        /// <summary>
        /// Kept for callers that still reference the old name; same as <see cref="ReleasesPageUrl"/>.
        /// </summary>
        public const string ReleasesLatestPageUrl = ReleasesPageUrl;

        public const string ReleasesPathPrefix =
            "/unconfigured/dtos/releases";

        public const int CheckIntervalHours = 24;
        public const int RequestTimeoutSeconds = 10;
        public const int SnoozeDays = 3;

        public const string UserAgent = "DTToolKit";
        public const string AcceptHeader = "application/vnd.github+json";
        public const string ApiVersionHeader = "2022-11-28";
    }
}
