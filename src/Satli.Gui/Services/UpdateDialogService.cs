using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Controls;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public static class UpdateDialogService
{
    public static async Task ShowAsync(
        XamlRoot xamlRoot,
        UpdateCheckResult update,
        UpdateService updateService)
    {
        if (update.IsMicrosoftStoreUpdate)
        {
            await ShowStoreUpdateAsync(xamlRoot, update);
            return;
        }

        var notes = new ReleaseNotesMarkdownView(
            update.ReleaseNotes,
            new Uri($"{UpdateService.RepositoryUrl}/"));
        var notesFrame = new Border
        {
            Child = notes,
            Height = 420,
        };
        var progress = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Visibility = Visibility.Collapsed,
        };
        var status = new TextBlock
        {
            Text = UiText.Get("UpdateInstallerWindowHelp"),
            TextWrapping = TextWrapping.Wrap,
        };
        var content = new StackPanel { Spacing = 12, MinWidth = 560 };
        content.Children.Add(new TextBlock
        {
            Text = $"v{update.CurrentVersion} → v{update.LatestVersion}",
            Style = Application.Current.Resources["SubtitleTextBlockStyle"] as Style,
        });
        content.Children.Add(notesFrame);
        content.Children.Add(progress);
        content.Children.Add(status);

        using var cancellation = new CancellationTokenSource();
        var downloading = false;
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = UiText.Format("UpdateFoundTitle", update.LatestVersion),
            Content = content,
            PrimaryButtonText = UiText.Get("DownloadAndInstall"),
            CloseButtonText = UiText.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        dialog.Resources["ContentDialogMaxWidth"] = 720d;
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            args.Cancel = true;
            downloading = true;
            dialog.IsPrimaryButtonEnabled = false;
            progress.Visibility = Visibility.Visible;
            progress.IsIndeterminate = false;
            status.Text = UiText.Get("DownloadingInstaller");
            var reporter = new Progress<double>(value =>
            {
                progress.Value = value * 100;
                status.Text = UiText.Format("DownloadingInstallerProgress", value);
            });
            try
            {
                var installer = await updateService.DownloadInstallerAsync(
                    update,
                    reporter,
                    cancellation.Token);
                status.Text = UiText.Get("OpeningDownloadedInstaller");
                Process.Start(new ProcessStartInfo(installer)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                });
                await App.Logs.WriteAsync("信息", "更新", $"已启动新版安装程序：{installer}");
                dialog.Hide();
                App.Window.Close();
                Application.Current.Exit();
            }
            catch (OperationCanceledException)
            {
                status.Text = UiText.Get("DownloadCancelled");
                dialog.IsPrimaryButtonEnabled = true;
            }
            catch (Exception exception)
            {
                status.Text = NetworkErrorMessage.IsNetworkError(exception)
                    ? NetworkErrorMessage.Describe(exception, UiText.Get("DownloadUpdate"))
                    : UiText.Format("UpdateDownloadFailed", exception.Message);
                dialog.IsPrimaryButtonEnabled = true;
                await App.Logs.WriteAsync("错误", "更新", status.Text);
                await App.Logs.WriteExceptionDetailsAsync("更新", exception);
            }
            finally
            {
                downloading = false;
                deferral.Complete();
            }
        };
        dialog.CloseButtonClick += (_, _) =>
        {
            if (downloading)
            {
                cancellation.Cancel();
            }
        };
        await dialog.ShowAsync();
    }

    private static async Task ShowStoreUpdateAsync(
        XamlRoot xamlRoot,
        UpdateCheckResult update)
    {
        var hasKnownVersion = !string.IsNullOrWhiteSpace(update.LatestVersion);
        var notes = new ReleaseNotesMarkdownView(
            update.ReleaseNotes,
            new Uri($"{UpdateService.RepositoryUrl}/"));
        var status = new TextBlock
        {
            Text = UiText.Get("MicrosoftStoreUpdateInstructions")
                + UiText.Get("MicrosoftStoreMayBeDownloading"),
            TextWrapping = TextWrapping.Wrap,
        };
        var content = new StackPanel { Spacing = 12, MinWidth = 560 };
        content.Children.Add(new TextBlock
        {
            Text = hasKnownVersion
                ? $"v{update.CurrentVersion} → v{update.LatestVersion}"
                : UiText.Format("MicrosoftStoreUpdateCurrentVersion", update.CurrentVersion),
            Style = Application.Current.Resources["SubtitleTextBlockStyle"] as Style,
        });
        content.Children.Add(new Border
        {
            Child = notes,
            Height = 420,
        });
        content.Children.Add(status);

        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = hasKnownVersion
                ? UiText.Format("MicrosoftStoreVersionAvailable", update.LatestVersion)
                : UiText.Get("MicrosoftStoreUpdateAvailable"),
            Content = content,
            PrimaryButtonText = UiText.Get("UpdateInMicrosoftStore"),
            CloseButtonText = UiText.Get("Later"),
            DefaultButton = ContentDialogButton.Primary,
        };
        dialog.Resources["ContentDialogMaxWidth"] = 720d;
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                var opened = await Windows.System.Launcher.LaunchUriAsync(
                    StoreUpdateService.ProductPageUri);
                args.Cancel = !opened;
                if (!opened)
                {
                    status.Text = UiText.Get("MicrosoftStoreOpenHelp");
                }
            }
            catch (Exception exception)
            {
                args.Cancel = true;
                status.Text = UiText.Format("MicrosoftStoreOpenFailed", exception.Message);
                await App.Logs.WriteExceptionDetailsAsync("更新", exception);
            }
            finally
            {
                deferral.Complete();
            }
        };
        await dialog.ShowAsync();
    }
}
