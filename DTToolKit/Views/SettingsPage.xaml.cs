using DTToolKit.Models;
using DTToolKit.Services;
using DTToolKit.Services.DtosUpdate;
using DTToolKit.Services.DTToolKitUpdate;
using DTToolKit.Utils;
using DTToolKit.ViewModels;
using CommunityToolkit.WinUI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog.LayoutRenderers;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace DTToolKit.Views
{
    public sealed partial class SettingsPage : Page
    {
        private CancellationTokenSource _lifetimeCancellation = new();
        private bool _isPageLoaded;

        public bool KeepBackground_State { get; private set; }
        public bool DiscordRpc_State { get; private set; }
        private ContextMenuState _contextMenuState;

        public string Version
        {
            get
            {
                return App.Version ?? "Unknown";
            }
        }

        public SettingsPage()
        {
            this.InitializeComponent();
            
            try
            {
                KeepBackground_State = RegistryHelper.IsMatch("HKLM\\SOFTWARE\\DTToolKit", "KeepInBackground", 1);
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to load KeepBackground state: {ex.Message}");
                KeepBackground_State = false;
            }

            try
            {
                // Discord RPC is enabled by default (1), so we check if it's NOT disabled (0)
                DiscordRpc_State = !RegistryHelper.IsMatch("HKLM\\SOFTWARE\\DTToolKit", "DiscordRpcDisabled", 1);
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to load Discord RPC state: {ex.Message}");
                DiscordRpc_State = true; // Default to enabled
            }

            // Attach after assigning the persisted state. A programmatic IsOn
            // change must never be interpreted as a user preference change.
            BackgroundToggle.IsOn = KeepBackground_State;
            BackgroundToggle.Toggled += KeepBackground_Toggled;

            DiscordRpcToggle.IsOn = DiscordRpc_State;
            DiscordRpcToggle.Toggled += DiscordRpc_Toggled;

            // Initialize context menu toggle state. RefreshContextMenuState attaches the
            // Toggled handler itself, so it must not be attached again here.
            RefreshContextMenuState();

            DtosUpdateNotifyToggle.IsOn = DtosUpdateChecker.Default.Settings.IsEnabled;
            DtosUpdateNotifyToggle.Toggled += DtosUpdateNotifyToggle_Toggled;
            RefreshDtosUpdateStatusText();

            DTToolKitUpdateNotifyToggle.IsOn = DTToolKitUpdateChecker.Default.Settings.IsEnabled;
            DTToolKitUpdateNotifyToggle.Toggled += DTToolKitUpdateNotifyToggle_Toggled;
            RefreshDTToolKitUpdateStatusText();

            try
            {
                SteamGridDbApiKeyBox.Text = Services.Games.GameArtworkService.GetConfiguredApiKey() ?? string.Empty;
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to load SteamGridDB API key: {ex.Message}");
                SteamGridDbApiKeyBox.Text = string.Empty;
            }

            try
            {
                this.DataContext = new SettingsPageViewModel();
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to create SettingsPageViewModel: {ex.Message}");
            }

            LoadText();
            LoadPreferredGitHubRepository();
            ApplyPreferredGitHubRepositoryUi();
            LoadSystemInformation();

            DtosGitHubLink.NavigateUri = new Uri(CommunityLinks.DtosRepoUrl);
            DiscordCommunityLink.NavigateUri = new Uri(CommunityLinks.DiscordInviteUrl);

            Loaded += SettingsPage_Loaded;
            Unloaded += SettingsPage_Unloaded;
        }

        private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (_lifetimeCancellation.IsCancellationRequested)
            {
                _lifetimeCancellation.Dispose();
                _lifetimeCancellation = new CancellationTokenSource();
            }

            _isPageLoaded = true;

            // Refresh context menu state when page regains focus
            RefreshContextMenuState();
        }

        private void SettingsPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _isPageLoaded = false;
            _lifetimeCancellation.Cancel();
        }

        public void LoadText()
        {
            try
            {
                // Default text loading
                TitleTxt.Text = App.GetValueFromItemList("Settings");
                BehaviorHeader.Text = App.GetValueFromItemList("Behavior");
                BackgroundDescription.Header = App.GetValueFromItemList("Settings_BackgroundDesc");
                DiscordRpcCard.Header = App.GetValueFromItemList("Settings_DiscordRpc");
                DiscordRpcCard.Description = App.GetValueFromItemList("Settings_DiscordRpcDesc");
                ContextMenuCard.Header = App.GetValueFromItemList("Settings_ContextMenu");
                ContextMenuCard.Description = App.GetValueFromItemList("Settings_ContextMenuDesc");
                SteamGridDbCard.Header = App.GetValueFromItemList("Settings_SteamGridDb");
                SteamGridDbCard.Description = App.GetValueFromItemList("Settings_SteamGridDbDesc");
                SteamGridDbApiKeyBox.PlaceholderText = App.GetValueFromItemList("Settings_SteamGridDbPlaceholder");
                DefaultGitHubRepoCard.Header = App.GetValueFromItemList("Settings_DefaultGitHubRepo");
                DefaultGitHubRepoCard.Description = App.GetValueFromItemList("Settings_DefaultGitHubRepoDesc");
                DefaultGitHubRepoDTToolKitItem.Content = App.GetValueFromItemList("Settings_DefaultGitHubRepo_DTToolKit");
                DefaultGitHubRepoDtosItem.Content = App.GetValueFromItemList("Settings_DefaultGitHubRepo_Dtos");
                AboutHeader.Text = App.GetValueFromItemList("About");
                toCloneRepoCard.Header = App.GetValueFromItemList("CloneRepoCard");
                bugRequestCard.Header = App.GetValueFromItemList("BugReportCard");
                WarningHeader.Header = App.GetValueFromItemList("WarningHeader");
                LanguageHeader.Header = App.GetValueFromItemList("Language");
                DtosUpdateNotifyCard.Header = App.GetValueFromItemList("DtosUpdate_NotifyToggle");
                DtosUpdateNotifyCard.Description = App.GetValueFromItemList("DtosUpdate_NotifyToggleDesc");
                DtosUpdateCheckCard.Header = App.GetValueFromItemList("DtosUpdate_CheckNow");
                DtosUpdateCheckCard.Description = App.GetValueFromItemList("DtosUpdate_CheckNowDesc");
                DtosCheckUpdateButton.Content = App.GetValueFromItemList("DtosUpdate_CheckNowBtn");
                DtosViewReleaseButton.Content = App.GetValueFromItemList("DtosUpdate_ViewRelease");
                RefreshDtosUpdateStatusText();
                DTToolKitUpdateNotifyCard.Header = App.GetValueFromItemList("DTToolKitUpdate_NotifyToggle");
                DTToolKitUpdateNotifyCard.Description = App.GetValueFromItemList("DTToolKitUpdate_NotifyToggleDesc");
                DTToolKitUpdateCheckCard.Header = App.GetValueFromItemList("DTToolKitUpdate_CheckNow");
                DTToolKitUpdateCheckCard.Description = App.GetValueFromItemList("DTToolKitUpdate_CheckNowDesc");
                DTToolKitCheckUpdateButton.Content = App.GetValueFromItemList("DTToolKitUpdate_CheckNowBtn");
                DTToolKitViewReleaseButton.Content = App.GetValueFromItemList("DTToolKitUpdate_ViewRelease");
                RefreshDTToolKitUpdateStatusText();
                SystemInfo.Header = App.GetValueFromItemList("SystemInfo");
                SystemInfo.Description = App.GetValueFromItemList("SystemInfo_ReadOnly");

                // Experiments
                ExperimentalHeader.Text = App.GetValueFromItemList("ExperimentsHeader");
                ExperimentsExpander.Header = App.GetValueFromItemList("ExperimentsCardHeader");
                ExperimentsExpander.Description = App.GetValueFromItemList("ExperimentsCardDescription");
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to load settings text: {ex.Message}");
            }
        }

        private void LoadSystemInformation()
        {
            try
            {
                ISystemInformationService detector = App._host.Services.GetRequiredService<ISystemInformationService>();
                SystemInformationSnapshot snapshot = detector.Detect();

                WindowsIdentityText.Text = WindowsVersionService.FormatDetected(WindowsVersionService.Current)
                    + $" • {snapshot.Architecture}";

                if (snapshot.CustomWindowsBuild is not null)
                {
                    CustomWindowsIdentityText.Text = $"{App.GetValueFromItemList("SystemInfo_CustomBuild")}: "
                        + snapshot.CustomWindowsBuild.DisplayName;
                    CustomWindowsIdentityText.Visibility = Visibility.Visible;
                }
                else
                {
                    CustomWindowsIdentityText.Visibility = Visibility.Collapsed;
                }

                string playbookText = snapshot.Playbook.Status switch
                {
                    PlaybookDetectionStatus.Detected => string.IsNullOrWhiteSpace(snapshot.Playbook.Version)
                        ? snapshot.Playbook.Name ?? App.GetValueFromItemList("SystemInfo_NotDetected")
                        : $"{snapshot.Playbook.Name} {snapshot.Playbook.Version}",
                    PlaybookDetectionStatus.Conflicting => App.GetValueFromItemList("SystemInfo_Conflicting"),
                    _ => App.GetValueFromItemList("SystemInfo_NotDetected")
                };

                PlaybookIdentityText.Text = $"{App.GetValueFromItemList("SystemInfo_Playbook")}: {playbookText}";
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to display detected Windows and playbook information.");
                WindowsIdentityText.Text = $"{App.GetValueFromItemList("SystemInfo_Windows")}: "
                    + App.GetValueFromItemList("SystemInfo_NotDetected");
                CustomWindowsIdentityText.Visibility = Visibility.Collapsed;
                PlaybookIdentityText.Text = $"{App.GetValueFromItemList("SystemInfo_Playbook")}: "
                    + App.GetValueFromItemList("SystemInfo_NotDetected");
            }
        }

        private void KeepBackground_Toggled(object sender, RoutedEventArgs e)
        {
            SettingsBehaviorHelper.KeepBackground_Toggled(sender, e);
        }

        private void DiscordRpc_Toggled(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleSwitch toggle) return;

            try
            {
                // Store the inverse: DiscordRpcDisabled = 1 means RPC is OFF
                RegistryHelper.SetValue(
                    @"HKLM\SOFTWARE\DTToolKit",
                    "DiscordRpcDisabled",
                    toggle.IsOn ? 0 : 1,
                    Microsoft.Win32.RegistryValueKind.DWord);

                App.ContentDialogCaller("restartApp");
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to save Discord RPC state: {ex.Message}");
            }
        }

        private void RefreshContextMenuState()
        {
            ContextMenuDetectionResult detection = ContextMenuService.DetectCurrentState();
            _contextMenuState = detection.State;

            // Detach handler to prevent triggering during programmatic update
            ContextMenuToggle.Toggled -= ContextMenuToggle_Toggled;

            switch (detection.State)
            {
                case ContextMenuState.On:
                    ContextMenuToggle.IsOn = true;
                    ContextMenuToggle.IsEnabled = true;
                    ContextMenuStatusText.Visibility = Visibility.Collapsed;
                    break;

                case ContextMenuState.Off:
                    ContextMenuToggle.IsOn = false;
                    ContextMenuToggle.IsEnabled = true;
                    ContextMenuStatusText.Visibility = Visibility.Collapsed;
                    break;

                case ContextMenuState.Modified:
                    // Show as "on" since something exists, but warn the user
                    ContextMenuToggle.IsOn = true;
                    ContextMenuToggle.IsEnabled = true;
                    ContextMenuStatusText.Text = App.GetValueFromItemList("Settings_ContextMenuOutOfDate");
                    ContextMenuStatusText.Visibility = Visibility.Visible;
                    break;

                case ContextMenuState.Error:
                    ContextMenuToggle.IsOn = false;
                    ContextMenuToggle.IsEnabled = false;
                    ContextMenuStatusText.Text = App.GetValueFromItemList("Settings_ContextMenuUnknown");
                    ContextMenuStatusText.Visibility = Visibility.Visible;
                    break;
            }

            ContextMenuToggle.Toggled += ContextMenuToggle_Toggled;
        }

        private async void ContextMenuToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleSwitch toggle)
            {
                return;
            }

            bool targetOn = toggle.IsOn;

            // Disable toggle while processing
            toggle.IsEnabled = false;
            ContextMenuStatusText.Visibility = Visibility.Collapsed;

            try
            {
                ContextMenuOperationResult result = await Task.Run(() =>
                    targetOn ? ContextMenuService.Enable() : ContextMenuService.Disable());

                if (!_isPageLoaded)
                {
                    return;
                }

                if (result.Success)
                {
                    _contextMenuState = result.DetectedState.State;
                    ContextMenuStatusText.Visibility = Visibility.Collapsed;
                }
                else
                {
                    // Operation failed - revert toggle to detected state and show warning
                    App.logger.Warn($"[ContextMenu] Toggle operation failed: {result.FailedStep}");

                    _contextMenuState = result.DetectedState.State;

                    // Detach to prevent re-triggering
                    toggle.Toggled -= ContextMenuToggle_Toggled;
                    toggle.IsOn = result.DetectedState.State is ContextMenuState.On or ContextMenuState.Modified;
                    toggle.Toggled += ContextMenuToggle_Toggled;

                    ContextMenuStatusText.Text = result.FailedStep ?? App.GetValueFromItemList("Settings_ContextMenuUnknown");
                    ContextMenuStatusText.Visibility = Visibility.Visible;
                }
            }
            catch (Exception exception)
            {
                App.logger.Error(exception, "[ContextMenu] Unexpected error during toggle.");

                if (_isPageLoaded)
                {
                    // Refresh to get actual state
                    RefreshContextMenuState();
                }
            }
            finally
            {
                if (_isPageLoaded)
                {
                    toggle.IsEnabled = _contextMenuState != ContextMenuState.Error;
                }
            }
        }

        private void SteamGridDbApiKeyBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                Services.Games.GameArtworkService.SetConfiguredApiKey(SteamGridDbApiKeyBox.Text);
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to save SteamGridDB API key: {ex.Message}");
            }
        }

        private void LoadPreferredGitHubRepository()
        {
            PreferredGitHubRepository preferred = PreferredGitHubRepositorySettings.Get();
            DefaultGitHubRepoCombo.SelectionChanged -= DefaultGitHubRepoCombo_SelectionChanged;
            DefaultGitHubRepoCombo.SelectedItem = preferred == PreferredGitHubRepository.DTOS
                ? DefaultGitHubRepoDtosItem
                : DefaultGitHubRepoDTToolKitItem;
            DefaultGitHubRepoCombo.SelectionChanged += DefaultGitHubRepoCombo_SelectionChanged;
        }

        private void ApplyPreferredGitHubRepositoryUi()
        {
            PreferredGitHubRepository preferred = PreferredGitHubRepositorySettings.Get();
            gitCloneTextBlock.Text = CommunityLinks.GetCloneCommand(preferred);
        }

        private void DefaultGitHubRepoCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DefaultGitHubRepoCombo.SelectedItem is not ComboBoxItem item || item.Tag is not string tag)
            {
                return;
            }

            PreferredGitHubRepository preferred = PreferredGitHubRepositorySettings.Parse(tag);
            try
            {
                PreferredGitHubRepositorySettings.Set(preferred);
                ApplyPreferredGitHubRepositoryUi();
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to save preferred GitHub repository: {ex.Message}");
            }
        }

        private void toCloneRepoCard_Click(object sender, RoutedEventArgs e)
        {
            DataPackage package = new DataPackage();
            package.SetText(gitCloneTextBlock.Text);
            Clipboard.SetContent(package);
        }

        private async void bugRequestCard_Click(object sender, RoutedEventArgs e)
        {
            await CommunityLinks.LaunchPreferredNewIssueAsync();
        }

        private void DtosUpdateNotifyToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleSwitch toggle)
            {
                return;
            }

            try
            {
                DtosUpdateChecker.Default.Settings.IsEnabled = toggle.IsOn;
            }
            catch (Exception exception)
            {
                App.logger.Error($"Failed to save DTOS update preference: {exception.Message}");
            }
        }

        private async void DtosCheckUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            DtosUpdateStatusText.Text = string.Empty;
            DtosViewReleaseButton.Visibility = Visibility.Collapsed;
            DtosUpdateProgressRing.Visibility = Visibility.Visible;
            DtosCheckUpdateButton.IsEnabled = false;
            CancellationToken cancellationToken = _lifetimeCancellation.Token;

            try
            {
                DtosUpdateCheckResult result;
                if (App.m_window is MainWindow mainWindow)
                {
                    result = await mainWindow.CheckDtosUpdatesFromSettingsAsync(cancellationToken);
                }
                else
                {
                    result = await DtosUpdateChecker.Default.CheckAsync(
                        forceRefresh: true,
                        ignoreSessionGate: true,
                        cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (!_isPageLoaded)
                {
                    return;
                }

                ApplyDtosStatusFromCheckResult(result);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "Manual DTOS update check failed.");
                if (_isPageLoaded)
                {
                    DtosUpdateStatusText.Text = App.GetValueFromItemList("DtosUpdate_CouldNotCheck");
                    DtosViewReleaseButton.Visibility = Visibility.Collapsed;
                }
            }
            finally
            {
                if (_isPageLoaded && !cancellationToken.IsCancellationRequested)
                {
                    DtosUpdateProgressRing.Visibility = Visibility.Collapsed;
                    DtosCheckUpdateButton.IsEnabled = true;
                }
            }
        }

        private async void DtosViewReleaseButton_Click(object sender, RoutedEventArgs e)
        {
            await CommunityLinks.LaunchUriAsync(DtosReleaseUrl.ResolveSafeOpenUrl());
        }

        private void RefreshDtosUpdateStatusText()
        {
            DtosUpdateSettingsDocument snapshot = DtosUpdateChecker.Default.Settings.Snapshot();
            string installed = DtosUpdateChecker.InstalledVersionProvider();

            if (snapshot.CachedRelease is null && snapshot.LastSuccessfulCheckUtc is null)
            {
                DtosUpdateStatusText.Text = App.GetValueFromItemList("DtosUpdate_NeverChecked");
                DtosViewReleaseButton.Visibility = Visibility.Collapsed;
                return;
            }

            DtosUpdateAvailability status = DtosUpdateDecision.GetUpdateStatus(
                installed,
                snapshot.CachedRelease);
            bool skipped = DtosUpdateDecision.IsVersionSkipped(snapshot.CachedRelease, snapshot);
            DtosUpdateStatusText.Text = DtosUpdateDecision.FormatSettingsStatusText(
                status,
                installed,
                snapshot.CachedRelease,
                skipped,
                key => App.GetValueFromItemList(key));
            DtosViewReleaseButton.Visibility =
                status == DtosUpdateAvailability.UpdateAvailable
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private void ApplyDtosStatusFromCheckResult(DtosUpdateCheckResult result)
        {
            DtosUpdateSettingsDocument snapshot = DtosUpdateChecker.Default.Settings.Snapshot();

            if (result.Outcome is DtosUpdateCheckOutcome.Failed
                or DtosUpdateCheckOutcome.SkippedRateLimited)
            {
                DtosUpdateStatusText.Text = App.GetValueFromItemList("DtosUpdate_CouldNotCheck");
                DtosViewReleaseButton.Visibility = Visibility.Collapsed;
                return;
            }

            if (result.Outcome == DtosUpdateCheckOutcome.SkippedNotDtos)
            {
                DtosUpdateStatusText.Text = App.GetValueFromItemList("DtosUpdate_NotDetected");
                DtosViewReleaseButton.Visibility = Visibility.Collapsed;
                return;
            }

            DtosCachedRelease latest = result.Latest ?? snapshot.CachedRelease;
            DtosUpdateAvailability status = result.Outcome switch
            {
                DtosUpdateCheckOutcome.NoReleases => DtosUpdateAvailability.Unknown,
                _ => DtosUpdateDecision.GetUpdateStatus(result.InstalledVersion, latest),
            };

            bool skipped = DtosUpdateDecision.IsVersionSkipped(latest, snapshot);
            DtosUpdateStatusText.Text = DtosUpdateDecision.FormatSettingsStatusText(
                status,
                result.InstalledVersion,
                latest,
                skipped,
                key => App.GetValueFromItemList(key));
            DtosViewReleaseButton.Visibility =
                status == DtosUpdateAvailability.UpdateAvailable
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private void DTToolKitUpdateNotifyToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleSwitch toggle)
            {
                return;
            }

            try
            {
                DTToolKitUpdateChecker.Default.Settings.IsEnabled = toggle.IsOn;
            }
            catch (Exception exception)
            {
                App.logger.Error($"Failed to save DTToolKit update preference: {exception.Message}");
            }
        }

        private async void DTToolKitCheckUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            DTToolKitUpdateStatusText.Text = string.Empty;
            DTToolKitViewReleaseButton.Visibility = Visibility.Collapsed;
            DTToolKitUpdateProgressRing.Visibility = Visibility.Visible;
            DTToolKitCheckUpdateButton.IsEnabled = false;
            CancellationToken cancellationToken = _lifetimeCancellation.Token;

            try
            {
                DTToolKitUpdateCheckResult result;
                if (App.m_window is MainWindow mainWindow)
                {
                    result = await mainWindow.CheckDTToolKitUpdatesFromSettingsAsync(cancellationToken);
                }
                else
                {
                    result = await DTToolKitUpdateChecker.Default.CheckAsync(
                        forceRefresh: true,
                        ignoreSessionGate: true,
                        cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (!_isPageLoaded)
                {
                    return;
                }

                ApplyDTToolKitStatusFromCheckResult(result);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "Manual DTToolKit update check failed.");
                if (_isPageLoaded)
                {
                    DTToolKitUpdateStatusText.Text = App.GetValueFromItemList("DTToolKitUpdate_CouldNotCheck");
                    DTToolKitViewReleaseButton.Visibility = Visibility.Collapsed;
                }
            }
            finally
            {
                if (_isPageLoaded && !cancellationToken.IsCancellationRequested)
                {
                    DTToolKitUpdateProgressRing.Visibility = Visibility.Collapsed;
                    DTToolKitCheckUpdateButton.IsEnabled = true;
                }
            }
        }

        private async void DTToolKitViewReleaseButton_Click(object sender, RoutedEventArgs e)
        {
            await CommunityLinks.LaunchUriAsync(DTToolKitReleaseUrl.ResolveSafeOpenUrl());
        }

        private void RefreshDTToolKitUpdateStatusText()
        {
            DTToolKitUpdateSettingsDocument snapshot = DTToolKitUpdateChecker.Default.Settings.Snapshot();
            string installed = DTToolKitUpdateChecker.InstalledVersionProvider();

            if (snapshot.CachedRelease is null && snapshot.LastSuccessfulCheckUtc is null)
            {
                DTToolKitUpdateStatusText.Text = App.GetValueFromItemList("DTToolKitUpdate_NeverChecked");
                DTToolKitViewReleaseButton.Visibility = Visibility.Collapsed;
                return;
            }

            DTToolKitUpdateAvailability status = DTToolKitUpdateDecision.GetUpdateStatus(
                installed,
                snapshot.CachedRelease);
            bool skipped = DTToolKitUpdateDecision.IsVersionSkipped(snapshot.CachedRelease, snapshot);
            string statusText = DTToolKitUpdateDecision.FormatSettingsStatusText(
                status,
                installed,
                snapshot.CachedRelease,
                skipped,
                key => App.GetValueFromItemList(key));
            DTToolKitUpdateStatusText.Text = AppendLastChecked(statusText, snapshot.LastSuccessfulCheckUtc);
            DTToolKitViewReleaseButton.Visibility =
                status == DTToolKitUpdateAvailability.UpdateAvailable
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private void ApplyDTToolKitStatusFromCheckResult(DTToolKitUpdateCheckResult result)
        {
            DTToolKitUpdateSettingsDocument snapshot = DTToolKitUpdateChecker.Default.Settings.Snapshot();

            if (result.Outcome is DTToolKitUpdateCheckOutcome.Failed
                or DTToolKitUpdateCheckOutcome.SkippedRateLimited)
            {
                DTToolKitUpdateStatusText.Text = AppendLastChecked(
                    App.GetValueFromItemList("DTToolKitUpdate_CouldNotCheck"),
                    snapshot.LastSuccessfulCheckUtc);
                DTToolKitViewReleaseButton.Visibility = Visibility.Collapsed;
                return;
            }

            DTToolKitCachedRelease latest = result.Latest ?? snapshot.CachedRelease;
            DTToolKitUpdateAvailability status = result.Outcome switch
            {
                DTToolKitUpdateCheckOutcome.NoReleases => DTToolKitUpdateAvailability.Unknown,
                _ => DTToolKitUpdateDecision.GetUpdateStatus(result.InstalledVersion, latest),
            };

            bool skipped = DTToolKitUpdateDecision.IsVersionSkipped(latest, snapshot);
            string statusText = DTToolKitUpdateDecision.FormatSettingsStatusText(
                status,
                result.InstalledVersion,
                latest,
                skipped,
                key => App.GetValueFromItemList(key));
            DTToolKitUpdateStatusText.Text = AppendLastChecked(statusText, snapshot.LastSuccessfulCheckUtc);
            DTToolKitViewReleaseButton.Visibility =
                status == DTToolKitUpdateAvailability.UpdateAvailable
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private static string AppendLastChecked(string statusText, DateTimeOffset? lastCheckedUtc)
        {
            string prefix = App.GetValueFromItemList("DTToolKitUpdate_LastCheckedPrefix");
            if (lastCheckedUtc is DateTimeOffset when)
            {
                string stamp = when.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
                return statusText + "  " + prefix + " " + stamp;
            }

            return statusText + "  " + prefix + " " + App.GetValueFromItemList("DTToolKitUpdate_NeverChecked");
        }

        #region experiments
        private void IsExperimentEnabled(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleSwitch s || s.Tag == null) return;
            
            try
            {
                s.IsOn = RegistryHelper.IsMatch(@$"HKLM\SOFTWARE\DTToolKit\Experiments\{s.Tag}", "enabled", 1);
                s.Toggled -= ToggleState;
                s.Toggled += ToggleState;
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to check experiment state: {ex.Message}");
            }
        }

        private void ToggleState(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleSwitch s || s.Tag == null) return;
            
            try
            {
                RegistryHelper.SetValue(@$"HKLM\SOFTWARE\DTToolKit\Experiments\{s.Tag}", "enabled", s.IsOn, Microsoft.Win32.RegistryValueKind.DWord);
                App.ContentDialogCaller("restartApp");
            }
            catch (Exception ex)
            {
                App.logger.Error($"Failed to toggle experiment state: {ex.Message}");
            }
        }
        #endregion experiments


        private void Section_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
        {
            GeneralRows.Visibility = BehaviorHeader.Visibility = ReferenceEquals(sender, GeneralTab) ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
            SteamGridDbCard.Visibility = ReferenceEquals(sender, IntegrationsTab) ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
            AboutSection.Visibility = ReferenceEquals(sender, IntegrationsTab) ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
            foreach (var tab in new[] { GeneralTab, IntegrationsTab, AboutTab })
            {
                tab.CornerRadius = new Microsoft.UI.Xaml.CornerRadius(0);
                tab.BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DtCopperBrush"];
                tab.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[ReferenceEquals(tab, sender) ? "DtCopperBrush" : "DtTextSecondaryBrush"];
                tab.BorderThickness = new Microsoft.UI.Xaml.Thickness(0,0,0,ReferenceEquals(tab, sender) ? 3 : 0);
            }
        }
    }
}
