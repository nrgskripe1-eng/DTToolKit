using DTToolKit.Stores;
using DTToolKit.Utils;
using Microsoft.Extensions.DependencyInjection;

namespace DTToolKit.Services.ConfigurationServices
{
    public class QuickAccessConfigurationService : IConfigurationService
    {
        private const string DTTOOLKIT_STORE_KEY_NAME = @"HKLM\SOFTWARE\DTToolKit\Services\QuickAccess";
        private const string STATE_VALUE_NAME = "state";

        private const string EXPLORER_KEY_NAME = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer";

        private const string HUB_MODE_VALUE_NAME = "HubMode";

        private readonly ConfigurationStore _quickAccessConfigurationStore;

        public QuickAccessConfigurationService(
            [FromKeyedServices("QuickAccess")] ConfigurationStore quickAccessConfigurationStore)
        {
            _quickAccessConfigurationStore = quickAccessConfigurationStore;
        }

        public void Disable()
        {
            RegistryHelper.SetValue(EXPLORER_KEY_NAME, HUB_MODE_VALUE_NAME, 1);
            RegistryHelper.SetValue(DTTOOLKIT_STORE_KEY_NAME, STATE_VALUE_NAME, 0);


            _quickAccessConfigurationStore.CurrentSetting = IsEnabled();
        }

        public void Enable()
        {
            RegistryHelper.DeleteValue(EXPLORER_KEY_NAME, HUB_MODE_VALUE_NAME);
            RegistryHelper.SetValue(DTTOOLKIT_STORE_KEY_NAME, STATE_VALUE_NAME, 1);

            _quickAccessConfigurationStore.CurrentSetting = IsEnabled();
        }

        public bool IsEnabled()
        {
            return !RegistryHelper.IsMatch(EXPLORER_KEY_NAME, HUB_MODE_VALUE_NAME, 1);
        }
    }
}
