#nullable enable

using System;
using System.Reflection;
using DTToolKit.Services.DtosUpdate;

namespace DTToolKit.Services.DTToolKitUpdate
{
    /// <summary>
    /// Installed DTToolKit version = the running assembly version.
    /// </summary>
    public static class DTToolKitInstalledVersion
    {
        public static string? GetInstalledDTToolKitVersion()
        {
            try
            {
                Version? version = Assembly.GetExecutingAssembly().GetName().Version;
                return version is null ? null : DtosSemVer.NormalizeDisplay(version.ToString());
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "DTToolKit installed version could not be read.");
                return null;
            }
        }
    }
}
