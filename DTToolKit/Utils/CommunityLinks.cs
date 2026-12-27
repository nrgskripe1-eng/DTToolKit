#nullable enable

using System;
using System.Threading.Tasks;
using Windows.System;

namespace DTToolKit.Utils
{
    /// <summary>
    /// Preferred repository for generic GitHub actions (clone / Settings bug report).
    /// Home repo tiles always open their own fixed URLs and ignore this preference.
    /// </summary>
    public enum PreferredGitHubRepository
    {
        DTToolKit = 0,
        DTOS = 1
    }

    /// <summary>
    /// Canonical community / repository URLs used across DTToolKit.
    /// </summary>
    public static class CommunityLinks
    {
        public const string DTOSRepoUrl = "https://dynamictweaks.netlify.app/";
        public const string DTToolKitRepoUrl = "https://dynamictweaks.netlify.app/";

        public const string DTOSBugTemplateUrl =
            "https://dynamictweaks.netlify.app/";

        public const string DTToolKitBugTemplateUrl =
            "https://dynamictweaks.netlify.app/";

        public const string DTOSReleasesUrl = "https://dynamictweaks.netlify.app/";
        public const string DTToolKitReleasesUrl = "https://dynamictweaks.netlify.app/";

        /// <summary>
        /// Obsolete name kept so older call sites compile; always the releases list page.
        /// </summary>
        public const string DTOSReleasesLatestUrl = DTOSReleasesUrl;

        public const string DiscordInviteUrl = "https://dynamictweaks.netlify.app/";
        public const string DynamicTweaksYouTubeUrl = "https://www.youtube.com/@DynamicTweaks";

        public static string GetRepositoryUrl(PreferredGitHubRepository repository) =>
            repository == PreferredGitHubRepository.DTOS ? DTOSRepoUrl : DTToolKitRepoUrl;

        public static string GetCloneCommand(PreferredGitHubRepository repository) =>
            "git clone " + GetRepositoryUrl(repository);

        public static string GetNewIssueUrl(PreferredGitHubRepository repository) =>
            repository == PreferredGitHubRepository.DTOS
                ? DTOSBugTemplateUrl
                : DTToolKitBugTemplateUrl;

        public static async Task LaunchUriAsync(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
            {
                App.logger.Warn("Refusing to launch an invalid community link: {Url}", url);
                return;
            }

            try
            {
                await Launcher.LaunchUriAsync(uri);
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Community link could not be opened: {Url}", url);
            }
        }

        public static Task LaunchPreferredRepositoryAsync() =>
            LaunchUriAsync(GetRepositoryUrl(PreferredGitHubRepositorySettings.Get()));

        public static Task LaunchPreferredNewIssueAsync() =>
            LaunchUriAsync(GetNewIssueUrl(PreferredGitHubRepositorySettings.Get()));
    }

    /// <summary>
    /// Persists the Settings "default GitHub repository" preference.
    /// Default is DTToolKit even though older builds linked DTOS.
    /// </summary>
    public static class PreferredGitHubRepositorySettings
    {
        private const string RegistryPath = @"HKLM\SOFTWARE\DTToolKit";
        private const string ValueName = "PreferredGitHubRepository";
        private const string DTOSKey = "DTOS";
        private const string DTToolKitKey = "DTToolKit";

        public static PreferredGitHubRepository Get()
        {
            try
            {
                object? value = RegistryHelper.GetValue(RegistryPath, ValueName);
                if (value is string text &&
                    text.Trim().Equals(DTOSKey, StringComparison.OrdinalIgnoreCase))
                {
                    return PreferredGitHubRepository.DTOS;
                }
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to read PreferredGitHubRepository; using DTToolKit default.");
            }

            return PreferredGitHubRepository.DTToolKit;
        }

        public static void Set(PreferredGitHubRepository repository)
        {
            string value = repository == PreferredGitHubRepository.DTOS ? DTOSKey : DTToolKitKey;
            RegistryHelper.SetValue(RegistryPath, ValueName, value, Microsoft.Win32.RegistryValueKind.String);
        }

        public static PreferredGitHubRepository Parse(string? key)
        {
            if (!string.IsNullOrWhiteSpace(key) &&
                key.Trim().Equals(DTOSKey, StringComparison.OrdinalIgnoreCase))
            {
                return PreferredGitHubRepository.DTOS;
            }

            return PreferredGitHubRepository.DTToolKit;
        }

        public static string ToStorageKey(PreferredGitHubRepository repository) =>
            repository == PreferredGitHubRepository.DTOS ? DTOSKey : DTToolKitKey;
    }
}
