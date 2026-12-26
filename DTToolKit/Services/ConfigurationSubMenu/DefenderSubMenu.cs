using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DTToolKit.Stores;
using Microsoft.Extensions.DependencyInjection;

namespace DTToolKit.Services.ConfigurationSubMenu
{
    public class DefenderSubMenu : IConfigurationSubMenu
    {
        private readonly ConfigurationStore _defenderSubMenu;
        public DefenderSubMenu(
            [FromKeyedServices("DefenderSubMenu")] ConfigurationStore defenderSubMenu)
        {
            _defenderSubMenu = defenderSubMenu;
        }
    }
}
