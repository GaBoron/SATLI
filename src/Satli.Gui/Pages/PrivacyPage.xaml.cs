using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Satli_Gui.Localization;
using Satli_Gui.Services;

namespace Satli_Gui.Pages;

public sealed partial class PrivacyPage : Page
{
    private bool _readToEnd;
    private bool _saving;
    private string _language = PrivacyPolicy.LanguageFor(UiText.LanguageTag);

    private string Label(string key) => PrivacyPolicy.Label(key, _language);

    public PrivacyPage()
    {
        InitializeComponent();
        Loaded += (_, _) => CheckReadingProgress();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var review = e.Parameter is true;
        FirstRun.Visibility = review ? Visibility.Collapsed : Visibility.Visible;
        Review.Visibility = review ? Visibility.Visible : Visibility.Collapsed;
        ShowDocument();
        if (review) _ = App.Logs.WriteAsync("信息", "隐私", "已打开本机隐私条款。");
    }

    private void SwitchLanguage_Click(object sender, RoutedEventArgs e)
    {
        _language = _language == UiText.English ? UiText.SimplifiedChinese : UiText.English;
        ShowDocument();
        Bindings.Update();
    }

    private void ShowDocument()
    {
        _readToEnd = false;
        Agreement.IsChecked = false;
        Agreement.IsEnabled = false;
        ReadHint.Visibility = Visibility.Visible;
        Failure.IsOpen = false;
        Paragraphs.Children.Clear();
        if (Reader.IsLoaded) Reader.ChangeView(null, 0, null, disableAnimation: true);
        Language = _language;
        SwitchLanguage.Content = _language == UiText.English ? "简体中文" : "English";
        try
        {
            // The offline documents use only a title, section headings and plain paragraphs.
            var parts = PrivacyPolicy.Read(_language).Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
            PolicyTitle.Text = parts[0][2..];
            if (FirstRun.Visibility == Visibility.Visible) App.Window.Title = PolicyTitle.Text;
            foreach (var paragraph in parts.Skip(1))
            {
                var heading = paragraph.StartsWith("## ", StringComparison.Ordinal);
                var block = new TextBlock
                {
                    Text = heading ? paragraph[3..] : paragraph,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    Style = Application.Current.Resources[heading ? "SubtitleTextBlockStyle" : "BodyTextBlockStyle"] as Style,
                    Margin = new Thickness(0, heading ? 8 : 0, 0, 0),
                };
                if (heading) AutomationProperties.SetHeadingLevel(block, AutomationHeadingLevel.Level2);
                Paragraphs.Children.Add(block);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            ShowError("PrivacyReadError");
        }
    }

    private void Reader_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e) => CheckReadingProgress();

    private void Reader_SizeChanged(object sender, SizeChangedEventArgs e) =>
        DispatcherQueue.TryEnqueue(CheckReadingProgress);

    private void CheckReadingProgress()
    {
        if (_readToEnd || !IsLoaded || FirstRun.Visibility != Visibility.Visible || Paragraphs.Children.Count == 0
            || Reader.ViewportHeight <= 0 || Reader.ExtentHeight <= 0
            || Reader.VerticalOffset + 1 < Reader.ScrollableHeight) return;
        _readToEnd = true;
        ReadHint.Visibility = Visibility.Collapsed;
        Agreement.IsEnabled = true;
    }

    private void Agreement_Changed(object sender, RoutedEventArgs e) =>
        Accept.IsEnabled = _readToEnd && Agreement.IsChecked == true && !_saving;

    private void Decline_Click(object sender, RoutedEventArgs e) => App.Window.Close();

    private void Back_Click(object sender, RoutedEventArgs e) => Frame.GoBack();

    private async void Accept_Click(object sender, RoutedEventArgs e)
    {
        if (!_readToEnd || Agreement.IsChecked != true || _saving) return;
        _saving = true;
        IsEnabled = false;
        try
        {
            var offline = Offline.IsChecked == true;
            await Task.Run(() =>
            {
                App.PrepareUserData();
                if (offline) new SettingsService().Startup.EnableOffline();
                App.Privacy.Accept();
            });
        }
        catch (Exception)
        {
            _saving = false;
            IsEnabled = true;
            ShowError("PrivacySaveError");
            return;
        }
        if (IsLoaded) ((MainWindow)App.Window).OpenDesktop();
    }

    private async void Withdraw_Click(object sender, RoutedEventArgs e)
    {
        if (!App.ViewModel.Operation.TryBegin())
        {
            ShowError("PrivacyBusy");
            return;
        }
        try
        {
            await App.Logs.WriteAsync("信息", "隐私", "请求撤回同意。");
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = Label("PrivacyWithdraw"),
                Content = Label("PrivacyWithdrawHelp"),
                PrimaryButtonText = Label("PrivacyWithdrawExit"),
                CloseButtonText = UiText.Get("Cancel"),
                DefaultButton = ContentDialogButton.Close,
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary)
            {
                await App.Logs.WriteAsync("信息", "隐私", "已取消撤回。");
                return;
            }
            await Task.Run(App.Privacy.Withdraw);
            App.ViewModel.LiteUpdates.Clear();
            await App.Logs.WriteAsync("信息", "隐私", "已撤回同意，退出桌面版。");
            App.Window.Close();
        }
        catch (Exception exception)
        {
            await App.Logs.WriteAsync("警告", "隐私", $"撤回未完成。异常类型={exception.GetType().Name}。");
            ShowError("PrivacySaveError");
        }
        finally
        {
            App.ViewModel.Operation.Complete();
        }
    }

    private void ShowError(string key)
    {
        Failure.Message = Label(key);
        Failure.IsOpen = true;
    }
}
