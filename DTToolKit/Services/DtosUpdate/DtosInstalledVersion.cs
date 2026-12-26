#nullable enable

using Microsoft.Extensions.DependencyInjection;
using DTToolKit.Models;
using DTToolKit.Utils;
using System;

namespace DTToolKit.Services.DtosUpdate
{
    /// <summary>
    /// Single entry point for reading the installed DTOS playbook version.
    /// Source: AME/OEM playbook metadata via <see cref="ISystemInformationService"/>,
    /// gated by <see cref="CompatibilityHelper.IsDtosCompatible"/> OEM markers
    /// (Manufacturer=Maikeru, Model=DTOS 10 or DTOS 11, SupportURL=https://dynamictweaks.netlify.app/).
    /// </summary>
    public static class DtosInstalledVersion
    {
        public static string? GetInstalledDTOSVersion()
        {
            try
            {
                if (!CompatibilityHelper.IsDtosCompatible())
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

            return DtosSemVer.NormalizeDisplay(playbook.Version);
        }
    }
}
