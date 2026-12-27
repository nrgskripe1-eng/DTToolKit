#nullable enable

namespace DTToolKit.Services.DTToolKitUpdate
{
    /// <summary>
    /// Single source of truth for DTToolKit release checks.
    /// </summary>
    public static class DTToolKitUpdateConstants
    {
        // A DTToolKit release repository has not been configured yet. Do not
        // query the original project's API or accidentally offer its releases.
        public const string ReleasesApiUrl = "";

        /// <summary>
        /// Fixed releases list page. Never a /tag/ or /latest redirect URL.
        /// </summary>
        public const string ReleasesPageUrl =
            "https://github.com/nrgskripe1-eng/DTToolKit/releases";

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
