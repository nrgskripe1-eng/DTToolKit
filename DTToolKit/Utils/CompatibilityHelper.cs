#nullable enable

using DTToolKit.Services;
using System;

namespace DTToolKit.Utils
{
    public static class CompatibilityHelper
    {
        /// <summary>DTOS / DTToolKit floor: Windows 10 2004 (build 19041).</summary>
        public const int MinimumWindowsBuild = WindowsVersionService.MinimumSupportedBuild;
        public const string DTOSReleasesUrl = CommunityLinks.DTOSReleasesUrl;

        private const string OemInformationPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation";
        // Current DTOS installs use Maikeru; keep the previous value for older installs.
        private static readonly string[] DTOSOemManufacturers = ["Maikeru", "Dynamic Tweaks"];

        // DTOS OEM model identifiers used by Dynamic Tweaks releases.
        private static readonly string[] DTOSOemModels = ["DTOS 10", "DTOS 11", "DTOS"];

        // Written by the DTOS playbook as OEMInformation\SupportURL.
        // Accept the current dsc.gg invite plus the legacy discord.gg form.
        private static readonly string[] DTOSSupportUrls =
        [
            CommunityLinks.DiscordInviteUrl,
            "https://discord.gg/Mika"
        ];

        /// <summary>
        /// DTToolKit requires 64-bit Windows 10 2004 (build 19041) or newer,
        /// including Windows 10 22H2 and Windows 11. Uses the registry build,
        /// not ProductName / Environment.OSVersion.
        /// </summary>
        public static bool IsWindowsCompatible() =>
            Environment.Is64BitOperatingSystem && WindowsVersionService.IsSupported;

        /// <summary>
        /// DTToolKit requires a DTOS installation identified by the OEM
        /// registry markers written by the DTOS playbook:
        /// Model = DTOS 10, DTOS 11, or DTOS; Manufacturer = Maikeru or legacy Dynamic Tweaks;
        /// SupportURL = https://dsc.gg/Mika (or legacy discord.gg/Mika).
        /// </summary>
        public static bool IsDTOSCompatible()
        {
            string? model = ReadRegistryString(OemInformationPath, "Model");
            string? manufacturer = ReadRegistryString(OemInformationPath, "Manufacturer");
            string? supportUrl = ReadRegistryString(OemInformationPath, "SupportURL");

            return IsDTOSModel(model)
                && IsDTOSManufacturer(manufacturer)
                && IsDTOSSupportUrl(supportUrl);
        }

        private static bool IsDTOSModel(string? actual) =>
            !string.IsNullOrWhiteSpace(actual)
            && Array.Exists(
                DTOSOemModels,
                expected => actual.Trim().Equals(expected, StringComparison.OrdinalIgnoreCase));

        private static bool IsDTOSSupportUrl(string? actual)
        {
            if (string.IsNullOrWhiteSpace(actual))
            {
                return false;
            }

            string normalized = actual.Trim().TrimEnd('/');
            return Array.Exists(
                DTOSSupportUrls,
                expected => normalized.Equals(expected.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsDTOSManufacturer(string? actual) =>
            !string.IsNullOrWhiteSpace(actual)
            && Array.Exists(
                DTOSOemManufacturers,
                expected => actual.Trim().Equals(expected, StringComparison.OrdinalIgnoreCase));

        private static string? ReadRegistryString(string keyPath, string valueName)
        {
            object? value = RegistryHelper.GetValue(keyPath, valueName);
            string? text = value?.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
    }
}
