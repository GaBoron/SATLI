using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core.Formats;
using Satli.Core.TranslationProjects;
using Satli_Gui.Models;
using Satli_Gui.Services;
using AchievementTranslation = Satli.Core.Formats.AchievementTranslation;
using Satli_Gui.Localization;

namespace Satli_Gui.Controls;

public sealed partial class AiSettingsControl : UserControl
{
    private AiSettings _settings = new();
    private bool _loading;
    public event EventHandler? SettingsChanged;

    public AiSettingsControl() { InitializeComponent(); }

    public void LoadSettings(AiSettings settings)
    {
        _loading = true;
        _settings = settings;
        ProtocolBox.SelectedIndex = settings.Protocol switch { "chat" => 1, "anthropic" => 2, _ => 0 };
        EndpointBox.Text = settings.Endpoint;
        ModelBox.Text = settings.Model;
        StructuredBox.IsChecked = settings.StructuredOutput;
        SearchBox.IsChecked = settings.WebSearch;
        KeyBox.Password = "";
        UpdateKeyStatus();
        _loading = false;
    }

    public AiSettings ReadSettings() => _settings;

    private void Protocol_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || EndpointBox is null) return;
        EndpointBox.Text = ProtocolBox.SelectedIndex switch
        {
            1 => "https://api.openai.com/v1/chat/completions",
            2 => "https://api.anthropic.com/v1/messages",
            _ => "https://api.openai.com/v1/responses",
        };
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var protocol = (ProtocolBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "responses";
            var endpoint = EndpointBox.Text.Trim();
            var key = KeyBox.Password;
            var protectedKey = key.Length > 0 ? AiTranslationSettings.Protect(key)
                : protocol == _settings.Protocol && endpoint == _settings.Endpoint ? _settings.ProtectedApiKey : "";
            _settings = new AiSettings
            {
                Protocol = protocol, Endpoint = endpoint, Model = ModelBox.Text.Trim(), ProtectedApiKey = protectedKey,
                StructuredOutput = StructuredBox.IsChecked == true, WebSearch = SearchBox.IsChecked == true && protocol != "chat",
            };
            KeyBox.Password = "";
            UpdateKeyStatus();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            StatusText.Text = UiText.Get("AiKeyEncryptionFailed");
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _settings.ProtectedApiKey = "";
        KeyBox.Password = "";
        UpdateKeyStatus();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ReportSaved(bool success) => StatusText.Text = success ? UiText.Get("AiSettingsSaved") : UiText.Get("AiSettingsSaveFailed");

    private void UpdateKeyStatus() => KeyStatus.Text = _settings.ProtectedApiKey.Length == 0
        ? UiText.Get("AiNoSavedKey") : UiText.Get("AiStoredEncryptedKey");

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (App.ViewModel.Settings.Offline) { StatusText.Text = UiText.Get("AiTestOffline"); return; }
        TestButton.IsEnabled = false;
        await App.Logs.WriteAsync("信息", "AI 翻译", "开始测试已保存的 AI 配置。");
        try
        {
            using var client = NetworkHttpClientFactory.Create(App.ViewModel.Settings.Network, allowAutoRedirect: false);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(130));
            var result = await new AiTranslationClient(client).TranslateAsync(AiTranslationSettings.Options(_settings),
                AiTranslationSettings.Key(_settings), "0", "Connection test", "schinese",
                [new(1, "CONNECTION_TEST", new Dictionary<string, AchievementTranslation> { ["english"] = new("Test", "") })],
                null, cancellation.Token);
            StatusText.Text = result.Translations.Count == 1 ? UiText.Get("AiModelTestPassed")
                : UiText.Get("AiModelNoValidResult");
            await App.Logs.WriteAsync("信息", "AI 翻译", $"模型测试完成；通过={result.Translations.Count == 1}。");
        }
        catch
        {
            StatusText.Text = UiText.Get("AiModelTestFailed");
            await App.Logs.WriteAsync("警告", "AI 翻译", "模型测试失败。未记录请求、回复或密钥。");
        }
        finally { TestButton.IsEnabled = true; }
    }
}
