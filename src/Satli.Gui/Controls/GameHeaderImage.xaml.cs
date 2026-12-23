using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Satli_Gui.Controls;

public sealed partial class GameHeaderImage : UserControl
{
    public static readonly DependencyProperty AppIdProperty = DependencyProperty.Register(
        nameof(AppId),
        typeof(string),
        typeof(GameHeaderImage),
        new PropertyMetadata(string.Empty, OnAppIdChanged));

    private int _loadVersion;
    private string _displayedAppId = string.Empty;

    public GameHeaderImage()
    {
        InitializeComponent();
        Loaded += GameHeaderImage_Loaded;
    }

    public string AppId
    {
        get => (string)GetValue(AppIdProperty);
        set => SetValue(AppIdProperty, value);
    }

    private static void OnAppIdChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is GameHeaderImage control)
        {
            control.BeginLoad(args.NewValue as string ?? string.Empty);
        }
    }

    private void GameHeaderImage_Loaded(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(AppId) && _displayedAppId != AppId)
        {
            BeginLoad(AppId);
        }
    }

    private void BeginLoad(string appId)
    {
        var version = Interlocked.Increment(ref _loadVersion);
        _displayedAppId = string.Empty;
        HeaderImage.Source = null;
        HeaderImage.Visibility = Visibility.Collapsed;
        PlaceholderIcon.Visibility = Visibility.Visible;

        if (string.IsNullOrWhiteSpace(appId))
        {
            return;
        }

        _ = LoadAsync(appId, version);
    }

    private async Task LoadAsync(string appId, int version)
    {
        var path = App.SteamHeaders.TryGetCachedPath(appId)
            ?? await App.SteamHeaders.GetHeaderPathAsync(appId);
        if (string.IsNullOrWhiteSpace(path) || version != Volatile.Read(ref _loadVersion))
        {
            return;
        }

        byte[]? bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        if (bytes.Length == 0 || version != Volatile.Read(ref _loadVersion))
        {
            return;
        }

        if (DispatcherQueue.HasThreadAccess)
        {
            await ApplyBitmapAsync(appId, version, bytes);
        }
        else
        {
            DispatcherQueue.TryEnqueue(() => _ = ApplyBitmapAsync(appId, version, bytes));
        }
    }

    private async Task ApplyBitmapAsync(string appId, int version, byte[] bytes)
    {
        if (version != Volatile.Read(ref _loadVersion) || AppId != appId)
        {
            return;
        }

        try
        {
            using var memoryStream = new MemoryStream(bytes, writable: false);
            using IRandomAccessStream randomAccessStream = memoryStream.AsRandomAccessStream();
            var decodeWidth = !double.IsNaN(Width) && Width > 0
                ? (int)Math.Ceiling(Width * 2)
                : 324;
            var bitmap = new BitmapImage
            {
                DecodePixelType = DecodePixelType.Physical,
                DecodePixelWidth = Math.Clamp(decodeWidth, 128, 460),
            };
            await bitmap.SetSourceAsync(randomAccessStream);
            if (version != Volatile.Read(ref _loadVersion) || AppId != appId)
            {
                return;
            }
            _displayedAppId = appId;
            HeaderImage.Source = bitmap;
            HeaderImage.Visibility = Visibility.Visible;
            PlaceholderIcon.Visibility = Visibility.Collapsed;
        }
        catch (Exception)
        {
            if (version == Volatile.Read(ref _loadVersion))
            {
                ShowPlaceholder();
            }
        }
    }

    private void HeaderImage_ImageOpened(object sender, RoutedEventArgs e)
    {
        HeaderImage.Visibility = Visibility.Visible;
        PlaceholderIcon.Visibility = Visibility.Collapsed;
    }

    private void HeaderImage_ImageFailed(object sender, ExceptionRoutedEventArgs e) =>
        ShowPlaceholder();

    private void ShowPlaceholder()
    {
        _displayedAppId = string.Empty;
        HeaderImage.Source = null;
        HeaderImage.Visibility = Visibility.Collapsed;
        PlaceholderIcon.Visibility = Visibility.Visible;
    }
}
