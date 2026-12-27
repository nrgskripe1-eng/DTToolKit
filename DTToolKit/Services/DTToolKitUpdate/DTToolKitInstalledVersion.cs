#nullable enable

using System;
using System.Reflection;
using DTToolKit.Services.DTOSUpdate;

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
                return version is null ? null : DTOSSemVer.NormalizeDisplay(version.ToString());
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "DTToolKit installed version could not be read.");
                return null;
            }
        }
    }
}
