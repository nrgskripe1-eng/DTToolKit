#nullable enable

namespace DTToolKit.Services.DTToolKitUpdate
{
    /// <summary>
    /// Single source of truth for DTToolKit GitHub release checks.
    /// </summary>
    public static class DTToolKitUpdateConstants
    {
        public const string GithubOwner = "Unconfigured";
        public const string GithubRepo = "DTToolKit";

        public const string ReleasesApiUrl =
            "https://api.github.com/repos/" + GithubOwner + "/" + GithubRepo + "/releases/latest";

        /// <summary>
        /// Fixed releases list page. Never a /tag/ or /latest redirect URL.
        /// </summary>
        public const string ReleasesPageUrl =
            "https://github.com/unconfigured/dttoolkit/releases";

        public const string ReleasesPathPrefix =
            "/unconfigured/dttoolkit/releases";

        public const int CheckIntervalHours = 24;
        public const int RequestTimeoutSeconds = 10;
        public const int SnoozeDays = 3;

        public const string UserAgent = "DTToolKit";
        public const string AcceptHeader = "application/vnd.github+json";
        public const string ApiVersionHeader = "2022-11-28";
    }
}
