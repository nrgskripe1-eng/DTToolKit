#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using DTToolKit.Models.GpuDrivers;
using DTToolKit.Services.GpuDrivers;
using DTToolKit.Services.NvidiaProfileInspector;
using DTToolKit.Utils;
using DTToolKit.ViewModels;
using ToggleSwitchBehavior = DTToolKit.ToggleSwitchBehavior;

namespace DTToolKit.Views
{
    public sealed partial class GpuPage : Page
    {
        private const string NipFileFilter = "NVIDIA Profile Inspector profiles (*.nip)|*.nip|All files (*.*)|*.*";
        private const string AmdInstallerFilter = "AMD Adrenalin installer (*.exe)|*.exe|All files (*.*)|*.*";
        private readonly GpuPageViewModel _viewModel;
        private readonly PropertyChangedEventHandler _viewModelPropertyChangedHandler;
        private bool _isViewModelPropertyChangedSubscribed;
        private int _currentTabIndex;
        private GpuPageUiRestoreState? _pendingRestore;

        public GpuPage()
        {
            InitializeComponent();
            _viewModel = App._host.Services.GetRequiredService<GpuPageViewModel>();
            DataContext = _viewModel;
            _viewModelPropertyChangedHandler = ViewModel_PropertyChanged;
            Loaded += GpuPage_Loaded;
            Unloaded += GpuPage_Unloaded;
            SwitchVendorTab(0);
            UpdateVendorPanelVisibility();
            RefreshDebloatLists();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (e.Parameter is GpuPageUiRestoreState state)
            {
                _pendingRestore = state;
            }
        }

        private async void GpuPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (!_isViewModelPropertyChangedSubscribed)
            {
                _viewModel.PropertyChanged += _viewModelPropertyChangedHandler;
                _isViewModelPropertyChangedSubscribed = true;
            }

            BundledProfilesComboBox.PlaceholderText = App.GetValueFromItemList("GpuPage_NoBundledProfiles");

            await _viewModel.LoadGpuDevicesAsync();

            if (_pendingRestore is not null)
            {
                GpuPageUiRestoreState restore = _pendingRestore;
                _pendingRestore = null;
                await _viewModel.RestoreUiStateAsync(restore);
                SwitchVendorTab(restore.TabIndex);
            }

            UpdateVendorPanelVisibility();
            RefreshDebloatLists();
        }

        private void GpuPage_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_isViewModelPropertyChangedSubscribed)
            {
                _viewModel.PropertyChanged -= _viewModelPropertyChangedHandler;
                _isViewModelPropertyChangedSubscribed = false;
            }
        }

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GpuPageViewModel.SelectedVendor) ||
                e.PropertyName == nameof(GpuPageViewModel.SelectedGpuDevice))
            {
                UpdateVendorPanelVisibility();
            }
            else if (e.PropertyName == nameof(GpuPageViewModel.PreparedPackage) ||
                     e.PropertyName == nameof(GpuPageViewModel.SelectedDebloatModeText))
            {
                RefreshDebloatLists();
            }
        }

        private void UpdateVendorPanelVisibility()
        {
            bool showWorkspace = _viewModel.SelectedVendor != GpuVendorSelection.None;
            VendorLandingPanel.Visibility = showWorkspace ? Visibility.Collapsed : Visibility.Visible;
            VendorWorkspacePanel.Visibility = showWorkspace ? Visibility.Visible : Visibility.Collapsed;
            NvidiaOverviewExtrasPanel.Visibility = _viewModel.IsNvidiaVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            AmdManualImportCard.Visibility = _viewModel.IsAmdVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            AmdTweaksOverviewCard.Visibility = _viewModel.IsAmdVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            AmdTweaksTabChevron.Visibility = _viewModel.IsAmdVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            AmdTweaksTabButton.Visibility = _viewModel.IsAmdVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            NvidiaTweaksOverviewCard.Visibility = _viewModel.IsNvidiaVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            NvidiaTweaksTabChevron.Visibility = _viewModel.IsNvidiaVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            NvidiaTweaksTabButton.Visibility = _viewModel.IsNvidiaVendorSelected ? Visibility.Visible : Visibility.Collapsed;
            if ((!_viewModel.IsAmdVendorSelected && _currentTabIndex == 3) ||
                (!_viewModel.IsNvidiaVendorSelected && _currentTabIndex == 4))
            {
                SwitchVendorTab(0);
            }
        }

        private void SwitchVendorTab(int tabIndex)
        {
            // Shared indices: Overview=0, Debloat=1, Removal=2, AMD Tweaks=3, NVIDIA Tweaks=4
            if (tabIndex == 3 && !_viewModel.IsAmdVendorSelected)
            {
                tabIndex = 0;
            }
            else if (tabIndex == 4 && !_viewModel.IsNvidiaVendorSelected)
            {
                tabIndex = 0;
            }

            _currentTabIndex = tabIndex;
            OverviewPanel.Visibility = tabIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            DebloatPanel.Visibility = tabIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            RemovalPanel.Visibility = tabIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            AmdTweaksPanel.Visibility = tabIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
            NvidiaTweaksPanel.Visibility = tabIndex == 4 ? Visibility.Visible : Visibility.Collapsed;
            AmdTweaksWarningBanner.IsOpen = tabIndex == 3;
            AmdTweaksUnavailableBanner.IsOpen = tabIndex == 3 && _viewModel.NoAmdGpuDetected;
            NvidiaTweaksWarningBanner.IsOpen = tabIndex == 4;

            Style activeStyle = (Style)Resources["BreadcrumbTabActive"];
            Style inactiveStyle = (Style)Resources["BreadcrumbTabInactive"];
            OverviewTabButton.Style = tabIndex == 0 ? activeStyle : inactiveStyle;
            DebloatTabButton.Style = tabIndex == 1 ? activeStyle : inactiveStyle;
            RemovalTabButton.Style = tabIndex == 2 ? activeStyle : inactiveStyle;
            AmdTweaksTabButton.Style = tabIndex == 3 ? activeStyle : inactiveStyle;
            NvidiaTweaksTabButton.Style = tabIndex == 4 ? activeStyle : inactiveStyle;

            if (tabIndex == 3)
            {
                RefreshAmdTweakStates();
            }
            else if (tabIndex == 4)
            {
                EnsureNvidiaTweaksPageHosted();
            }
        }

        private void EnsureNvidiaTweaksPageHosted()
        {
            if (NvidiaTweaksFrame.Content is null)
            {
                NvidiaTweaksFrame.Navigate(typeof(NvidiaPerformanceTweaksPage));
            }
        }

        private void RefreshAmdTweakStates()
        {
            _ = RefreshAmdTweakStatesAsync();
        }

        private async Task RefreshAmdTweakStatesAsync()
        {
            try
            {
                await Task.WhenAll(_viewModel.AmdGpuTweaks.Select(item => item.RefreshCurrentSettingAsync()));
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "[GPU] AMD tweak states could not be refreshed.");
            }
        }

        private async Task EnterVendorWorkspaceAsync(GpuVendorSelection vendor)
        {
            _viewModel.SelectVendor(vendor);
            UpdateVendorPanelVisibility();
            SwitchVendorTab(0);
            await _viewModel.LoadDriversAsync();
        }

        private async void AmdVendorCard_Click(object sender, RoutedEventArgs e) => await EnterVendorWorkspaceAsync(GpuVendorSelection.AMD);
        private async void NvidiaVendorCard_Click(object sender, RoutedEventArgs e) => await EnterVendorWorkspaceAsync(GpuVendorSelection.NVIDIA);

        private void BackToLandingPage_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.ReturnToLandingPage();
            UpdateVendorPanelVisibility();
        }

        private void OverviewTab_Click(object sender, RoutedEventArgs e) => SwitchVendorTab(0);
        private void DebloatTab_Click(object sender, RoutedEventArgs e) => SwitchVendorTab(1);
        private void RemovalTab_Click(object sender, RoutedEventArgs e) => SwitchVendorTab(2);
        private void AmdTweaksTab_Click(object sender, RoutedEventArgs e) => SwitchVendorTab(3);
        private void NvidiaTweaksTab_Click(object sender, RoutedEventArgs e) => SwitchVendorTab(4);

        private void AmdTweaksOverviewCard_Click(object sender, RoutedEventArgs e) => SwitchVendorTab(3);
        private void NvidiaTweaksOverviewCard_Click(object sender, RoutedEventArgs e) => SwitchVendorTab(4);

        private void AmdTweakToggle_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleSwitch toggleSwitch)
            {
                toggleSwitch.Toggled -= ToggleSwitchBehavior.OnToggled;
                toggleSwitch.Toggled += ToggleSwitchBehavior.OnToggled;
            }
        }

        private async void GpuDeviceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_viewModel.SelectedVendor == GpuVendorSelection.None)
            {
                return;
            }

            await _viewModel.LoadDriversAsync();
        }

        private async void RefreshDriversButton_Click(object sender, RoutedEventArgs e) => await _viewModel.LoadDriversAsync();

        private async void PrepareDriverButton_Click(object sender, RoutedEventArgs e)
        {
            await _viewModel.PrepareSelectedDriverAsync();
            RefreshDebloatLists();
            SwitchVendorTab(1);
        }

        private async void InstallPreparedDriverButton_Click(object sender, RoutedEventArgs e)
        {
            await _viewModel.LaunchPreparedInstallAsync();
            if (!_viewModel.HasError)
            {
                ArmUiRecoveryAfterDriverInstall();
            }
        }

        private async void ReloadPreparedPackageButton_Click(object sender, RoutedEventArgs e)
        {
            await _viewModel.ReloadPreparedPackageAsync();
            RefreshDebloatLists();
        }

        private async void ImportAmdInstallerMenuItem_Click(object sender, RoutedEventArgs e)
        {
            IntPtr windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(App.m_window);
            string? filePath = NativeFileDialogHelper.ShowOpenFileDialog(windowHandle, AmdInstallerFilter);
            if (filePath is null)
            {
                return;
            }

            await _viewModel.ImportAmdInstallerAsync(filePath);
            if (_viewModel.HasError)
            {
                return;
            }

            RefreshDebloatLists();
            SwitchVendorTab(1);
        }

        private async void ImportAmdFolderMenuItem_Click(object sender, RoutedEventArgs e)
        {
            IntPtr windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(App.m_window);
            string? folderPath = NativeFileDialogHelper.ShowFolderBrowserDialog(
                windowHandle,
                App.GetValueFromItemList("GpuPage_ImportFolderDialogDescription"));
            if (folderPath is null)
            {
                return;
            }

            await _viewModel.ImportAmdExtractedFolderAsync(folderPath);
            if (_viewModel.HasError)
            {
                return;
            }

            RefreshDebloatLists();
            SwitchVendorTab(1);
        }

        private void ArmUiRecoveryAfterDriverInstall()
        {
            GpuUiRecoveryCoordinator.Arm(
                DispatcherQueue,
                captureState: () =>
                {
                    if (_viewModel.SelectedVendor == GpuVendorSelection.None)
                        return null;

                    return _viewModel.CaptureUiState(_currentTabIndex);
                },
                rebuild: state =>
                {
                    if (App.m_window is MainWindow mainWindow)
                        mainWindow.ForceRebuildGpuPage(state);
                });
        }

        private void DebloatModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _viewModel.RefreshDebloatComponentsForSelectedMode();
            RefreshDebloatLists();
        }

        private void RefreshDebloatLists()
        {
            List<GpuPackageComponent> components = _viewModel.DebloatComponents.ToList();
            PackageComponentsItemsControl.ItemsSource = components.Where(component => component.Kind == GpuPackageComponentKind.Package).ToList();
            ScheduledTaskComponentsItemsControl.ItemsSource = components.Where(component => component.Kind == GpuPackageComponentKind.ScheduledTask).ToList();
            DisplayComponentsItemsControl.ItemsSource = components.Where(component => component.Kind == GpuPackageComponentKind.DisplayDriver).ToList();
            FolderComponentsItemsControl.ItemsSource = components.Where(component => component.Kind == GpuPackageComponentKind.Folder).ToList();
        }

        private async void RunRemovalButton_Click(object sender, RoutedEventArgs e)
        {
            await _viewModel.RunRemovalAsync();
            if (!_viewModel.HasCompletedRemoval)
            {
                return;
            }

            ContentDialog dialog = new()
            {
                XamlRoot = XamlRoot,
                Style = Microsoft.UI.Xaml.Application.Current.Resources["DefaultContentDialogStyle"] as Style,
                Title = App.GetValueFromItemList("GpuPage_RebootDialogTitle"),
                Content = App.GetValueFromItemList("GpuPage_RebootDialogContent"),
                PrimaryButtonText = App.GetValueFromItemList("GpuPage_RebootNow"),
                CloseButtonText = App.GetValueFromItemList("GpuPage_RebootDialogLater"),
                DefaultButton = ContentDialogButton.Primary
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                await _viewModel.RebootAfterRemovalAsync();
            }
        }

        private async void RebootNowButton_Click(object sender, RoutedEventArgs e)
        {
            await _viewModel.RebootAfterRemovalAsync();
        }

        private async void BrowseNipFileButton_Click(object sender, RoutedEventArgs e)
        {
            IntPtr windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(App.m_window);
            string? filePath = NativeFileDialogHelper.ShowOpenFileDialog(windowHandle, NipFileFilter);
            if (filePath is not null)
            {
                await _viewModel.LoadNipFileAsync(filePath);
            }
        }

        private async void ApplyNvidiaProfilesButton_Click(object sender, RoutedEventArgs e)
        {
            ContentDialog confirmation = new()
            {
                XamlRoot = XamlRoot,
                Style = Microsoft.UI.Xaml.Application.Current.Resources["DefaultContentDialogStyle"] as Style,
                Title = App.GetValueFromItemList("GpuPage_ApplyProfilesDialogTitle"),
                Content = App.GetValueFromItemList("GpuPage_ApplyProfilesDialogContent"),
                PrimaryButtonText = App.GetValueFromItemList("GpuPage_ApplyProfilesDialogPrimary"),
                CloseButtonText = App.GetValueFromItemList("GpuPage_ApplyProfilesDialogClose"),
                DefaultButton = ContentDialogButton.Close
            };

            if (await confirmation.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }

            await _viewModel.ApplyNvidiaProfilesAsync();
        }

        private async void ExportLoadedProfilesButton_Click(object sender, RoutedEventArgs e)
        {
            IntPtr windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(App.m_window);
            string suggestedFileName = string.IsNullOrWhiteSpace(_viewModel.NipFilePath) ? "NVIDIA Profiles.nip" : System.IO.Path.GetFileName(_viewModel.NipFilePath);
            string? filePath = NativeFileDialogHelper.ShowSaveFileDialog(windowHandle, NipFileFilter, suggestedFileName);
            if (filePath is not null)
            {
                await _viewModel.ExportLoadedProfilesAsync(filePath);
            }
        }

        private async void LoadBundledProfileButton_Click(object sender, RoutedEventArgs e)
        {
            if (BundledProfilesComboBox.SelectedItem is BundledNvidiaProfileFile selected)
            {
                await _viewModel.LoadBundledProfileAsync(selected);
            }
        }

        private void AddNewSettingButton_Click(object sender, RoutedEventArgs e) => _viewModel.AddNewSettingRow();

        private void RemoveNewSettingButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: NvidiaProfileSetting setting })
            {
                _viewModel.RemoveNewSettingRow(setting);
            }
        }

        private async void ExportNewProfileButton_Click(object sender, RoutedEventArgs e)
        {
            IntPtr windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(App.m_window);
            string suggestedFileName = string.IsNullOrWhiteSpace(_viewModel.NewProfileName) ? "Custom NVIDIA Profile.nip" : $"{_viewModel.NewProfileName}.nip";
            string? filePath = NativeFileDialogHelper.ShowSaveFileDialog(windowHandle, NipFileFilter, suggestedFileName);
            if (filePath is not null)
            {
                await _viewModel.ExportNewProfileAsync(filePath);
            }
        }

        private readonly DispatcherTimer _chartTimer = new() { Interval = TimeSpan.FromSeconds(2) };
        private readonly Queue<double>[] _traces = { new(), new(), new() };
        private LibreHardwareMonitor.Hardware.Computer? _graphics;
        private void ShowSummary(object sender, RoutedEventArgs e) => SetDriverView(false);
        private void ShowDrivers(object sender, RoutedEventArgs e) => SetDriverView(true);
        private void SetDriverView(bool drivers)
        {
            SummaryArea.Visibility = drivers ? Visibility.Collapsed : Visibility.Visible;
            DriverArea.Visibility = drivers ? Visibility.Visible : Visibility.Collapsed;
            SummaryTab.Style = (Style)Resources[drivers ? "BreadcrumbTabInactive" : "BreadcrumbTabActive"];
            DriverTab.Style = (Style)Resources[drivers ? "BreadcrumbTabActive" : "BreadcrumbTabInactive"];
        }

        private void StartGraphs(object sender, RoutedEventArgs e)
        {
            _chartTimer.Tick -= DrawGraphs;
            _chartTimer.Tick += DrawGraphs;
            _chartTimer.Start();
            DrawGraphs(null, null);
        }

        private void StopGraphs(object sender, RoutedEventArgs e)
        {
            _chartTimer.Stop();
            _chartTimer.Tick -= DrawGraphs;
            try { _graphics?.Close(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            _graphics = null;
            foreach (var trace in _traces) trace.Clear();
        }

        private void DrawGraphs(object? sender, object? args)
        {
            if (SummaryArea.Visibility != Visibility.Visible || VendorLandingPanel.Visibility != Visibility.Visible) return;
            var device = _viewModel.GpuDevices.FirstOrDefault();
            GpuFacts.DataContext = device;
            double? temp = null, load = null, memory = null;
            try
            {
                if (_graphics == null)
                {
                    _graphics = new LibreHardwareMonitor.Hardware.Computer { IsGpuEnabled = true };
                    _graphics.Open();
                }
                var adapters = _graphics.Hardware.Where(h => h.HardwareType is
                    LibreHardwareMonitor.Hardware.HardwareType.GpuAmd or
                    LibreHardwareMonitor.Hardware.HardwareType.GpuIntel or
                    LibreHardwareMonitor.Hardware.HardwareType.GpuNvidia).ToList();
                var gpu = adapters.FirstOrDefault(h => device != null &&
                    (h.Name.Equals(device.Name, StringComparison.OrdinalIgnoreCase) ||
                     h.Name.Equals(device.DisplayName, StringComparison.OrdinalIgnoreCase)))
                    ?? (adapters.Count == 1 && _viewModel.GpuDevices.Count <= 1 ? adapters[0] : null);
                if (gpu != null)
                {
                    gpu.Update();
                    foreach (var sensor in gpu.Sensors)
                    {
                        if (sensor.Value is not float v || !float.IsFinite(v) || v < 0) continue;
                        if (sensor.SensorType == LibreHardwareMonitor.Hardware.SensorType.Temperature && sensor.Name == "GPU Core") temp = v;
                        if (sensor.SensorType == LibreHardwareMonitor.Hardware.SensorType.Load && sensor.Name == "GPU Core") load = v;
                        if (sensor.SensorType == LibreHardwareMonitor.Hardware.SensorType.SmallData &&
                            sensor.Name is "GPU Memory Used" or "GPU D3D Dedicated Memory Used") memory = v / 1024.0;
                    }
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            ThermalValue.Text = temp.HasValue ? $"{temp:0} °C" : "N/A";
            UsageValue.Text = load.HasValue ? $"{load:0}%" : "N/A";
            VideoValue.Text = memory.HasValue ? $"{memory:0.0} GB" : "N/A";
            Plot(0, ThermalLine, temp);
            Plot(1, UsageLine, load);
            Plot(2, VideoLine, memory);
        }

        private void Plot(int i, Microsoft.UI.Xaml.Shapes.Polyline line, double? sample)
        {
            var trace = _traces[i];
            if (sample.HasValue) trace.Enqueue(sample.Value); else trace.Clear();
            if (trace.Count > 30) trace.Dequeue();
            var points = new Microsoft.UI.Xaml.Media.PointCollection();
            if (trace.Count > 1 && line.Parent is Grid chart)
            {
                double min = trace.Min(), range = Math.Max(i == 2 ? 0.5 : 10, trace.Max() - min);
                int j = 0;
                foreach (double value in trace)
                    points.Add(new Windows.Foundation.Point(2 + Math.Max(0, chart.ActualWidth - 4) * j++ / (trace.Count - 1),
                        62 - 56 * (value - min) / range));
            }
            line.Points = points;
        }

    }
}
