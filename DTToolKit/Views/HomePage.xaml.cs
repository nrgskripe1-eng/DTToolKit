#nullable enable

using DTToolKit.Services;
using DTToolKit.ViewModels;
using DTToolKit.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Foundation;

namespace DTToolKit.Views
{
    public sealed partial class HomePage : Page
    {
        private readonly HomePageViewModel _viewModel;
        private readonly IUserAccountInfoService _accountInfoService;
        private readonly RealtimeHardwareMonitorService _monitor = new();
        private readonly DispatcherTimer _timer = new();
        private readonly Storyboard _fanSpin = new();
        private bool _fanSpinStarted;
        private readonly List<double> _cpuHistory = new(60);
        private readonly List<double> _gpuHistory = new(60);

        public HomePage()
        {
            InitializeComponent();
            _viewModel = App._host.Services.GetRequiredService<HomePageViewModel>();
            _accountInfoService = App._host.Services.GetRequiredService<IUserAccountInfoService>();
            DataContext = _viewModel;

            UserAccountInfo placeholder = _accountInfoService.GetPlaceholder();
            WelcomeText.Text = $"Welcome back, {placeholder.DisplayName}";
            DesktopAccountHeader.SetAccountInfo(placeholder);
            _ = LoadDesktopAccountInfoAsync();

            var fanSpin = new DoubleAnimation
            {
                From = 0,
                To = 360,
                Duration = new Duration(TimeSpan.FromSeconds(1.6)),
                RepeatBehavior = RepeatBehavior.Forever
            };
            Storyboard.SetTarget(fanSpin, FanRotate);
            Storyboard.SetTargetProperty(fanSpin, "Angle");
            _fanSpin.Children.Add(fanSpin);

            string os = Environment.OSVersion.Version.Build >= 22000 ? "Windows 11" : "Windows 10";
            SystemSubText.Text = os;

            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += Timer_Tick;
            Loaded += (_, _) => { UpdateTelemetry(); _timer.Start(); };
            Unloaded += (_, _) =>
            {
                _timer.Stop();
                _fanSpin.Stop();
                _fanSpinStarted = false;
                _monitor.Dispose();
            };
        }

        private void Timer_Tick(object? sender, object e) => UpdateTelemetry();

        private async Task LoadDesktopAccountInfoAsync()
        {
            try
            {
                UserAccountInfo accountInfo = await _accountInfoService.GetCurrentUserAsync();
                WelcomeText.Text = $"Welcome back, {accountInfo.DisplayName}";
                DesktopAccountHeader.SetAccountInfo(accountInfo);
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to load the Overview account card.");
            }
        }

        private void ReadMore_Click(object sender, RoutedEventArgs e)
        {
            bool expanded = ReadMoreDetails.Visibility != Visibility.Visible;
            ReadMoreDetails.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            ReadMoreButton.Content = expanded ? "Read Less" : "Read More";
        }

        private void UpdateTelemetry()
        {
            var snap = _monitor.Sample();

            CpuTempText.Text = snap.CpuTempC.HasValue ? $"{snap.CpuTempC.Value:0}°C" : "N/A";
            CpuLoadText.Text = snap.CpuLoadPercent.HasValue ? $"{snap.CpuLoadPercent.Value:0}% load" : "--% load";

            GpuTempText.Text = snap.GpuTempC.HasValue ? $"{snap.GpuTempC.Value:0}°C" : "N/A";
            GpuLoadText.Text = snap.GpuLoadPercent.HasValue ? $"{snap.GpuLoadPercent.Value:0}% load" : "--% load";

            MemUsedText.Text = $"{snap.MemoryUsedGb:0.0}";
            MemTotalText.Text = $"/ {snap.MemoryTotalGb:0} GB";
            MemPercentText.Text = $"{snap.MemoryUsagePercent}%";
            MemProgressBar.Value = snap.MemoryUsagePercent;

            if (snap.CpuFanRpm.HasValue)
            {
                FanRpmText.Text = $"{snap.CpuFanRpm.Value:N0}";
                FanUnitText.Text = "RPM";
                if (!_fanSpinStarted)
                {
                    _fanSpin.Begin();
                    _fanSpinStarted = true;
                }
            }
            else
            {
                FanRpmText.Text = "Unavailable";
                FanUnitText.Text = "";
                if (_fanSpinStarted)
                {
                    _fanSpin.Stop();
                    _fanSpinStarted = false;
                    FanRotate.Angle = 0;
                }
            }

            if (snap.CpuTempC.HasValue)
            {
                _cpuHistory.Add(snap.CpuTempC.Value);
                if (_cpuHistory.Count > 60) _cpuHistory.RemoveAt(0);
            }
            else
            {
                _cpuHistory.Clear();
            }
            if (snap.GpuTempC.HasValue)
            {
                _gpuHistory.Add(snap.GpuTempC.Value);
                if (_gpuHistory.Count > 60) _gpuHistory.RemoveAt(0);
            }

            RenderChart();
        }

        private void RenderChart()
        {
            double w = TempChartCanvas.ActualWidth;
            double h = TempChartCanvas.ActualHeight;
            if (w <= 0 || h <= 0) return;

            CpuTempLine.Points = BuildPoints(_cpuHistory, w, h);
            GpuTempLine.Points = BuildPoints(_gpuHistory, w, h);
        }

        private static PointCollection BuildPoints(List<double> values, double width, double height)
        {
            var pts = new PointCollection();
            if (values.Count < 2) return pts;

            double minT = 0.0;
            double maxT = 130.0;
            double stepX = width / Math.Max(1, values.Count - 1);

            for (int i = 0; i < values.Count; i++)
            {
                double norm = Math.Clamp((values[i] - minT) / (maxT - minT), 0.0, 1.0);
                double x = i * stepX;
                double y = height - (norm * (height - 8.0)) - 4.0;
                pts.Add(new Point(x, y));
            }
            return pts;
        }

        private void QuickAccess_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string pageName)
            {
                Type? pageType = Type.GetType($"DTToolKit.Views.{pageName}");
                if (pageType != null && Frame != null)
                {
                    Frame.Navigate(pageType);
                }
            }
        }
    }
}
