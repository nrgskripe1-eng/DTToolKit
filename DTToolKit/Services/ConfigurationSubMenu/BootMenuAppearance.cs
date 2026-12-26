using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DTToolKit.Stores;
using Microsoft.Extensions.DependencyInjection;

namespace DTToolKit.Services.ConfigurationSubMenu
{
    public class BootMenuAppearance : IConfigurationSubMenu
    {
        private readonly ConfigurationStoreSubMenu _bootMenuAppearance;

        public BootMenuAppearance(
            [FromKeyedServices("BootMenuAppearance")] ConfigurationStoreSubMenu bootMenuAppearance)
        {
            _bootMenuAppearance = bootMenuAppearance;
        }
    }
}
