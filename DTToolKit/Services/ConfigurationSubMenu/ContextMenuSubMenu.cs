using DTToolKit.Services.ConfigurationServices;
using DTToolKit.Stores;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;

namespace DTToolKit.Services.ConfigurationSubMenu
{
    public class ContextMenuSubMenu : IConfigurationSubMenu
    {
        private readonly ConfigurationStoreSubMenu _contextMenuConfigurationSubMenu;

        public ContextMenuSubMenu(
            [FromKeyedServices("ContextMenuSubMenu")] ConfigurationStoreSubMenu contextMenuSubMenu)
        {
            _contextMenuConfigurationSubMenu = contextMenuSubMenu;
        }
    }
}
