using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Satli_Gui.Localization;

namespace Satli_Gui.Pages;

public sealed partial class AchievementEditorPage
{
    private bool NeedsDraftCheckpoint =>
        _inspection is not null && (HasUnsavedChanges || _draftNeedsRevision);

    private async void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }
        if (NeedsDraftCheckpoint && (!await SaveDraftCheckpointAsync() || HasUnsavedChanges))
        {
            return;
        }
        if (Frame.CanGoBack)
        {
            _allowNavigation = true;
            Frame.GoBack();
        }
    }

    private async void Frame_Navigating(object? sender, NavigatingCancelEventArgs e)
    {
        if (_isBusy) { e.Cancel = true; return; }
        if (_allowNavigation || !NeedsDraftCheckpoint)
        {
            return;
        }
        e.Cancel = true;
        if (!await SaveDraftCheckpointAsync() || HasUnsavedChanges)
        {
            return;
        }
        _allowNavigation = true;
        if (e.NavigationMode == NavigationMode.Back && Frame.CanGoBack)
        {
            Frame.GoBack();
        }
        else
        {
            Frame.Navigate(e.SourcePageType, e.Parameter, e.NavigationTransitionInfo);
        }
    }

    private async void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_isBusy) { args.Cancel = true; return; }
        if (_allowClose || !NeedsDraftCheckpoint)
        {
            return;
        }
        args.Cancel = true;
        if (!await SaveDraftCheckpointAsync() || HasUnsavedChanges)
        {
            return;
        }
        _allowClose = true;
        App.Window.Close();
    }

    private async Task<bool> ConfirmAsync(string title, string message, string primary)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = primary,
            CloseButtonText = UiText.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        if (_isBusy)
        {
            return;
        }
        _isBusy = true;
        SetBusyState(true);
        PageLayout.IsHitTestVisible = false;
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("AchievementEditFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("成就编辑", exception);
        }
        finally
        {
            PageLayout.IsHitTestVisible = true;
            SetBusyState(false);
            _isBusy = false;
            if (HasUnsavedChanges) _autosave.Start();
        }
    }

    private void SetBusyState(bool isBusy)
    {
        BusyProgress.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
        LoadingState.IsActive = isBusy;
        EditorContent.Visibility = isBusy ? Visibility.Collapsed : Visibility.Visible;
    }
}
