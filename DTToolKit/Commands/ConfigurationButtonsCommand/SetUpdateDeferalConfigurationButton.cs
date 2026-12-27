#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using DTToolKit.Utils;
using DTToolKit.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DTToolKit.Commands.ConfigurationButtonsCommand
{
    public class SetUpdateDeferralConfigurationButton : AsyncCommandBase
    {
        protected override async Task ExecuteAsync(object? parameter)
        {
            UpdateDeferralPage page = new UpdateDeferralPage();
            await Task.Run(() =>
            {
                // stupid hack idk why microsoft doesn't allow us to do a DispatcherQueue.EnqueueAsync
                // in things other than pages and whatnot
                return page.ShowUpdateDeferralPrompt();
            });
        }

        public static void SetUpdateDeferral(int featureDays, int qualityDays)
        {
            const string WINDOWS_UPDATE_KEY = "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate";
            
            RegistryHelper.SetValue(WINDOWS_UPDATE_KEY, "DeferFeatureUpdates", 1, Microsoft.Win32.RegistryValueKind.DWord);
            RegistryHelper.SetValue(WINDOWS_UPDATE_KEY, "DeferFeatureUpdatesPeriodInDays", featureDays, Microsoft.Win32.RegistryValueKind.DWord);

            RegistryHelper.SetValue(WINDOWS_UPDATE_KEY, "DeferQualityUpdates", 1, Microsoft.Win32.RegistryValueKind.DWord);
            RegistryHelper.SetValue(WINDOWS_UPDATE_KEY, "DeferQualityUpdatesPeriodInDays", qualityDays, Microsoft.Win32.RegistryValueKind.DWord);

            RegistryHelper.SetValue("HKLM\\SOFTWARE\\DTToolKit\\FeatureUpdateDeferrals", "state", 1, Microsoft.Win32.RegistryValueKind.DWord);
            RegistryHelper.SetValue("HKLM\\SOFTWARE\\DTToolKit\\FeatureUpdateDeferrals", "value", featureDays, Microsoft.Win32.RegistryValueKind.DWord);
                                                                                        
            RegistryHelper.SetValue("HKLM\\SOFTWARE\\DTToolKit\\QualityUpdateDeferrals", "state", 1, Microsoft.Win32.RegistryValueKind.DWord);
            RegistryHelper.SetValue("HKLM\\SOFTWARE\\DTToolKit\\QualityUpdateDeferrals", "value", qualityDays, Microsoft.Win32.RegistryValueKind.DWord);
        }
    }
}
