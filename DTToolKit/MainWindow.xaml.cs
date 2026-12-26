using DTToolKit.Enums;
using DTToolKit.Services;
using DTToolKit.Services.DtosUpdate;
using DTToolKit.Services.DTToolKitUpdate;
using DTToolKit.Utils;
using DTToolKit.ViewModels;
using DTToolKit.Views;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using WinUIEx;

namespace DTToolKit
{
    public sealed partial class MainWindow : Window
    {
        public List<IConfigurationItem> RootList { get; set; }
        private bool _isSynchronizingNavigationSelection;
        private bool _isNavigating;
        private const int MaximumMainFrameHistoryEntries = 16;

        private const int DefaultWindowWidth = 1250;
        private const int DefaultWindowHeight = 850;
        private const int MinimumWindowWidth = 516;
        private const int MinimumWindowHeight = 491;
        private const int PersistableMinimumWidth = 800;
        private const int PersistableMinimumHeight = 600;

        private DtosCachedRelease _pendingDtosRelease;
        private int _dtosUpdateCheckRunning;
        private DTToolKitCachedRelease _pendingDTToolKitRelease;
        private int _toolkitUpdateCheckRunning;
        private int _badgeUpdatePending;

        public MainWindow()
        {
            this.InitializeComponent();
            BackdropHelper.ApplySafeMicaFallback(this, RootGrid);

            // Configure the existing presenter. Replacing it with OverlappedPresenter.Create()
            // resets the window to a compact default and is a common WinUI 3 size-loss bug,
            // especially when a smaller splash window is already visible.
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.PreferredMinimumWidth = MinimumWindowWidth;
                presenter.PreferredMinimumHeight = MinimumWindowHeight;
                presenter.IsMaximizable = true;
            }

            AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;
            ExtendsContentIntoTitleBar = true;
            ApplyWindowIcon();

            LoadText();
            LoadExperiments();

            // Setup root list
            RootList = new List<IConfigurationItem>();
            foreach (IConfigurationItem item in App._host.Services.GetServices<LinksViewModel>())
            {
                /*if (!item.Type.ToString().Contains("SubMenu"))*/
                RootList.Add(item);
            }
            foreach (IConfigurationItem item in App._host.Services.GetServices<ConfigurationItemViewModel>())
            {
                /*if (!item.Type.ToString().Contains("SubMenu"))*/
                RootList.Add(item);
            }
            foreach (IConfigurationItem item in App._host.Services.GetServices<MultiOptionConfigurationItemViewModel>())
            {
                /*if (!item.Type.ToString().Contains("SubMenu"))*/
                RootList.Add(item);
            }
            foreach (IConfigurationItem item in App._host.Services.GetServices<ConfigurationSubMenuViewModel>())
            {
                /*if (!item.Type.ToString().Contains("SubMenu"))*/
                RootList.Add(item);
            }
            foreach (IConfigurationItem item in App._host.Services.GetServices<ConfigurationButtonViewModel>())
            {
                /*if (!item.Type.ToString().Contains("SubMenu"))*/
                RootList.Add(item);
            }
            App.RootList = this.RootList;
            App.CurrentCategory = "DTToolKit.Views.HomePage";
            SynchronizeNavigationSelection(Home);
            Navigate(
                typeof(Views.HomePage),
                new Microsoft.UI.Xaml.Media.Animation.EntranceNavigationTransitionInfo());
            SetTitleBar(AppTitleBar);
            SetWindowPosSize();
            InitializeAccountHeader();
            InitializeGpuTabIcon();
            _ = RefreshNeedsAttentionBadgeAsync();
            Activated += OnMainWindowActivated;


            this.Closed += AppBehaviorHelper.HandleMainWindowClosed;

            SubscribeToConfigurationChanges();

            // Probe configuration states only after the window exists. The probes
            // spawn processes and can take seconds; doing them here keeps startup fast.
            RefreshConfigurationStatesInBackground();
        }

        private void OnMainWindowActivated(object sender, WindowActivatedEventArgs e)
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated)
            {
                return;
            }

            Activated -= OnMainWindowActivated;
            ApplyWindowPlacement();
        }

        private void OnMainWindowActivatedForDtosUpdate(object sender, WindowActivatedEventArgs e)
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated)
            {
                return;
            }

            _ = RunDtosUpdateCheckAsync(forceRefresh: false, ignoreSessionGate: false);
        }

        private void OnMainWindowActivatedForDTToolKitUpdate(object sender, WindowActivatedEventArgs e)
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated)
            {
                return;
            }

            _ = RunDTToolKitUpdateCheckAsync(forceRefresh: false, ignoreSessionGate: false);
        }

        internal void ApplyWindowPlacement()
        {
            SetWindowPosSize();
        }

        internal void StartDtosUpdateChecks()
        {
            _ = RunDtosUpdateCheckAsync(forceRefresh: false, ignoreSessionGate: false);
        }

        internal void StartDTToolKitUpdateChecks()
        {
            _ = RunDTToolKitUpdateCheckAsync(forceRefresh: false, ignoreSessionGate: false);
        }

        /// <summary>
        /// Manual Settings check: always refreshes availability status and never re-opens the notice.
        /// </summary>
        internal Task<DtosUpdateCheckResult> CheckDtosUpdatesFromSettingsAsync(
            CancellationToken cancellationToken = default) =>
            DtosUpdateChecker.Default.CheckAsync(
                forceRefresh: true,
                ignoreSessionGate: true,
                cancellationToken);

        /// <summary>
        /// Manual Settings check for DTToolKit: refreshes status without re-opening the notice.
        /// </summary>
        internal Task<DTToolKitUpdateCheckResult> CheckDTToolKitUpdatesFromSettingsAsync(
            CancellationToken cancellationToken = default) =>
            DTToolKitUpdateChecker.Default.CheckAsync(
                forceRefresh: true,
                ignoreSessionGate: true,
                cancellationToken);

        private async Task<DtosUpdateCheckResult> RunDtosUpdateCheckAsync(
            bool forceRefresh,
            bool ignoreSessionGate,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.CompareExchange(ref _dtosUpdateCheckRunning, 1, 0) != 0)
            {
                return new DtosUpdateCheckResult(
                    DtosUpdateCheckOutcome.SkippedThrottled,
                    null,
                    null,
                    DtosUpdateNotifyReason.NotNewer,
                    ShouldNotify: false,
                    null);
            }

            try
            {
                DtosUpdateCheckResult result = await DtosUpdateChecker.Default
                    .CheckAsync(forceRefresh, ignoreSessionGate, cancellationToken)
                    .ConfigureAwait(false);

                bool showBanner = result.Latest is not null &&
                    (result.ShouldNotify ||
                     (ignoreSessionGate && result.Outcome == DtosUpdateCheckOutcome.UpdateAvailable));

                if (showBanner)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        ShowDtosUpdateInfoBar(result);
                        DtosUpdateChecker.Default.MarkNotifiedThisSession();
                    });
                }

                return result;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "DTOS update UI check failed.");
                return new DtosUpdateCheckResult(
                    DtosUpdateCheckOutcome.Failed,
                    null,
                    null,
                    DtosUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    "DtosUpdate_CouldNotCheck");
            }
            finally
            {
                Interlocked.Exchange(ref _dtosUpdateCheckRunning, 0);
            }
        }

        private void ShowDtosUpdateInfoBar(DtosUpdateCheckResult result)
        {
            if (result.Latest is null || result.InstalledVersion is null)
            {
                return;
            }

            _pendingDtosRelease = result.Latest;

            DtosUpdateNoticeModel notice = DtosUpdateNotice.Create(
                result.Latest.Version,
                result.InstalledVersion,
                result.Latest.PublishedAtUtc,
                key => App.GetValueFromItemList(key),
                CultureInfo.CurrentCulture);

            DtosUpdateInfoBar.Title = notice.Title;
            DtosUpdateInfoBar.Message = notice.BodyLine;
            if (notice.HasPublishedLine)
            {
                DtosUpdatePublished.Text = notice.PublishedLine;
                DtosUpdatePublished.Visibility = Visibility.Visible;
            }
            else
            {
                DtosUpdatePublished.Text = string.Empty;
                DtosUpdatePublished.Visibility = Visibility.Collapsed;
            }

            DtosViewReleaseButton.Content = notice.ViewReleaseLabel;
            DtosRemindLaterButton.Content = notice.RemindLaterLabel;
            DtosSkipVersionButton.Content = notice.SkipVersionLabel;
            DtosUpdateInfoBar.IsOpen = true;
        }

        private async void DtosViewReleaseButton_Click(object sender, RoutedEventArgs e)
        {
            await CommunityLinks.LaunchUriAsync(DtosReleaseUrl.ResolveSafeOpenUrl());
        }

        private void DtosRemindLaterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingDtosRelease is not null)
            {
                DtosUpdateChecker.Default.RemindLater(_pendingDtosRelease);
            }

            DtosUpdateInfoBar.IsOpen = false;
            _pendingDtosRelease = null;
        }

        private void DtosSkipVersionButton_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingDtosRelease is not null)
            {
                DtosUpdateChecker.Default.SkipVersion(_pendingDtosRelease);
            }

            DtosUpdateInfoBar.IsOpen = false;
            _pendingDtosRelease = null;
        }

        private async Task<DTToolKitUpdateCheckResult> RunDTToolKitUpdateCheckAsync(
            bool forceRefresh,
            bool ignoreSessionGate,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.CompareExchange(ref _toolkitUpdateCheckRunning, 1, 0) != 0)
            {
                return new DTToolKitUpdateCheckResult(
                    DTToolKitUpdateCheckOutcome.SkippedThrottled,
                    null,
                    null,
                    DTToolKitUpdateNotifyReason.NotNewer,
                    ShouldNotify: false,
                    null);
            }

            try
            {
                DTToolKitUpdateCheckResult result = await DTToolKitUpdateChecker.Default
                    .CheckAsync(forceRefresh, ignoreSessionGate, cancellationToken)
                    .ConfigureAwait(false);

                bool showBanner = result.Latest is not null &&
                    (result.ShouldNotify ||
                     (ignoreSessionGate && result.Outcome == DTToolKitUpdateCheckOutcome.UpdateAvailable));

                if (showBanner)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        ShowDTToolKitUpdateInfoBar(result);
                        DTToolKitUpdateChecker.Default.MarkNotifiedThisSession();
                    });
                }

                return result;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "DTToolKit update UI check failed.");
                return new DTToolKitUpdateCheckResult(
                    DTToolKitUpdateCheckOutcome.Failed,
                    null,
                    null,
                    DTToolKitUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    "DTToolKitUpdate_CouldNotCheck");
            }
            finally
            {
                Interlocked.Exchange(ref _toolkitUpdateCheckRunning, 0);
            }
        }

        private void ShowDTToolKitUpdateInfoBar(DTToolKitUpdateCheckResult result)
        {
            if (result.Latest is null || result.InstalledVersion is null)
            {
                return;
            }

            _pendingDTToolKitRelease = result.Latest;

            DTToolKitUpdateNoticeModel notice = DTToolKitUpdateNotice.Create(
                result.Latest.Version,
                result.InstalledVersion,
                result.Latest.PublishedAtUtc,
                key => App.GetValueFromItemList(key),
                CultureInfo.CurrentCulture);

            DTToolKitUpdateInfoBar.Title = notice.Title;
            DTToolKitUpdateInfoBar.Message = notice.BodyLine;
            if (notice.HasPublishedLine)
            {
                DTToolKitUpdatePublished.Text = notice.PublishedLine;
                DTToolKitUpdatePublished.Visibility = Visibility.Visible;
            }
            else
            {
                DTToolKitUpdatePublished.Text = string.Empty;
                DTToolKitUpdatePublished.Visibility = Visibility.Collapsed;
            }

            DTToolKitViewReleaseButton.Content = notice.ViewReleaseLabel;
            DTToolKitViewReleaseButton.Content = "Update now";
            DTToolKitUpdateInfoBar.IsOpen = true;
        }

        private async void DTToolKitViewReleaseButton_Click(object sender, RoutedEventArgs e)
        {
            DTToolKitViewReleaseButton.IsEnabled = false;
            DTToolKitViewReleaseButton.Content = "Downloading update...";
            try
            {
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(5) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd(DTToolKitUpdateConstants.UserAgent);
                http.DefaultRequestHeaders.Accept.ParseAdd(DTToolKitUpdateConstants.AcceptHeader);

                string json = await http.GetStringAsync(DTToolKitUpdateConstants.ReleasesApiUrl);
                var doc = System.Text.Json.JsonDocument.Parse(json);
                string downloadUrl = null;
                if (doc.RootElement.TryGetProperty("assets", out var assets))
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.GetProperty("name").GetString() ?? "";
                        if (name.StartsWith("DTToolKit-Setup-", StringComparison.OrdinalIgnoreCase) &&
                            name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            downloadUrl = asset.GetProperty("browser_download_url").GetString();
                            break;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(downloadUrl))
                {
                    DTToolKitViewReleaseButton.Content = "Update not found";
                    DTToolKitViewReleaseButton.IsEnabled = true;
                    return;
                }

                string tempExe = Path.Combine(Path.GetTempPath(), "DTToolKit-Setup-latest.exe");
                using (var fs = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using var stream = await http.GetStreamAsync(downloadUrl);
                    await stream.CopyToAsync(fs);
                }

                DTToolKitViewReleaseButton.Content = "Installing...";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = tempExe,
                    Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /SP-",
                    UseShellExecute = true
                });
                Application.Current.Exit();
            }
            catch (Exception ex)
            {
                App.logger.Error($"In-app update failed: {ex.Message}");
                DTToolKitViewReleaseButton.Content = "Update failed";
                DTToolKitViewReleaseButton.IsEnabled = true;
            }
        }

        private void DTToolKitRemindLaterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingDTToolKitRelease is not null)
            {
                DTToolKitUpdateChecker.Default.RemindLater(_pendingDTToolKitRelease);
            }

            DTToolKitUpdateInfoBar.IsOpen = false;
            _pendingDTToolKitRelease = null;
        }

        private void DTToolKitSkipVersionButton_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingDTToolKitRelease is not null)
            {
                DTToolKitUpdateChecker.Default.SkipVersion(_pendingDTToolKitRelease);
            }

            DTToolKitUpdateInfoBar.IsOpen = false;
            _pendingDTToolKitRelease = null;
        }

        private void InitializeAccountHeader()
        {
            try
            {
                IUserAccountInfoService accountInfoService =
                    App._host.Services.GetRequiredService<IUserAccountInfoService>();
                AccountHeader.SetAccountInfo(accountInfoService.GetPlaceholder());
                _ = LoadAccountHeaderAsync(accountInfoService);
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to initialize the navigation account header.");
            }
        }

        private async Task LoadAccountHeaderAsync(IUserAccountInfoService accountInfoService)
        {
            try
            {
                Models.UserAccountInfo accountInfo = await accountInfoService.GetCurrentUserAsync();
                AccountHeader.SetAccountInfo(accountInfo);
                App.UpdateDisplayUserName(accountInfo.DisplayName);
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to load the navigation account header.");
            }
        }

        /// <summary>
        /// GPU sidebar icon resolved from <see cref="GpuDetectionService"/>. Starts as the
        /// generic GPU glyph and swaps to AMD/NVIDIA once the cached vendor result is ready.
        /// Intel and unknown/failed detection keep the default icon.
        /// </summary>
        public string GpuTabIconSource { get; private set; } = GpuDetectionService.DefaultGpuIconPath;

        private void InitializeGpuTabIcon()
        {
            try
            {
                ApplyGpuTabIcon(GpuDetectionService.DefaultGpuIconPath);
                _ = LoadGpuTabIconAsync();
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to initialize the GPU navigation icon.");
            }
        }

        private async Task LoadGpuTabIconAsync()
        {
            try
            {
                string iconPath = await Task.Run(() => GpuDetectionService.GetGpuTabIconPath());
                DispatcherQueue.TryEnqueue(() => ApplyGpuTabIcon(iconPath));
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to resolve the GPU navigation icon.");
                DispatcherQueue.TryEnqueue(() => ApplyGpuTabIcon(GpuDetectionService.DefaultGpuIconPath));
            }
        }

        private void ApplyGpuTabIcon(string iconPath)
        {
            string resolvedPath = Uri.TryCreate(iconPath, UriKind.Absolute, out _)
                ? iconPath
                : GpuDetectionService.DefaultGpuIconPath;

            GpuTabIconSource = resolvedPath;
            if (GpuTabIcon is null)
            {
                return;
            }

            GpuTabIcon.Source = new BitmapImage(new Uri(resolvedPath));
        }

        private void SubscribeToConfigurationChanges()
        {
            try
            {
                // Stores are registered as keyed singletons, so GetServices<ConfigurationStore>()
                // returns nothing. Subscribe through the view models that own each store.
                IEnumerable<ConfigurationItemViewModel> items =
                    App._host?.Services?.GetServices<ConfigurationItemViewModel>();
                if (items == null) return;

                foreach (ConfigurationItemViewModel item in items)
                {
                    item.Store.CurrentSettingChanged += OnConfigurationChanged;
                }
            }
            catch (Exception ex)
            {
                App.logger?.Warn(ex, "Failed to subscribe to configuration changes.");
            }
        }

        private void OnConfigurationChanged()
        {
            // Probes can raise this many times in a row (startup refresh, profile apply).
            // Coalesce them into one badge update instead of one per item.
            if (Interlocked.CompareExchange(ref _badgeUpdatePending, 1, 0) != 0)
            {
                return;
            }

            if (DispatcherQueue?.TryEnqueue(() =>
                {
                    Volatile.Write(ref _badgeUpdatePending, 0);
                    UpdateNavigationBadges();
                }) != true)
            {
                Volatile.Write(ref _badgeUpdatePending, 0);
            }
        }

        public void LoadExperiments()
        {
            
        }

        public bool IsFullscreen()
        {
            var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            AppWindow appWindow = AppWindow.GetFromWindowId(windowId);

            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Maximized)
                {
                    return true;
                }
            }
            return false;
        }

        public void LoadText()
        {
            // Updates
            UpdateTitleBar.Title = App.GetValueFromItemList("NewUpdateDesc");
            LearnMoreBtn.Content = App.GetValueFromItemList("LearnMore");

            // Navigation Items
            Home.Content = App.GetValueFromItemList("Home");
            NeedsAttentionText.Text = App.GetValueFromItemList("NeedsAttention");
            AudioMixer.Content = App.GetValueFromItemList("AudioMixer");
            InstallerText.Text = App.GetValueFromItemList("Installer");
            Uninstaller.Content = App.GetValueFromItemList("Uninstaller");
            PowerPlansText.Text = App.GetValueFromItemList("PowerPlans");
            GamesText.Text = App.GetValueFromItemList("Games");
            AdjustmentsText.Text = App.GetValueFromItemList("Adjustments");
            Gpu.Content = App.GetValueFromItemList("Gpu");
            Display.Content = App.GetValueFromItemList("Display");
            Specs.Content = App.GetValueFromItemList("Specs");
            DrivesCleaner.Content = App.GetValueFromItemList("DrivesCleaner");
            TweaksText.Text = App.GetValueFromItemList("Tweaks");
            GeneralConfigText.Text = App.GetValueFromItemList("GeneralConfig");
            InterfaceText.Text = App.GetValueFromItemList("Interface");
            WindowsText.Text = App.GetValueFromItemList("Windows");
            AdvancedText.Text = App.GetValueFromItemList("Advanced");
            SecurityText.Text = App.GetValueFromItemList("Security");
            TroubleshootingText.Text = App.GetValueFromItemList("Troubleshooting");
            Setting.Content = App.GetValueFromItemList("Settings");

            // Search Box
            SearchBox.PlaceholderText = App.GetValueFromItemList("SearchPlaceholder");

            // Initialize navigation badges
            UpdateNavigationBadges();
            UpdateNewBadges();
        }

        /// <summary>
        /// Shows or hides persisted NEW badges for flagged navigation tabs.
        /// </summary>
        public void UpdateNewBadges()
        {
            SetNewBadgeVisibility(InstallerNewBadgeBorder, "Installer");
            SetNewBadgeVisibility(PowerPlansNewBadgeBorder, "PowerPlans");
            SetNewBadgeVisibility(GamesNewBadgeBorder, "Games");
            SetNewBadgeVisibility(AdjustmentsNewBadgeBorder, "Customizations");
            SetNewBadgeVisibility(AdvancedNewBadgeBorder, "AdvancedConfigurations");
            SetNewBadgeVisibility(TweaksNewBadgeBorder, "Tweaks");
        }

        private static void SetNewBadgeVisibility(Border border, string tabId)
        {
            border.Visibility = NavigationNewBadgeService.ShouldShowNewBadge(tabId)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void MarkCurrentTabNewBadgeSeenIfNeeded()
        {
            if (NavigationNewBadgeService.MarkTabSeenForNavigationTag(App.CurrentCategory))
            {
                UpdateNewBadges();
            }
        }

        public void UpdateNeedsAttentionBadge(int count)
        {
            int boundedCount = Math.Max(0, count);
            NeedsAttentionBadge.Text = boundedCount > 99 ? "99+" : boundedCount.ToString();
            NeedsAttentionBadgeBorder.Visibility = boundedCount > 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            UpdateNeedsAttentionIcon(boundedCount > 0);
        }

        /// <summary>
        /// The tab doubles as a status light: a yellow warning triangle while anything needs
        /// reviewing, and a green checkmark once the list is clear.
        /// </summary>
        private void UpdateNeedsAttentionIcon(bool hasWarnings)
        {
            if (hasWarnings)
            {
                NeedsAttention.Icon = new FontIcon
                {
                    Glyph = "\uE7BA",
                    Foreground = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0xF4, 0xB4, 0x00))
                };
            }
            else
            {
                NeedsAttention.Icon = new ImageIcon
                {
                    Source = ImageSourceCache.Get("ms-appx:///assets/Icons/AttentionCheckmark.png")
                };
            }
        }

        public void UpdateInstallerUpdateBadge(int count)
        {
            int boundedCount = Math.Max(0, count);
            InstallerUpdateBadge.Text = boundedCount > 99 ? "99+" : boundedCount.ToString();
            InstallerUpdateBadgeBorder.Visibility = boundedCount > 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        /// <summary>
        /// Probes configuration states in the background and applies them on the UI
        /// thread. Called once after startup; pages refresh their own items when loaded.
        /// </summary>
        private void RefreshConfigurationStatesInBackground()
        {
            DispatcherQueue dispatcher = DispatcherQueue;
            List<ConfigurationItemViewModel> configItems =
                App._host.Services.GetServices<ConfigurationItemViewModel>().ToList();
            List<MultiOptionConfigurationItemViewModel> multiItems =
                App._host.Services.GetServices<MultiOptionConfigurationItemViewModel>().ToList();

            _ = Task.Run(() =>
            {
                Parallel.ForEach(configItems, item =>
                {
                    int version = item.StateVersion;
                    try
                    {
                        bool detected = item.ProbeCurrentSetting();
                        dispatcher.TryEnqueue(() => item.TryApplyProbedSetting(detected, version));
                    }
                    catch (Exception exception)
                    {
                        dispatcher.TryEnqueue(() => item.TryApplyProbeFailure(exception, version));
                    }
                });

                Parallel.ForEach(multiItems, item =>
                {
                    int version = item.StateVersion;
                    try
                    {
                        string detected = item.ProbeCurrentSetting();
                        dispatcher.TryEnqueue(() => item.TryApplyProbedSetting(detected, version));
                    }
                    catch (Exception exception)
                    {
                        dispatcher.TryEnqueue(() => item.TryApplyProbeFailure(exception, version));
                    }
                });

                // The stores are keyed services, so ConfigurationStore.CurrentSettingChanged
                // has no subscribers; refresh the counters once all results are applied.
                dispatcher.TryEnqueue(UpdateNavigationBadges);
            });
        }

        private async Task RefreshNeedsAttentionBadgeAsync()
        {
            try
            {
                NeedsAttentionService service = App._host.Services.GetRequiredService<NeedsAttentionService>();
                NeedsAttentionSnapshot snapshot = await service.GetStartupSnapshotAsync();
                DispatcherQueue.TryEnqueue(() => UpdateNeedsAttentionBadge(snapshot.Items.Count));
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "[NeedsAttention] Startup badge could not be refreshed.");
            }
        }

        /// <summary>
        /// Updates the navigation badge counters showing enabled/total settings per category.
        /// </summary>
        public void UpdateNavigationBadges()
        {
            try
            {
                var configItems = App._host?.Services?.GetServices<ConfigurationItemViewModel>()?.ToList();
                if (configItems == null || configItems.Count == 0) return;

                UpdateBadgeForTypes(
                    TweaksBadge,
                    TweaksBadgeBorder,
                    configItems,
                    ConfigurationType.TweaksPerformanceSubMenu,
                    ConfigurationType.TweaksNetworkPowerSubMenu,
                    ConfigurationType.TweaksPrivacySubMenu,
                    ConfigurationType.TweaksInterfaceSubMenu);
                UpdateBadgeForType(GeneralBadge, GeneralBadgeBorder, configItems, ConfigurationType.General);
                UpdateBadgeForType(InterfaceBadge, InterfaceBadgeBorder, configItems, ConfigurationType.Interface);
                UpdateBadgeForType(WindowsBadge, WindowsBadgeBorder, configItems, ConfigurationType.Windows);
                UpdateBadgeForType(AdvancedBadge, AdvancedBadgeBorder, configItems, ConfigurationType.Advanced);
                UpdateBadgeForType(SecurityBadge, SecurityBadgeBorder, configItems, ConfigurationType.Security);
                UpdateBadgeForType(TroubleshootingBadge, TroubleshootingBadgeBorder, configItems, ConfigurationType.Troubleshooting);
            }
            catch (Exception ex)
            {
                App.logger?.Warn(ex, "Failed to update navigation badges.");
            }
        }

        private void UpdateBadgeForType(TextBlock badge, Border border, List<ConfigurationItemViewModel> items, ConfigurationType type)
        {
            UpdateBadgeForTypes(badge, border, items, type);
        }

        private void UpdateBadgeForTypes(TextBlock badge, Border border, List<ConfigurationItemViewModel> items, params ConfigurationType[] types)
        {
            var typeItems = items.Where(x => types.Contains(x.Type)).ToList();
            if (typeItems.Count == 0)
            {
                border.Visibility = Visibility.Collapsed;
                return;
            }

            int enabled = typeItems.Count(x => x.CurrentSetting);
            int total = typeItems.Count;
            badge.Text = $"{enabled}/{total}";
            border.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Gets the window Xaml root for ContentDialogs
        /// </summary>
        /// <returns></returns>
        public XamlRoot GetXamlRoot()
        {
            return this.Content.XamlRoot;
        }

        #region Navigation Control
        /// <summary>
        /// navigates to the correct page when a navigation item is clicked
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="args"></param>
        private void NavigationViewControl_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (_isSynchronizingNavigationSelection || _isNavigating)
            {
                return;
            }

            string selectedItem = args.SelectedItemContainer?.Tag?.ToString();
            if (string.IsNullOrWhiteSpace(selectedItem) ||
                string.Equals(App.CurrentCategory, selectedItem, StringComparison.Ordinal))
            {
                return;
            }

            Type destination = selectedItem switch
            {
                "SettingsPage" => typeof(SettingsPage),
                "DTToolKit.Views.NeedsAttentionPage" => typeof(NeedsAttentionPage),
                "DTToolKit.Views.AudioMixerPage" => typeof(AudioMixerPage),
                "DTToolKit.Views.AppFetchPage" => typeof(AppFetchPage),
                "DTToolKit.Views.UninstallerPage" => typeof(UninstallerPage),
                "DTToolKit.Views.PowerPlansPage" => typeof(PowerPlansPage),
                "DTToolKit.Views.GamesPage" => typeof(GamesPage),
                "DTToolKit.Views.AdjustmentsPage" => typeof(AdjustmentsPage),
                "DTToolKit.Views.GpuPage" => typeof(GpuPage),
                "DTToolKit.Views.DisplayPage" => typeof(DisplayPage),
                "DTToolKit.Views.SpecsPage" => typeof(SpecsPage),
                "DTToolKit.Views.DrivesCleanerPage" => typeof(DrivesCleanerPage),
                "DTToolKit.Views.HomePage" => typeof(HomePage),
                _ => typeof(ConfigPage)
            };

            string previousCategory = App.CurrentCategory;
            App.CurrentCategory = selectedItem;
            if (!Navigate(destination))
            {
                App.CurrentCategory = previousCategory;
                NavigateTo();
            }

            App.XamlRoot = this.Content.XamlRoot;
        }

        /// <summary>
        /// Navigates the ContentFrame to the selected page
        /// </summary>
        /// <param name="tag"></param>
        private bool Navigate(
            Type type,
            NavigationTransitionInfo transitionInfo = null,
            object parameter = null)
        {
            if (type is null || ContentFrame is null || _isNavigating)
            {
                return false;
            }

            if (ContentFrame.SourcePageType == type && type != typeof(ConfigPage) && parameter is null)
            {
                return true;
            }

            try
            {
                _isNavigating = true;
                bool navigated = ContentFrame.Navigate(
                    type,
                    parameter ?? App.CurrentCategory,
                    // Entrance is cheaper than DrillIn: no scaling pass over the new
                    // content, so tab switches don't jank while layout settles.
                    transitionInfo ?? new EntranceNavigationTransitionInfo());
                if (navigated)
                {
                    TrimMainFrameHistory();
                }

                return navigated;
            }
            catch (Exception exception)
            {
                App.logger.Error(exception, $"Navigation to {type.FullName} failed.");
                return false;
            }
            finally
            {
                _isNavigating = false;
            }
        }

        public void NavigateToPage(Type destination, string category, object parameter = null)
        {
            if (destination is null || string.IsNullOrWhiteSpace(category))
            {
                return;
            }

            string previousCategory = App.CurrentCategory;
            App.CurrentCategory = category;
            if (!Navigate(destination, parameter: parameter))
            {
                App.CurrentCategory = previousCategory;
                NavigateTo();
            }
        }

        /// <summary>
        /// Forces a fresh GpuPage instance after display-driver install surface loss,
        /// restoring the prior vendor workspace state.
        /// </summary>
        public void ForceRebuildGpuPage(Models.GpuDrivers.GpuPageUiRestoreState state)
        {
            if (state is null || ContentFrame is null)
            {
                return;
            }

            App.CurrentCategory = "DTToolKit.Views.GpuPage";
            try
            {
                _isNavigating = true;
                ContentFrame.Navigate(
                    typeof(GpuPage),
                    state,
                    new SuppressNavigationTransitionInfo());
                TrimMainFrameHistory();
                NavigateTo();
            }
            catch (Exception exception)
            {
                App.logger.Error(exception, "Forced GPU page rebuild failed.");
            }
            finally
            {
                _isNavigating = false;
            }
        }

        private void TrimMainFrameHistory()
        {
            for (int index = 0; index < ContentFrame.BackStack.Count; index++)
            {
                Type pageType = ContentFrame.BackStack[index].SourcePageType;
                if (                    pageType != typeof(AppFetchPage) &&
                    pageType != typeof(UninstallerPage) &&
                    pageType != typeof(PowerPlansPage) &&
                    pageType != typeof(GamesPage) &&
                    pageType != typeof(AdjustmentsPage))
                {
                    continue;
                }

                for (int laterIndex = index + 1; laterIndex < ContentFrame.BackStack.Count; laterIndex++)
                {
                    if (ContentFrame.BackStack[laterIndex].SourcePageType != pageType)
                    {
                        continue;
                    }

                    ContentFrame.BackStack.RemoveAt(index);
                    index--;
                    break;
                }
            }

            while (ContentFrame.BackStack.Count > MaximumMainFrameHistoryEntries)
            {
                ContentFrame.BackStack.RemoveAt(0);
            }
        }

        public void GoBack()
        {
            if (ContentFrame.CanGoBack) ContentFrame.GoBack();
        }
        public void NavigationViewControl_BackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
        {
            if (ContentFrame.CanGoBack) ContentFrame.GoBack();
        }

        private void ContentFrame_Navigated(object sender, NavigationEventArgs e)
        {
            var page = e.SourcePageType;
            int selectedSection = page == typeof(HomePage) ? 0 :
                page == typeof(NewProfilePage) ? 3 : page == typeof(SettingsPage) ? 4 :
                page == typeof(ConfigPage) || page == typeof(SubSection) || page == typeof(AdjustmentsPage) ? 2 : 1;
            bool overview = selectedSection == 0;
            AppTitleBar.Height = 44;
            AppTitle.FontSize = overview ? 14 : 18;
            SearchBox.Width = overview ? 320 : 230;
            SectionButtons.Spacing = overview ? 4 : 12;
            for (int i = 0; i < SectionButtons.Children.Count; i++)
            {
                if (SectionButtons.Children[i] is not Button tab) continue;
                bool active = i == selectedSection;
                tab.Height = 44;
                tab.BorderThickness = new Thickness(0, 0, 0, active ? 2 : 0);
                tab.BorderBrush = (Brush)Application.Current.Resources["DtCopperBrush"];
                tab.Foreground = (Brush)Application.Current.Resources[active ? "DtCopperBrush" :
                    overview ? "DtTextSecondaryBrush" : "DtTextPrimaryBrush"];
            }

            if (e.Parameter is string category && !string.IsNullOrWhiteSpace(category))
            {
                App.CurrentCategory = category;
            }

            MarkCurrentTabNewBadgeSeenIfNeeded();
            NavigateTo();
        }

        private void ContentFrame_NavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            App.logger.Error(e.Exception, $"The content frame could not navigate to {e.SourcePageType?.FullName ?? "an unknown page"}.");
            e.Handled = true;
            NavigateTo();
        }

        private void NavigateTo()
        {
            if (ContentFrame is null || NavigationViewControl is null)
            {
                return;
            }

            NavigationViewControl.IsBackEnabled = ContentFrame.CanGoBack;
            NavigationViewControl.Header = null;

            if (ContentFrame.SourcePageType == typeof(Views.SettingsPage))
            {
                NavigationViewItem settingsItem = NavigationViewControl.FooterMenuItems
                    .OfType<NavigationViewItem>()
                    .FirstOrDefault(n => string.Equals(n.Tag?.ToString(), "SettingsPage", StringComparison.Ordinal));
                SynchronizeNavigationSelection(settingsItem);
                return;
            }
            if (ContentFrame.SourcePageType != typeof(Views.SubSection))
            {
                NavigationViewItem matchingItem = NavigationViewControl.MenuItems
                    .OfType<NavigationViewItem>()
                    .FirstOrDefault(n => string.Equals(
                        n.Tag?.ToString(),
                        App.CurrentCategory,
                        StringComparison.Ordinal));
                if (matchingItem is null)
                {
                    App.logger.Error($"No matching NavigationViewItem found for category: {App.CurrentCategory}");
                    return;
                }

                SynchronizeNavigationSelection(matchingItem);
            }
        }

        private void SynchronizeNavigationSelection(NavigationViewItem item)
        {
            if (item is null || ReferenceEquals(NavigationViewControl.SelectedItem, item))
            {
                return;
            }

            try
            {
                _isSynchronizingNavigationSelection = true;
                NavigationViewControl.SelectedItem = item;
            }
            finally
            {
                _isSynchronizingNavigationSelection = false;
            }
        }
        #endregion Navigation Control

        private void AppTitleBar_PaneToggleRequested(Microsoft.UI.Xaml.Controls.TitleBar sender, object args)
        {
            NavigationViewControl.IsPaneOpen = !NavigationViewControl.IsPaneOpen;
        }


        /// <summary>
        /// Creates a ContentDialog with the required type
        /// </summary>
        /// <param name="type">type of content dialog</param>
        /// <exception cref="Exception"></exception>
        public async void ContentDialogContoller(string type)
        {
            string title = "", desc = "", primBtnTxt = "";
            ICommand command = null;

            switch (type)
            {
                case "newUpdate":
                    title = App.GetValueFromItemList("NewUpdate");
                    desc = App.GetValueFromItemList("NewUpdateDesc");
                    primBtnTxt = App.GetValueFromItemList("Yes");
                    command = new AsyncRelayCommand(DTToolKitUpdateHelper.InstallUpdateAsync);
                    break;
                case "restartApp":
                    title = App.GetValueFromItemList("RestartApp");
                    desc = App.GetValueFromItemList("RestartAppDesc");
                    primBtnTxt = App.GetValueFromItemList("RestartAppBtn");
                    command = new RelayCommand(ComputerStateHelper.RestartApp);
                    break;
                case "restart":
                    title = App.GetValueFromItemList("RestartPC");
                    desc = App.GetValueFromItemList("RestartPCDesc");
                    primBtnTxt = App.GetValueFromItemList("RestartAppBtn");
                    command = new RelayCommand(ComputerStateHelper.RestartComputer);
                    break;
                case "logoff":
                    title = App.GetValueFromItemList("RelogApply");
                    desc = App.GetValueFromItemList("RelogApplyDesc");
                    primBtnTxt = App.GetValueFromItemList("RelogBtn");
                    command = new RelayCommand(ComputerStateHelper.LogOffComputer);
                    break;
                case "restartExplorer":
                    title = App.GetValueFromItemList("RestartExplorer");
                    desc = App.GetValueFromItemList("RestartExplorerDesc");
                    primBtnTxt = App.GetValueFromItemList("RestartExplorerBtn");
                    command = new RelayCommand(() =>
                    {
                        try
                        {
                            CommandPromptHelper.RestartExplorer();
                        }
                        catch (Exception exception)
                        {
                            App.logger.Error(exception, "[UI] Restart Explorer failed.");
                        }
                    });
                    break;
                default:
                    throw new Exception("ContentDialog type was not set or does not match any possible type");
            }
            await DispatcherQueue.EnqueueAsync(() =>
            {
                ContentDialog dialog = new ContentDialog();

                // XamlRoot must be set in the case of a ContentDialog running in a Desktop app
                dialog.XamlRoot = App.XamlRoot;
                dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
                dialog.Title = title;
                dialog.Content = desc;
                dialog.PrimaryButtonText = primBtnTxt;
                dialog.CloseButtonText = App.GetValueFromItemList("Later");
                dialog.DefaultButton = ContentDialogButton.Primary;
                dialog.PrimaryButtonCommand = command;

                try
                {
                    var result = dialog.ShowAsync();
                }
                catch
                { App.logger.Error("Program tried to open more than one ContentDialog"); }
            });
        }

        /// <summary>
        /// Sets the window position and size
        /// </summary>
        private void ApplyWindowIcon()
        {
            string iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "logo", "DTToolKit.ico");
            if (File.Exists(iconPath))
            {
                AppWindow.SetIcon(iconPath);
            }
        }

        private void SetWindowPosSize()
        {
            int screenWidth = GetSystemMetrics(SM_CXSCREEN);
            int screenHeight = GetSystemMetrics(SM_CYSCREEN);
            int width, height;
            bool usingSavedSize;
            try
            {
                width = int.Parse((string)RegistryHelper.GetValue(@"HKLM\SOFTWARE\DTToolKit", "AppWidth"));
                height = int.Parse((string)RegistryHelper.GetValue(@"HKLM\SOFTWARE\DTToolKit", "AppHeight"));
                if (width < PersistableMinimumWidth || height < PersistableMinimumHeight)
                {
                    throw new FormatException(
                        $"Saved window dimensions {width}x{height} are below the persistable minimum {PersistableMinimumWidth}x{PersistableMinimumHeight}.");
                }

                usingSavedSize = true;
            }
            catch (Exception ex)
            {
                width = DefaultWindowWidth;
                height = DefaultWindowHeight;
                usingSavedSize = false;
                App.logger.Warn("Window size values were incorrect. Using in-memory defaults for this launch.\n\n" + ex.Message);
            }

            if (!usingSavedSize)
            {
                if (screenWidth != 1920)
                {
                    width = (int)Math.Round((screenWidth / 1920d) * DefaultWindowWidth);
                }
                if (screenHeight != 1080)
                {
                    height = (int)Math.Round((screenHeight / 1080d) * DefaultWindowHeight);
                }
            }

            int maxWidth = Math.Max(MinimumWindowWidth, screenWidth);
            int maxHeight = Math.Max(MinimumWindowHeight, screenHeight);
            width = Math.Clamp(width, MinimumWindowWidth, maxWidth);
            height = Math.Clamp(height, MinimumWindowHeight, maxHeight);

            double centerX = (screenWidth - width) / 2;
            double centerY = (screenHeight - height) / 2;

            AppWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
            this.Move((int)centerX, (int)centerY);
        }
        /// <summary>
        /// Formats a double into an int 
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        private int FormatDoubleInt(double value)
        {
            string valueString = value.ToString();
            string[] valueArr = valueString.Split('.');
            return int.Parse(valueArr[0]);
        }

        public void GetWindowSize(out int width, out int height)
        {
            width = AppWindow.Size.Width;
            height = AppWindow.Size.Height;
        }

        internal bool IsPersistableWindowSize(int width, int height) =>
            width >= PersistableMinimumWidth && height >= PersistableMinimumHeight;

        //[DllImport("user32.dll", SetLastError = true)]
        //private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        int timesClicked;
        private void NavigationPaneButton_Click(object sender, RoutedEventArgs e)
        {
            if (timesClicked == 10)
            {
                App.f_window = new FWindow();
                App.f_window.Activate();
                timesClicked = 0;
            }
            else
            {
                timesClicked++;
            }
        }

        #region Search experiment
        private void AutoSuggestBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        {
            var configItem = RootList.Where(item => item.Name == args.SelectedItem.ToString()).FirstOrDefault();
            if (configItem is null) return;
            
            string type = configItem.Type.ToString();
            if (configItem is not null)
            {
                // Search bar logic. WIP.
                if (type.Contains("SubMenu"))
                {
                    SettingsCard settingCard = new SettingsCard();
                    try
                    {
                        IEnumerable<ConfigurationSubMenuViewModel> items = App._host.Services.GetServices<ConfigurationSubMenuViewModel>();
                        ConfigurationSubMenuViewModel itemViewModel = items.Where(vm => vm.Key == type).First();
                        ConfigurationSubMenuViewModel rootItemViewModel = null;
                        DataTemplate template = new DataTemplate();
                        ObservableCollection<Folder> folders = new ObservableCollection<Folder>();
                        while (type.Contains("SubMenu"))
                        {
                            string itemViewModelType = itemViewModel.Type.ToString();
                            folders.Add(new Folder() { Name = itemViewModel.Name });
                            if (rootItemViewModel is null) rootItemViewModel = items.Where(vm => vm.Key == type).First();
                            if (itemViewModelType.Contains("SubMenu"))
                            {
                                type = itemViewModelType;
                                itemViewModel = items.Where(vm => vm.Key == type).First();
                                configItem = itemViewModel;
                            }
                            else
                            {
                                folders.Add(new Folder() { Name = itemViewModelType });
                                type = itemViewModelType;
                            }
                        }
                    //folders.Remove(folders.First());
                    // Set the item key to highlight after navigation
                    App.SearchHighlightItemKey = configItem.Key;
                    
                    ContentFrame.Navigate(typeof(SubSection), new Tuple<ConfigurationSubMenuViewModel, DataTemplate, object>
                        (rootItemViewModel, template, new ObservableCollection<Folder>(folders.Reverse())), new SlideNavigationTransitionInfo()
                        { Effect = SlideNavigationTransitionEffect.FromRight });
                    }
                    catch (Exception ex)
                    {
                        App.logger.Error(ex.Message + ": An exception was thrown when trying to open a submenu:\n\n" + ex.InnerException);
                    }
                }
                else
                {
                    // Set the item key to highlight after navigation
                    App.SearchHighlightItemKey = configItem.Key;
                    
                    NavigationViewControl.SelectedItem = NavigationViewControl.MenuItems
                                    .OfType<NavigationViewItem>()
                                    .First(n => n.Tag.Equals(configItem.Type.ToString()));
                    App.CurrentCategory = configItem.Type.ToString();
                    Navigate(typeof(Views.ConfigPage));
                }
            }
            
            // Clear the search box after selection
            sender.Text = string.Empty;
        }

        private void AutoSuggestBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            // Since selecting an item will also change the text,
            // only listen to changes caused by user entering text.
            if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            {
                var suitableItems = new List<string>();
                var splitText = sender.Text.ToLower().Split(" ");
                foreach (var viewModel in RootList)
                {
                    var found = splitText.All((key) =>
                    {
                        return viewModel.Name.ToLower().Contains(key);
                    });
                    if (found)
                    {
                        suitableItems.Add(viewModel.Name);
                    }
                }
                if (suitableItems.Count == 0)
                {
                    suitableItems.Add("No results found");
                }
                sender.ItemsSource = suitableItems;
            }
        }
        #endregion Search experiment

        private void TopNav_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string tag && ContentFrame != null)
            {
                if (tag.StartsWith("Config:", StringComparison.Ordinal))
                {
                    App.CurrentCategory = tag.Substring("Config:".Length);
                    ContentFrame.Navigate(typeof(ConfigPage));
                    return;
                }

                Type pageType = tag switch
                {
                    "HomePage" => typeof(HomePage),
                    "DisplayPage" => typeof(DisplayPage),
                    "AudioMixerPage" => typeof(AudioMixerPage),
                    "NeedsAttentionPage" => typeof(NeedsAttentionPage),
                    "AppFetchPage" => typeof(AppFetchPage),
                    "UninstallerPage" => typeof(UninstallerPage),
                    "PowerPlansPage" => typeof(PowerPlansPage),
                    "GamesPage" => typeof(GamesPage),
                    "GpuPage" => typeof(GpuPage),
                    "SpecsPage" => typeof(SpecsPage),
                    "DrivesCleanerPage" => typeof(DrivesCleanerPage),
                    "NewProfilePage" => typeof(NewProfilePage),
                    "SettingsPage" => typeof(SettingsPage),
                    "AdjustmentsPage" => typeof(AdjustmentsPage),
                    _ => null
                };
                if (pageType != null)
                {
                    string category = tag == "AdjustmentsPage"
                        ? "DTToolKit.Views.AdjustmentsPage"
                        : $"DTToolKit.Views.{tag}";
                    NavigateToPage(pageType, category);
                }
            }
        }

        private void DisplayMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (ContentFrame is null) return;
            App.CurrentCategory = "DTToolKit.Views.DisplayPage";
            ContentFrame.Navigate(typeof(DisplayPage), App.CurrentCategory,
                new Microsoft.UI.Xaml.Media.Animation.EntranceNavigationTransitionInfo());
            NavigateTo();
        }

    }
}

