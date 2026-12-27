using DTToolKit.Models;
using DTToolKit.Services;
using DTToolKit.Utils;
using DTToolKit.ViewModels;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DTToolKit.Views
{
    public sealed partial class HomePage : Page
    {
        private const int MaximumAttentionItems = 3;

        private HomePageViewModel _viewModel;
        private readonly IUserAccountInfoService _accountInfoService;
        private List<IConfigurationItem> _configurationItems;
        private bool _hasStartedReleaseNotesLoad;
        private CancellationTokenSource _lifetimeCancellation = new();
        private string _releaseNotesSummary = string.Empty;
        private string _releaseNotesFull = string.Empty;
        private bool _releaseNotesExpanded;

        public HomePage()
        {
            OperatingSystem os = Environment.OSVersion;

            //RecentTogglesHelper.LoadRecentToggles();
            this.InitializeComponent();
            _viewModel = App._host.Services.GetRequiredService<HomePageViewModel>();
            _accountInfoService = App._host.Services.GetRequiredService<IUserAccountInfoService>();
            this.DataContext = _viewModel;
            LoadText();
            DesktopAvatar.Source = new BitmapImage(new Uri("ms-appx:///assets/Icons/Default.png"));
            _ = LoadDesktopAccountInfoAsync();
            LoadFavorites();
            Loaded += HomePage_Loaded;
            Unloaded += HomePage_Unloaded;

        }

        private async void HomePage_Loaded(object sender, RoutedEventArgs e)
        {
            App.logger.Info("[Startup] HomePage loaded (+{0} ms)", App.StartupClock.ElapsedMilliseconds);
            if (_lifetimeCancellation.IsCancellationRequested)
            {
                _lifetimeCancellation.Dispose();
                _lifetimeCancellation = new CancellationTokenSource();
            }

            if (!_hasStartedReleaseNotesLoad)
            {
                _hasStartedReleaseNotesLoad = true;
                _ = LoadReleaseNotesAsync(_lifetimeCancellation.Token);
            }

            RecentTweaksPanel.Activate();
            await LoadAttentionAsync(service => service.GetHomeSnapshotAsync(_lifetimeCancellation.Token));
        }

        private static Visibility ShowWhen(int count, bool empty) =>
            (count == 0) == empty ? Visibility.Visible : Visibility.Collapsed;

        private void HomePage_Unloaded(object sender, RoutedEventArgs e) => _lifetimeCancellation.Cancel();

        private async Task LoadAttentionAsync(Func<NeedsAttentionService, Task<NeedsAttentionSnapshot>> getSnapshot)
        {
            AttentionProgress.Visibility = Visibility.Visible;
            AttentionReadyCard.Visibility = Visibility.Collapsed;
            StatusText.Text = App.GetValueFromItemList("Home_StatusChecking");
            try
            {
                NeedsAttentionSnapshot snapshot = await getSnapshot(App._host.Services.GetRequiredService<NeedsAttentionService>());
                ShowAttention(snapshot);
            }
            catch (OperationCanceledException) { /* refresh cancelled when the page closed */ }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "[NeedsAttention] Home could not refresh the attention list.");
                StatusText.Text = App.GetValueFromItemList("NeedsAttention_RefreshFailed");
            }
            finally
            {
                AttentionProgress.Visibility = Visibility.Collapsed;
            }
        }

        private void ShowAttention(NeedsAttentionSnapshot snapshot)
        {
            int count = snapshot.Items.Count;
            AttentionItemsControl.ItemsSource = snapshot.Items.Take(MaximumAttentionItems).ToList();
            StatusText.Text = count == 0
                ? App.GetValueFromItemList("Home_StatusReady")
                : string.Format(CultureInfo.CurrentCulture, App.GetValueFromItemList("Home_StatusCount"), count);

            AttentionReadyCard.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AttentionReadyCard.Header = App.GetValueFromItemList("Home_ReadyTitle");
            // The quick check skips the clock and app updates, so say so instead of implying a full check.
            AttentionReadyCard.Description = App.GetValueFromItemList(
                snapshot.IncludesOnlineChecks ? "Home_ReadyFullDescription" : "Home_ReadyQuickDescription");
            (App.m_window as MainWindow)?.UpdateNeedsAttentionBadge(count);
        }

        private async void AttentionActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: NeedsAttentionItem item } button)
            {
                return;
            }

            button.IsEnabled = false;
            try
            {
                NeedsAttentionActionResult result = await NeedsAttentionActions.RunAsync(item, _lifetimeCancellation.Token);
                if (result.Message is null)
                {
                    return;
                }

                ActionInfoBar.Message = result.Message;
                ActionInfoBar.Severity = result.Succeeded ? InfoBarSeverity.Success : InfoBarSeverity.Error;
                ActionInfoBar.IsOpen = true;
                if (result.Succeeded)
                {
                    await LoadAttentionAsync(service =>
                        service.GetDashboardSnapshotAsync(forceRefresh: true, _lifetimeCancellation.Token));
                }
            }
            catch (OperationCanceledException) { /* the page closed before the action finished */ }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "[NeedsAttention] Home action {Action} failed.", item.Action);
                ActionInfoBar.Message = App.GetValueFromItemList("NeedsAttention_ActionFailed");
                ActionInfoBar.Severity = InfoBarSeverity.Error;
                ActionInfoBar.IsOpen = true;
            }
            finally
            {
                button.IsEnabled = true;
            }
        }

        private void NeedsAttentionButton_Click(object sender, RoutedEventArgs e) =>
            (App.m_window as MainWindow)?.NavigateToPage(
                typeof(NeedsAttentionPage),
                "DTToolKit.Views.NeedsAttentionPage");

        private void ViewTweakHistoryButton_Click(object sender, RoutedEventArgs e) =>
            (App.m_window as MainWindow)?.NavigateToPage(typeof(ConfigPage), "Troubleshooting");

        private async Task LoadReleaseNotesAsync(CancellationToken cancellationToken)
        {
            ReleaseExpander.Header = "DTToolKit";
            ReleaseExpander.Description = App.Version;
            ReleaseBody.Text = "No release notes are available for this version yet.";
            ReleaseNotesShowMoreButton.Visibility = Visibility.Collapsed;
            try
            {
                GitHubRelease release = await new GitHubReleaseService().GetLatestReleaseAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (release is null)
                {
                    ReleaseExpander.Description = $"{App.Version} • No release notes available";
                    return;
                }

                ReleaseExpander.Header = release.Name;
                ReleaseExpander.Description = $"{release.TagName} • {release.FormattedDate}";
                _releaseNotesFull = ReleaseNotesText.Format(release.Body, release.Name);
                _releaseNotesSummary = ReleaseNotesText.Summarize(release.Body, release.Name, maxLength: 600);
                if (string.IsNullOrWhiteSpace(_releaseNotesFull))
                {
                    _releaseNotesFull = "No release notes are available for this version yet.";
                    _releaseNotesSummary = _releaseNotesFull;
                }

                _releaseNotesExpanded = false;
                ReleaseBody.Text = _releaseNotesSummary;
                ReleaseNotesShowMoreButton.Content = "Show more";
                ReleaseNotesShowMoreButton.Visibility = _releaseNotesFull.Length > _releaseNotesSummary.Length
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                ReleaseExpander.IsEnabled = true;
            }
            catch (OperationCanceledException) { /* release notes refresh cancelled when the page closed */ }
            catch (Exception ex)
            {
                App.logger.Warn(ex, "Failed to load release notes on home page.");
                ReleaseExpander.Description = App.GetValueFromItemList("Home_ReleaseNotesError");
            }
        }

        private void ReleaseNotesShowMoreButton_Click(object sender, RoutedEventArgs e)
        {
            _releaseNotesExpanded = !_releaseNotesExpanded;
            ReleaseBody.Text = _releaseNotesExpanded ? _releaseNotesFull : _releaseNotesSummary;
            ReleaseNotesShowMoreButton.Content = _releaseNotesExpanded ? "Show less" : "Show more";
        }

        private void LoadFavorites()
        {
            FavoriteIdMigrationRegistry.MigrateFavoritesRegistry();

            _configurationItems = new List<IConfigurationItem>();
            // Get all values in the Favorites reg key
            string keyPath = @"SOFTWARE\DTToolKit\Favorites";
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(keyPath))
            {
                if (key != null)
                {
                    foreach (string valueName in key.GetValueNames())
                    {
                        try
                        {
                            foreach (string mappedId in FavoriteIdMigration.Expand(valueName))
                            {
                                var favorite = App.RootList.FirstOrDefault(item => item.Key == mappedId);
                                if (favorite is not null
                                    && !_configurationItems.Any(item => item.Key == favorite.Key))
                                {
                                    _configurationItems.Add(favorite);
                                }
                            }
                        }
                        catch
                        {
                            App.logger.Error(@$"Value {valueName} was not found in RootList when trying to initialize favorites");
                        }
                    }
                }
                else
                {
                    App.logger.Warn(@$"Key ""HKLM\SOFTWARE\DTToolKit\Favorites"" was not found");
                }
            }
            NoFavoritesText.Visibility = _configurationItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            FavoritesControl.ItemsSource = _configurationItems;
        }
        private void LoadText()
        {
            HomeHeaderText.Text = "System overview";
            SystemSubText.Text = Environment.OSVersion.Version.Build >= 22000 ? "Windows 11" : "Windows 10";
            try
            {
                WelcomeText.Text = string.Format(
                    CultureInfo.CurrentCulture,
                    App.WelcomeGreetingFormat,
                    App.DisplayUserName);
            }
            catch (FormatException)
            {
                WelcomeText.Text = App.IsReturningUser
                    ? $"Welcome back, {App.DisplayUserName}"
                    : $"Welcome, {App.DisplayUserName}";
            }
        }

        private async Task LoadDesktopAccountInfoAsync()
        {
            try
            {
                UserAccountInfo accountInfo = await _accountInfoService.GetCurrentUserAsync();
                if (!string.IsNullOrWhiteSpace(accountInfo.ProfilePicturePath) &&
                    File.Exists(accountInfo.ProfilePicturePath))
                {
                    DesktopAvatar.Source = new BitmapImage(new Uri(Path.GetFullPath(accountInfo.ProfilePicturePath)));
                }
                App.UpdateDisplayUserName(accountInfo.DisplayName);
                WelcomeText.Text = $"Welcome back, {accountInfo.DisplayName}";
            }
            catch (Exception exception)
            {
                App.logger.Warn(exception, "Unable to load the Overview account header.");
            }
        }

        private void ReadMore_Click(object sender, RoutedEventArgs e)
        {
            bool expanded = ReadMoreDetails.Visibility != Visibility.Visible;
            ReadMoreDetails.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            ReadMoreButton.Content = expanded ? "Read Less" : "Read More";
        }

        private void ToggleSwitch_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleSwitch toggleSwitch)
            {
                toggleSwitch.Toggled -= ToggleSwitchBehavior.OnToggled;
                toggleSwitch.Toggled += ToggleSwitchBehavior.OnToggled;
            }
        }

        private async void LinkCard_Click(object sender, RoutedEventArgs e)
        {
            SettingsCard linkCard = sender as SettingsCard;
            LinksViewModel linkVM = linkCard.DataContext as LinksViewModel;
            await Windows.System.Launcher.LaunchUriAsync(new Uri(linkVM.Link));
        }

        private void MenuFlyoutItem_Click(object sender, RoutedEventArgs e)
        {
            MenuFlyoutItem menuFlyoutItem = sender as MenuFlyoutItem;
            try
            {
                RegistryHelper.DeleteValue(@"HKLM\SOFTWARE\\DTToolKit\\Favorites", menuFlyoutItem.Tag.ToString());
                LoadFavorites();
            }
            catch
            {
                App.logger.Error($@"{menuFlyoutItem.Tag.ToString()} value was not found");
            }
        }
    }
}
