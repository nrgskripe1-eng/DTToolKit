#nullable enable

using DTToolKit.Models;
using DTToolKit.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Specialized;

namespace DTToolKit.Views;

public sealed partial class ProfilesPage : Page
{
    private readonly HomePageViewModel _viewModel;

    public ProfilesPage()
    {
        InitializeComponent();
        _viewModel = App._host.Services.GetRequiredService<HomePageViewModel>();
        DataContext = _viewModel;
        _viewModel.ProfilesList.CollectionChanged += ProfilesList_CollectionChanged;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        Loaded += (_, _) => UpdateSelectionState();
        Unloaded += (_, _) =>
        {
            _viewModel.ProfilesList.CollectionChanged -= ProfilesList_CollectionChanged;
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        };
    }

    private void ProfilesList_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateSelectionState();

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HomePageViewModel.ProfileSelected))
        {
            UpdateSelectionState();
        }
    }

    private void UpdateSelectionState()
    {
        Profiles? selected = _viewModel.ProfileSelected;
        bool hasProfiles = _viewModel.ProfilesList.Count > 0;
        NoProfilesText.Visibility = hasProfiles ? Visibility.Collapsed : Visibility.Visible;
        SetProfileButton.IsEnabled = selected is not null;
        DeleteProfileButton.IsEnabled = selected is not null && selected.Key != "default.json";
        SelectedProfileName.Text = selected?.Name ?? (hasProfiles ? "Choose a profile" : "No profiles saved");
        SelectedProfileDescription.Text = selected is null
            ? "Create a profile to save a group of settings."
            : "Apply the settings saved in this profile. Windows may ask you to restart to complete the change.";
    }

    private async void NewProfile_Click(object sender, RoutedEventArgs e)
    {
        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
            Title = App.GetValueFromItemList("NewProfilesButton"),
            PrimaryButtonText = App.GetValueFromItemList("Create"),
            CloseButtonText = App.GetValueFromItemList("Cancel"),
            Content = new NewProfilePage(_viewModel),
            DefaultButton = ContentDialogButton.Primary
        };

        try
        {
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                _viewModel.AddProfileCommand.Execute(null);
                UpdateSelectionState();
            }
        }
        catch (Exception exception)
        {
            App.logger.Error(exception, "The new profile dialog could not be shown.");
        }
    }

    private async void SetProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.ProfileSelected is null)
        {
            return;
        }

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
            Title = App.GetValueFromItemList("Home_SetProfileConfig"),
            PrimaryButtonText = App.GetValueFromItemList("Yes"),
            CloseButtonText = App.GetValueFromItemList("No"),
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            _viewModel.SetProfileCommand.Execute(null);
        }
    }

    private async void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        Profiles? selected = _viewModel.ProfileSelected;
        if (selected is null || selected.Key == "default.json")
        {
            return;
        }

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
            Title = App.GetValueFromItemList("DeleteProfileConfirmation"),
            PrimaryButtonText = App.GetValueFromItemList("Yes"),
            CloseButtonText = App.GetValueFromItemList("Cancel"),
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            _viewModel.RemoveProfileCommand.Execute(null);
            UpdateSelectionState();
        }
    }
}
