using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core;
using Satli.Core.TranslationProjects;
using Satli_Gui.Models;
using Satli_Gui.Services;
using AchievementTranslation = Satli.Core.Formats.AchievementTranslation;
using AchievementPreviewRow = Satli.Core.Formats.AchievementPreviewRow;

namespace Satli_Gui.Controls;

public sealed partial class AiSettingsControl : UserControl
{
    private AiSettings _settings = new();
    private AiSettings? _pending;
    private bool _loading;
    private CancellationTokenSource? _operation;
    private PlanAccount[] _accounts = [];
    private IReadOnlyList<AiModel> _models = Array.Empty<AiModel>();
    public event EventHandler? SettingsChanged;

    private AiProvider Provider => AiProvider.All[ProviderBox.SelectedIndex];
    private PlanAccount? Account => AccountBox.SelectedIndex >= 0 && AccountBox.SelectedIndex < _accounts.Length
        ? _accounts[AccountBox.SelectedIndex] : null;
    private string Protocol => Provider.IsCustom
        ? (ProtocolBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "responses" : Provider.Protocol;

    public AiSettingsControl()
    {
        InitializeComponent();
        ProviderBox.ItemsSource = AiProvider.All.Select(provider => provider.Name).ToArray();
        Unloaded += (_, _) => _operation?.Cancel();
    }

    public void LoadSettings(AiSettings settings)
    {
        _loading = true;
        _settings = settings;
        var provider = AiProvider.Find(settings.Protocol, settings.Endpoint);
        var fresh = provider == AiProvider.Responses && string.IsNullOrEmpty(settings.Model)
            && string.IsNullOrEmpty(settings.ProtectedApiKey) && settings.OtherProviders is { Count: 0 };
        ProviderBox.SelectedIndex = AiProvider.All.IndexOf(fresh ? AiProvider.Plan : provider);
        _loading = false;
        ShowProfile();
    }

    private void Provider_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading && ProviderBox.SelectedIndex >= 0) ShowProfile();
    }

    private void ShowProfile()
    {
        _loading = true;
        var provider = Provider;
        var profile = AiTranslationSettings.Select(_settings, provider);
        var copilot = provider == AiProvider.Copilot;
        ProtocolBox.Visibility = provider.IsCustom ? Visibility.Visible : Visibility.Collapsed;
        ProtocolBox.SelectedIndex = profile.Protocol switch { "chat" => 1, "anthropic" => 2, _ => 0 };
        EndpointBox.IsReadOnly = !provider.IsCustom;
        EndpointBox.Header = copilot ? "本机客户端" : "接口地址";
        EndpointBox.PlaceholderText = copilot ? "未找到独立版 copilot.exe" : "完整 HTTPS 地址";
        EndpointBox.Text = copilot ? "" : profile.Endpoint;
        ProviderHint.Text = provider.Hint.Length > 0 ? provider.Hint : provider.IsCustom
            ? "仅填写你信任的完整 HTTPS 接口地址，不要包含凭据、查询参数或片段。"
            : "请使用允许第三方应用调用的 API 密钥。普通会员和编程套餐可能不包含 API 额度。";
        PlanPanel.Visibility = provider.IsPlan ? Visibility.Visible : Visibility.Collapsed;
        KeyPanel.Visibility = provider.IsPlan || copilot ? Visibility.Collapsed : Visibility.Visible;
        ModelsButton.Visibility = provider.ModelsEndpoint is null ? Visibility.Collapsed : Visibility.Visible;
        ModelBox.IsReadOnly = provider.IsPlan;
        ModelBox.PlaceholderText = provider.IsPlan ? "登录并获取模型列表后选择"
            : provider.ModelsEndpoint is null ? "输入模型 ID" : "输入模型 ID 或从列表选择";
        ModelBox.Text = copilot && string.IsNullOrEmpty(profile.Model) ? "auto" : profile.Model;
        StructuredBox.Visibility = copilot ? Visibility.Collapsed : Visibility.Visible;
        StructuredBox.IsChecked = profile.StructuredOutput;
        SearchBox.IsChecked = profile.WebSearch;
        ResetDestination();
        StatusText.Text = "";
        _loading = false;
        if (provider.IsPlan)
            _ = RunAsync("读取订阅账户", token => LoadAccountsAsync(profile.AccountId, token), local: true);
        else if (copilot)
            _ = RunAsync("查找本机客户端", async token =>
            {
                var executable = await Task.Run(CopilotTranslation.FindExecutable, token);
                token.ThrowIfCancellationRequested();
                EndpointBox.Text = executable ?? "";
                if (executable is null) StatusText.Text = "请将独立版 copilot.exe 加入 PATH，登录后重启 SATLI。";
            }, local: true);
    }

    private void Protocol_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading && ProviderBox.SelectedIndex >= 0) ResetDestination();
    }

    private void Endpoint_Changed(object sender, TextChangedEventArgs e)
    {
        if (!_loading && ProviderBox.SelectedIndex >= 0 && Provider.IsCustom) ResetDestination();
    }

    private void ResetDestination()
    {
        KeyBox.Password = "";
        ResetModels();
        SearchBox.IsEnabled = Protocol is "responses" or "anthropic" or "openai-plan";
        if (!SearchBox.IsEnabled) SearchBox.IsChecked = false;
        var saved = AiTranslationSettings.Select(_settings, Provider);
        var match = saved.Protocol == Protocol && saved.Endpoint == EndpointBox.Text.Trim()
            && !string.IsNullOrEmpty(saved.ProtectedApiKey);
        ClearButton.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
        KeyStatus.Text = match ? "已为此接口加密保存密钥，仅当前 Windows 用户可用。"
            : "此接口尚未保存密钥。密钥按服务分开加密保存，更换地址或协议后需重新填写。";
    }

    private AiSettings Draft()
    {
        var profile = new AiProfile
        {
            Protocol = Protocol, Endpoint = EndpointBox.Text.Trim(), Model = ModelBox.Text.Trim(),
            AccountId = Account?.Id ?? "", StructuredOutput = StructuredBox.IsChecked == true,
            WebSearch = SearchBox.IsChecked == true,
        };
        if (Provider.IsPlan && Account?.SignedIn != true) throw new UsageException("请先登录订阅账户。");
        return AiTranslationSettings.Activate(_settings, profile, KeyBox.Password.Trim());
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var draft = Draft();
            AiTranslationClient.ValidateOptions(AiTranslationSettings.Options(draft), AiTranslationSettings.Key(draft));
            Save(draft);
        }
        catch (UsageException error) { StatusText.Text = error.Message; }
        catch
        {
            StatusText.Text = "无法加密密钥，设置未保存。请检查当前 Windows 用户环境。";
            _ = App.Logs.WriteAsync("警告", "AI 翻译", "AI 设置加密失败。");
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        var saved = AiTranslationSettings.Select(_settings, Provider);
        var updated = AiTranslationSettings.Activate(_settings, saved, "", clear: true);
        // Removing an inactive provider's key must not switch the editor to that provider.
        if (saved != _settings) updated = AiTranslationSettings.Activate(updated, _settings, "");
        Save(updated);
    }

    private void Save(AiSettings next)
    {
        _pending = next;
        Form.IsEnabled = false;
        _ = App.Logs.WriteAsync("信息", "AI 翻译", "开始保存 AI 设置。");
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public AiSettings ReadSettings() => _pending ?? _settings;

    public void ReportSaved(bool success)
    {
        if (_pending is null) return;
        if (success)
        {
            _settings = _pending;
            ResetDestination();
        }
        _pending = null;
        Form.IsEnabled = true;
        StatusText.Text = success ? "AI 设置已保存。" : "AI 设置保存失败，请重试。";
        _ = App.Logs.WriteAsync(success ? "信息" : "警告", "AI 翻译", StatusText.Text);
    }

    private async Task LoadAccountsAsync(string? selected, CancellationToken token)
    {
        var accounts = await App.AiAccounts.ListAsync(token);
        token.ThrowIfCancellationRequested();
        _loading = true;
        _accounts = accounts;
        AccountBox.ItemsSource = accounts.Select(a => a.Label).Append("添加其他账户").ToArray();
        var index = Array.FindIndex(accounts, a => a.Id == selected);
        AccountBox.SelectedIndex = index < 0 ? accounts.Length : index;
        _loading = false;
        UpdateAccount();
    }

    private void Account_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) UpdateAccount();
    }

    private void UpdateAccount()
    {
        SignOutButton.IsEnabled = Account?.SignedIn == true;
        ModelsButton.IsEnabled = !Provider.IsPlan || SignOutButton.IsEnabled;
        ResetModels();
        var saved = AiTranslationSettings.Select(_settings, Provider);
        ModelBox.Text = Account?.Id == saved.AccountId ? saved.Model : "";
    }

    private async void SignIn_Click(object sender, RoutedEventArgs e)
    {
        var connected = await RunAsync("订阅授权", async token =>
        {
            using var http = CreateClient();
            StatusText.Text = "请在系统浏览器中完成授权，然后返回此处。";
            var result = await App.AiAccounts.SignInAsync(http, Account?.Id, new ExternalUriLauncher().LaunchAsync, token);
            await LoadAccountsAsync(result.Id, token);
            if (result.First && XamlRoot is not null)
                await new ContentDialog
                {
                    XamlRoot = XamlRoot, Title = "已连接 ChatGPT 订阅",
                    Content = "保存配置后，参考翻译将使用该账户的套餐额度或点数。可在 ChatGPT 设置中管理用量。",
                    CloseButtonText = "知道了",
                }.ShowAsync();
            StatusText.Text = "授权成功，请获取模型列表。";
        });
        if (connected && IsLoaded) await FetchModelsAsync();
    }

    private async void SignOut_Click(object sender, RoutedEventArgs e)
    {
        if (Account is not { SignedIn: true } account) return;
        await RunAsync("退出订阅账户", async token =>
        {
            using var http = App.ViewModel.Settings.Offline ? null : CreateClient();
            var revoked = await App.AiAccounts.SignOutAsync(http, account.Id, token);
            await LoadAccountsAsync(account.Id, CancellationToken.None);
            StatusText.Text = revoked ? "已退出账户。" : "已清除本机令牌，未确认远端撤销。请在 ChatGPT 设置中断开连接。";
            if (!revoked) await App.Logs.WriteAsync("警告", "AI 翻译", "本机已退出，远端撤销未确认。");
        }, local: true, seconds: 20);
    }

    private void ResetModels()
    {
        _models = Array.Empty<AiModel>();
        ModelPicker.ItemsSource = null;
        ModelPicker.Visibility = Visibility.Collapsed;
        ModelsButton.IsEnabled = !Provider.IsPlan || Account?.SignedIn == true;
    }

    private async void Models_Click(object sender, RoutedEventArgs e) => await FetchModelsAsync();

    private Task FetchModelsAsync() => RunAsync("获取模型列表", async token =>
    {
        var draft = Draft();
        using var http = CreateClient();
        var key = Provider.IsPlan ? await App.AiAccounts.AccessAsync(http, draft.AccountId, token)
            : AiTranslationSettings.Key(draft);
        var models = await Provider.ListModelsAsync(http, key, token);
        token.ThrowIfCancellationRequested();
        ResetModels();
        _models = models;
        ModelPicker.ItemsSource = models.Select(m => m.Name).ToArray();
        ModelPicker.Visibility = models.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ModelPicker.SelectedIndex = Array.FindIndex(models.ToArray(), m => m.Id == draft.Model);
        if (Provider.IsPlan && ModelPicker.SelectedIndex < 0) ModelBox.Text = "";
        StatusText.Text = models.Count > 0 ? $"已获取 {models.Count} 个模型，请选择支持对话的模型。"
            : "未找到可用模型，请检查账户权限。";
    }, seconds: 45);

    private void Model_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ModelPicker.SelectedIndex >= 0 && ModelPicker.SelectedIndex < _models.Count)
            ModelBox.Text = _models[ModelPicker.SelectedIndex].Id;
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        await RunAsync("模型测试", async token =>
        {
            var draft = Draft();
            using var http = CreateClient();
            var result = await AiTranslationSettings.Client(http, draft, App.AiAccounts).TranslateAsync(
                AiTranslationSettings.Options(draft), AiTranslationSettings.Key(draft), "0", "Connection test", "schinese",
                new AchievementPreviewRow[] { new(1, "CONNECTION_TEST",
                    new Dictionary<string, AchievementTranslation> { ["english"] = new("Test", "") }) }, null, token);
            if (result.Translations.Count != 1)
                throw new UsageException(result.Errors.Values.FirstOrDefault() ?? "未返回有效译文。");
            StatusText.Text = "模型连接与译文校验通过。更改配置后请保存。";
        }, seconds: 130);
    }

    private static HttpClient CreateClient() =>
        NetworkHttpClientFactory.Create(App.ViewModel.Settings.Network, allowAutoRedirect: false);

    private void Cancel_Click(object sender, RoutedEventArgs e) => _operation?.Cancel();

    private async Task<bool> RunAsync(string action, Func<CancellationToken, Task> run, bool local = false, int seconds = 180)
    {
        if (_operation is not null) return false;
        if (!local && App.ViewModel.Settings.Offline)
        {
            StatusText.Text = "离线模式下无法连接 AI 服务。";
            return false;
        }
        using var operation = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        _operation = operation;
        Form.IsEnabled = false;
        CancelButton.Visibility = Visibility.Visible;
        StatusText.Text = $"正在{action}…";
        try
        {
            await App.Logs.WriteAsync("信息", "AI 翻译", $"开始{action}。");
            await run(operation.Token);
            if (StatusText.Text == $"正在{action}…") StatusText.Text = "";
            await App.Logs.WriteAsync("信息", "AI 翻译", $"{action}完成。");
            return true;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = $"{action}已取消或超时。";
            await App.Logs.WriteAsync("信息", "AI 翻译", StatusText.Text);
        }
        catch (Exception ex)
        {
            // Only messages authored by our validation code may reach the UI.
            StatusText.Text = ex is UsageException usage ? usage.Message : Provider.IsPlan
                ? $"{action}失败，请检查网络和套餐权限，或重新登录。"
                : $"{action}失败，请检查密钥和权限。若接口不提供模型列表，可手动输入模型 ID。";
            await App.Logs.WriteAsync("警告", "AI 翻译", $"{action}失败。");
        }
        finally
        {
            Form.IsEnabled = true;
            CancelButton.Visibility = Visibility.Collapsed;
            _operation = null;
        }
        return false;
    }
}
