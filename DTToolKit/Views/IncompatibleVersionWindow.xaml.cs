using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using DTToolKit.Services;
using DTToolKit.Utils;
using System;
using System.Runtime.InteropServices;
using WinUIEx;

namespace DTToolKit
{
    public enum IncompatibleVersionReason
    {
        Dtos,
        Windows
    }

    public sealed partial class IncompatibleVersionWindow : Window
    {
        public IncompatibleVersionWindow(IncompatibleVersionReason reason = IncompatibleVersionReason.Dtos)
        {
            WindowManager.Get(this).Width = 1250;
            WindowManager.Get(this).Height = 850;
            CenterWindowOnScreen();
            ExtendsContentIntoTitleBar = true;
            InitializeComponent();
            LoadText(reason);
            if (reason == IncompatibleVersionReason.Windows)
            {
                Activated += OnActivatedShowUnsupportedDialog;
            }
        }

        private async void OnActivatedShowUnsupportedDialog(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated)
            {
                return;
            }

            if (Content?.XamlRoot is null)
            {
                return;
            }

            Activated -= OnActivatedShowUnsupportedDialog;

            WindowsVersionInfo info = WindowsVersionService.Current;
            string detected = WindowsVersionService.FormatDetected(info);
            string required =
                "DTToolKit requires 64-bit Windows 10 version 2004 (build 19041) or newer, including Windows 10 22H2 and Windows 11.";

            ContentDialog dialog = new()
            {
                XamlRoot = Content.XamlRoot,
                Title = "Unsupported Windows version",
                Content = $"{detected}\r\n\r\n{required}",
                CloseButtonText = "OK",
                DefaultButton = ContentDialogButton.Close
            };

            try
            {
                await dialog.ShowAsync();
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to show unsupported Windows ContentDialog.");
            }
        }

        private void LoadText(IncompatibleVersionReason reason)
        {
            if (reason == IncompatibleVersionReason.Windows)
            {
                WindowsVersionInfo info = WindowsVersionService.Current;
                string detected = WindowsVersionService.FormatDetected(info);
                IncompatibleVer.Text =
                    $"This version of Windows is not supported by DTToolKit.\r\n{detected}\r\nDTToolKit requires 64-bit Windows 10 version 2004 (build 19041) or newer.";
                ReleasesLink.Content = CompatibilityHelper.DtosReleasesUrl;
                ReleasesLink.NavigateUri = new Uri(CompatibilityHelper.DtosReleasesUrl);
                return;
            }

            IncompatibleVer.Text = App.GetValueFromItemList("IncompatibleVer");
            ReleasesLink.Content = CompatibilityHelper.DtosReleasesUrl;
            ReleasesLink.NavigateUri = new Uri(CompatibilityHelper.DtosReleasesUrl);
        }

        private void CenterWindowOnScreen()
        {
            var screenWidth = GetSystemMetrics(SM_CXSCREEN);
            var screenHeight = GetSystemMetrics(SM_CYSCREEN);

            double centerX = (screenWidth - Bounds.Width) / 2;
            double centerY = (screenHeight - Bounds.Height) / 2;

            MoveAndResize(centerX, centerY, Bounds.Width, Bounds.Height);
        }

        private void MoveAndResize(double x, double y, double width, double height)
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            SetWindowPos(hwnd, IntPtr.Zero, (int)x, (int)y, (int)width, (int)height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
    }
}
