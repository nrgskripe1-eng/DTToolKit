using DTToolKit.Stores;
using Microsoft.Extensions.DependencyInjection;

namespace DTToolKit.Services.ConfigurationSubMenu
{
    public class TweaksPerformanceSubMenu : IConfigurationSubMenu
    {
        private readonly ConfigurationStoreSubMenu _store;

        public TweaksPerformanceSubMenu(
            [FromKeyedServices("TweaksPerformanceSubMenu")] ConfigurationStoreSubMenu store)
        {
            _store = store;
        }
    }
}
