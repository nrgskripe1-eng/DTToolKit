#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DTToolKit.Utils;

namespace DTToolKit.Commands.ConfigurationButtonsCommand
{
    internal class RepairWindowsComponentsCommand : AsyncCommandBase
    {
        protected override async Task ExecuteAsync(object? parameter)
        {
            await Task.Run(() => { ProcessHelper.StartShellExecute($@"{Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)}\DTToolKit\Scripts\Troubleshooting\Repair Windows Components.cmd"); });
        }
    }
}
