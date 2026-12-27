#nullable enable

using System.Threading.Tasks;
using DTToolKit.Utils;

namespace DTToolKit.Commands.ConfigurationButtonsCommand
{
    internal sealed class OpenSystemProtectionCommand : AsyncCommandBase
    {
        protected override async Task ExecuteAsync(object? parameter)
        {
            await Task.Run(() => ProcessHelper.StartShellExecute("SystemPropertiesProtection.exe"));
        }
    }
}