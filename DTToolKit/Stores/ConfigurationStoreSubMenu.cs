#nullable enable

using DTToolKit.Services.ConfigurationServices;
using System.Collections.Generic;


namespace DTToolKit.Stores
{
    public class ConfigurationStoreSubMenu
    {
        private List<string>? _configurationServices;

        public List<string>? ConfigurationStores
        {
            get
            {
                return _configurationServices;
            }
            set
            {
                _configurationServices = value;
            }
        }
    }
}
