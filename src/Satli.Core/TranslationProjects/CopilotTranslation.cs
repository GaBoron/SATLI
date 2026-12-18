using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Satli.Core.TranslationProjects;

/// <summary>Use an already installed and signed-in standalone GitHub CLI client. Never start a shell or installer.</summary>
public static class CopilotTranslation
{
    public static string? FindExecutable()
    {
        // Ignore the current directory, network paths and the VS Code bootstrapper.
        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            var directory = entry.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(directory) || directory.Length < 3 || directory[1] != ':'
                || Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)).Equals("copilot-shim", StringComparison.OrdinalIgnoreCase))
                continue;
            var executable = Path.Combine(directory, "copilot.exe");
            if (File.Exists(executable)) return executable;
        }
        return null;
    }

    internal static async Task<string> GenerateAsync(string path, string model, string prompt, CancellationToken token)
    {
        var executable = FindExecutable() ?? throw new UsageException("未找到独立版 GitHub Copilot CLI，请安装并登录后重试。");
        if (!string.Equals(path, executable, StringComparison.OrdinalIgnoreCase))
            throw new UsageException("Copilot CLI 路径已改变，请在设置中确认后重新保存。");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = Environment.SystemDirectory,
        };
        // The only allowlisted tool is itself disabled. Piped input avoids exposing game text on the command line.
        foreach (var arg in new[]
        {
            "--silent", "--stream=off", "--no-color", "--no-auto-update", "--no-custom-instructions",
            "--disable-builtin-mcps", "--disable-mcp-server=computer-use", "--available-tools=ask_user",
            "--no-ask-user", "--deny-tool=shell,read,write,url", "--sync-session=off", "--log-level=none",
            "--disable-client-telemetry", $"--model={model}",
        }) start.ArgumentList.Add(arg);
        foreach (var variable in start.Environment.Keys.Where(key =>
            key.StartsWith("COPILOT_PROVIDER", StringComparison.OrdinalIgnoreCase)
            || key is "GITHUB_TOKEN" or "GH_TOKEN" or "COPILOT_GITHUB_TOKEN" or "NODE_OPTIONS").ToArray())
            start.Environment.Remove(variable);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        using var process = new Process { StartInfo = start };
        try { process.Start(); }
        catch (Win32Exception) { throw new UsageException("无法启动 GitHub Copilot CLI。"); }
        void Stop()
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
        }
        using var cancellation = timeout.Token.Register(Stop);
        try
        {
            var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
            var output = ReadAnswerAsync(process.StandardOutput, timeout.Token);
            // Copilot interprets @path syntax as a request to attach a file, including in otherwise plain text.
            await process.StandardInput.WriteLineAsync(prompt.Replace("@", "\\u0040").AsMemory(), timeout.Token);
            process.StandardInput.Close();
            var text = await output;
            await Task.WhenAll(errors, process.WaitForExitAsync(timeout.Token));
            timeout.Token.ThrowIfCancellationRequested();
            if (process.ExitCode != 0) throw new UsageException("请检查 GitHub Copilot CLI 版本、登录和模型权限。");
            return text;
        }
        catch (IOException) when (timeout.IsCancellationRequested) { throw new OperationCanceledException(timeout.Token); }
        finally { Stop(); }
    }

    private static async Task<string> ReadAnswerAsync(StreamReader reader, CancellationToken token)
    {
        var buffer = new char[4096];
        var text = new StringBuilder();
        while (true)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(), token);
            if (count == 0) return text.ToString();
            if (text.Length + count > 4 * 1024 * 1024) throw new IntegrityException("模型输出超过大小限制。");
            text.Append(buffer, 0, count);
        }
    }
}
