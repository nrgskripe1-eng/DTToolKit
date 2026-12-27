#nullable enable

using Microsoft.Extensions.DependencyInjection;
using DTToolKit.Models;
using DTToolKit.Utils;
using System;

namespace DTToolKit.Services.DTOSUpdate
{
    /// <summary>
    /// Single entry point for reading the installed DTOS playbook version.
    /// Source: AME/OEM playbook metadata via <see cref="ISystemInformationService"/>,
    /// gated by <see cref="CompatibilityHelper.IsDTOSCompatible"/> OEM markers
    /// (Manufacturer=Dynamic Tweaks, Model=DTOS 10|DTOS 11|DTOS, SupportURL=dynamictweaks.netlify.app).
    /// </summary>
    public static class DTOSInstalledVersion
    {
        public static string? GetInstalledDTOSVersion()
        {
            try
            {
                if (!CompatibilityHelper.IsDTOSCompatible())
                {
                    App.logger.Debug("DTOS update check skipped: DTOS OEM markers not detected.");
                    return null;
                }

                if (App._host?.Services is null)
                {
                    App.logger.Debug("DTOS update check skipped: host services unavailable.");
                    return null;
                }

                ISystemInformationService detector =
                    App._host.Services.GetRequiredService<ISystemInformationService>();
                PlaybookInformation playbook = detector.Detect().Playbook;
                return ResolveFromPlaybook(playbook);
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "DTOS installed version could not be read.");
                return null;
            }
        }

        /// <summary>
        /// Testable resolver used by unit tests and <see cref="GetInstalledDTOSVersion"/>.
        /// </summary>
        public static string? ResolveFromPlaybook(PlaybookInformation playbook)
        {
            if (playbook.Status != PlaybookDetectionStatus.Detected)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(playbook.Version))
            {
                return null;
            }

            return DTOSSemVer.NormalizeDisplay(playbook.Version);
        }
    }
}
