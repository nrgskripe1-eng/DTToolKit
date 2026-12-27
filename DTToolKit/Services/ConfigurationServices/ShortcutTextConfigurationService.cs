using DTToolKit.Stores;
using DTToolKit.Utils;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace DTToolKit.Services.ConfigurationServices
{
    public class ShortcutTextConfigurationService : IConfigurationService
    {
        private const string DTToolKit_STORE_KEY_NAME = @"HKLM\SOFTWARE\DTToolKit\Services\ShortcutText";
        private const string STATE_VALUE_NAME = "state";

        private const string EXPLORER_KEY_NAME = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\NamingTemplates";

        private const string SHORTCUT_NAME_TEMPLATE_VALUE_NAME = "ShortcutNameTemplate";

        private readonly ConfigurationStore _shortcutTextConfigurationStore;

        public ShortcutTextConfigurationService(
            [FromKeyedServices("ShortcutText")] ConfigurationStore shortcutTextConfigurationStore)
        {
            _shortcutTextConfigurationStore = shortcutTextConfigurationStore;
        }

        public void Disable()
        {
            RegistryHelper.SetValue(EXPLORER_KEY_NAME, SHORTCUT_NAME_TEMPLATE_VALUE_NAME, "\"%s.lnk\"");
            RegistryHelper.SetValue(DTToolKit_STORE_KEY_NAME, STATE_VALUE_NAME, 0);

            _shortcutTextConfigurationStore.CurrentSetting = IsEnabled();
        }

        public void Enable()
        {
            RegistryHelper.DeleteValue(EXPLORER_KEY_NAME, SHORTCUT_NAME_TEMPLATE_VALUE_NAME);
            RegistryHelper.SetValue(DTToolKit_STORE_KEY_NAME, STATE_VALUE_NAME, 1);

            _shortcutTextConfigurationStore.CurrentSetting = IsEnabled();
        }

        public bool IsEnabled()
        {
            return RegistryHelper.IsMatch(EXPLORER_KEY_NAME, SHORTCUT_NAME_TEMPLATE_VALUE_NAME, null);
        }
    }
}
