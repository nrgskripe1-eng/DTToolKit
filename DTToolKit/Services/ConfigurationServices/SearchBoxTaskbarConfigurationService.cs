using DTToolKit.Stores;
using DTToolKit.Utils;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace DTToolKit.Services.ConfigurationServices
{
    /// <summary>
    /// DTOS hides the taskbar search box.
    /// Toggle on = search box shown; off = hidden (DTOS).
    /// </summary>
    internal class SearchBoxTaskbarConfigurationService : IConfigurationService
    {
        private const string KEY = @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Search";
        private const string VALUE = "SearchboxTaskbarMode";
        private readonly ConfigurationStore _store;

        public SearchBoxTaskbarConfigurationService(
            [FromKeyedServices("SearchBoxTaskbar")] ConfigurationStore store)
        {
            _store = store;
        }

        public void Disable()
        {
            RegistryHelper.SetValue(KEY, VALUE, 0, RegistryValueKind.DWord);
            CommandPromptHelper.RestartExplorer();
            _store.CurrentSetting = IsEnabled();
        }

        public void Enable()
        {
            RegistryHelper.SetValue(KEY, VALUE, 1, RegistryValueKind.DWord);
            CommandPromptHelper.RestartExplorer();
            _store.CurrentSetting = IsEnabled();
        }

        public bool IsEnabled() => !RegistryHelper.IsMatch(KEY, VALUE, 0);
    }
}
