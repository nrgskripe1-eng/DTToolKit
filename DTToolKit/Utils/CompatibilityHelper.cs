#nullable enable

using DTToolKit.Services;
using System;

namespace DTToolKit.Utils
{
    public static class CompatibilityHelper
    {
        /// <summary>DTOS / DTToolKit floor: Windows 10 2004 (build 19041).</summary>
        public const int MinimumWindowsBuild = WindowsVersionService.MinimumSupportedBuild;
        public const string DtosReleasesUrl = CommunityLinks.DtosReleasesUrl;

        private const string OemInformationPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation";
        private const string DtosOemManufacturer = "Maikeru";

        // DTOS OEM Model: DTOS 10 (Win10), DTOS 11 (Win11), or full name.
        private static readonly string[] DtosOemModels = ["DTOS 10", "DTOS 11"];

        // Written by the DTOS playbook as OEMInformation\SupportURL.
        // Match the DTOS support site.
        private static readonly string[] DtosSupportUrls =
        [
            CommunityLinks.SupportUrl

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
        /// Model = DTOS 10, DTOS 11, or DTOS; Manufacturer = Maikeru;
        /// SupportURL = https://dynamictweaks.netlify.app/
        /// </summary>
        public static bool IsDtosCompatible()
        {
            string? model = ReadRegistryString(OemInformationPath, "Model");
            string? manufacturer = ReadRegistryString(OemInformationPath, "Manufacturer");
            string? supportUrl = ReadRegistryString(OemInformationPath, "SupportURL");

            return IsDtosModel(model)
                && IsRegistryMatch(manufacturer, DtosOemManufacturer)
                && IsDtosSupportUrl(supportUrl);
        }

        private static bool IsDtosModel(string? actual) =>
            !string.IsNullOrWhiteSpace(actual)
            && Array.Exists(
                DtosOemModels,
                expected => actual.Trim().Equals(expected, StringComparison.OrdinalIgnoreCase));

        private static bool IsDtosSupportUrl(string? actual)
        {
            if (string.IsNullOrWhiteSpace(actual))
            {
                return false;
            }

            string normalized = actual.Trim().TrimEnd('/');
            return Array.Exists(
                DtosSupportUrls,
                expected => normalized.Equals(expected.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsRegistryMatch(string? actual, string expected) =>
            !string.IsNullOrWhiteSpace(actual)
            && actual.Trim().Equals(expected, StringComparison.OrdinalIgnoreCase);

        private static string? ReadRegistryString(string keyPath, string valueName)
        {
            object? value = RegistryHelper.GetValue(keyPath, valueName);
            string? text = value?.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
    }
}
