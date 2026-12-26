using DTToolKit.Services.ConfigurationServices;
using DTToolKit.Stores;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;

namespace DTToolKit.Services.ConfigurationSubMenu
{
    internal class ServicesSubMenu : IConfigurationSubMenu
    {

        private readonly ConfigurationStoreSubMenu _servicesSubMenu;

        public ServicesSubMenu(
            [FromKeyedServices("ServicesSubMenu")] ConfigurationStoreSubMenu servicesSubMenu)
        {
            _servicesSubMenu = servicesSubMenu;
        }
    }
}
