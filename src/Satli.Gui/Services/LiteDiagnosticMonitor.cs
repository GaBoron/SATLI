using Satli.Core.SatliLite;


namespace Satli_Gui.Services;

internal sealed class LiteDiagnosticMonitor(Func<string, Task> write)
{
    private CancellationTokenSource? _stop;
    private string? _directory;

    public void Configure(bool enabled, string directory, Func<LiteClient> connect)
    {
        if (!enabled)
        {
            Stop();
            return;
        }
        if (_stop != null && _directory == directory) return;
        Stop();
        _directory = directory;
        _stop = new CancellationTokenSource();
        var token = _stop.Token;
        _ = Task.Run(() => MonitorAsync(connect, token), token);
    }

    public void Stop()
    {
        _stop?.Cancel();
        _stop?.Dispose();
        _stop = null;
    }

    private async Task MonitorAsync(Func<LiteClient> connect, CancellationToken token)
    {
        LiteClient? client = null;
        Guid? session = null;
        string? previous = null;
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            do
            {
                string message;
                Guid? current = null;
                try
                {
                    client ??= connect();
                    var snapshot = await client.ReadDisplayDiagnosticsAsync(token);
                    current = snapshot?.Session;
                    message = Describe(snapshot);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    message = $"无法读取本机诊断心跳。错误类型={error.GetType().Name}。";
                }
                token.ThrowIfCancellationRequested();
                if (message == previous && current == session) continue;
                await write(message);
                previous = message;
                session = current;
            } while (await timer.WaitForNextTickAsync(token));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private static string Describe(LiteDisplayDiagnostics? snapshot)
    {
        if (snapshot is null) return "未收到有效心跳，等待 Steam 和 lite 启动或恢复。";
        if (!snapshot.FrontendAttached) return "心跳正常，Steam 前端尚未连接。";
        if (snapshot.Counters is not { } c) return "前端已连接，未收到有效显示统计。请确认 lite 支持运行时诊断。";
        return $"前端已连接。动态挂接={c.ActivityHook}，通知挂接={c.NotificationHook}。本次插件运行累计" +
            $"动态映射={c.ActivityMaps}，动态改写/读取={c.ActivityChanged}/{c.ActivityReads}，" +
            $"缓存改写/读取={c.CacheChanged}/{c.CacheReads}，通知改写/调用={c.NotificationsChanged}/{c.Notifications}，" +
            $"显示处理错误={c.Errors}。";
    }
}
