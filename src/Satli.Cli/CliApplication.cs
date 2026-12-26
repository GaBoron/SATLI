using System.Collections;
using Satli.Core;
using Satli.Core.State;

namespace Satli.Cli;

/// <summary>
/// Runs SATLI command-line operations without requiring a separate helper process.
/// </summary>
public static class CliApplication
{
    public static async Task<int> RunAsync(
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        IReadOnlyDictionary<string, string>? environmentOverrides = null,
        Action<string>? onJsonLine = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        var args = arguments.ToArray();
        var jsonLines = args.Contains("--jsonl", StringComparer.Ordinal);
        var events = new EventSink(jsonLines, output, onJsonLine);
        try
        {
            if (!args.Contains("--data-dir", StringComparer.Ordinal)
                && !IsReadOnlyJsonExport(args)
                && !args.Contains("--help", StringComparer.Ordinal)
                && !args.Contains("-h", StringComparer.Ordinal)
                && !args.Contains("--version", StringComparer.Ordinal))
            {
                DataDirectoryMigration.MigrateDefault(result =>
                {
                    if (!result.HasWarnings) return;
                    if (jsonLines)
                        events.Emit(CommandDispatcher.Operation(args), "warning",
                            new System.Text.Json.Nodes.JsonObject { ["message"] = result.Message });
                    else
                        error.WriteLine($"警告：{result.Message}");
                });
            }

            if (args.Contains("--version", StringComparer.Ordinal))
            {
                await output.WriteLineAsync("satli 4.1.1");
                return 0;
            }

            if (args.Length == 0
                || args.Contains("--help", StringComparer.Ordinal)
                || args.Contains("-h", StringComparer.Ordinal))
            {
                await output.WriteLineAsync("SATLI 4.1.1 - 安全安装、管理和恢复 Steam 成就翻译");
                await output.WriteLineAsync("命令：scan, install, catalog-json, lite, lite-install, local-import, status, restore, cache, petition, schema");
                await output.WriteLineAsync("catalog-json APP_ID --variant VARIANT：校验并缓存 JSON，不修改 Steam BIN。");
                await output.WriteLineAsync("schema export APP_ID --format json --output FILE [--variant-id ID] [--source BIN_OR_ZIP | --managed]：导出独立翻译 JSON；可加 --edits-file FILE --target-language CODE 导出编辑结果，不写回 Steam 或修订历史。");
                await output.WriteLineAsync("schema revisions export APP_ID REVISION --format json --output FILE [--variant-id ID]：导出历史修订；JSON 仅包含显示文本，不能取代完整 BIN。");
                await output.WriteLineAsync("lite-install --yes：退出 Steam 后下载并安装缺少的 Millennium 和插件，完成后仍需启用插件。");
                await output.WriteLineAsync("lite pause-millennium | resume-millennium --yes：退出 Steam 后暂停或恢复已识别的 Millennium 启动文件。");
                await output.WriteLineAsync("lite retire-legacy --yes：退出 Steam 后，仅将旧 satli.star 移入回收站，保留译文、快照和备份。");
                await output.WriteLineAsync("lite inspect | status APP_ID | resume APP_ID：检查连接、查询实际状态或刷新原请求。");
                await output.WriteLineAsync("lite import APP_ID (--catalog | --source FILE | --managed) --language LANGUAGE --yes [--variant ID]：发送 JSON 或转换 BIN/ZIP。默认拒绝覆盖。");
                await output.WriteLineAsync("覆盖已有译本需重新查询后明确提供 --replace-revision REVISION；含本地修改另需 --allow-local-edits。--dry-run 可先校验和预览。");
                return args.Length == 0 ? 2 : 0;
            }

            return await new CommandDispatcher(
                events,
                output,
                MergeEnvironment(environmentOverrides)).RunAsync(args);
        }
        catch (SatliException exception)
        {
            var operation = CommandDispatcher.Operation(args);
            if (jsonLines)
            {
                events.Emit(operation, "error", new System.Text.Json.Nodes.JsonObject
                {
                    ["message"] = exception.Message,
                    ["exit_code"] = exception.ExitCode,
                });
            }
            else
            {
                await error.WriteLineAsync($"错误：{exception.Message}");
            }
            return exception.ExitCode;
        }
        catch (OperationCanceledException)
        {
            await error.WriteLineAsync("已取消。");
            return 2;
        }
        catch (Exception exception)
        {
            if (jsonLines)
            {
                events.Emit(
                    CommandDispatcher.Operation(args),
                    "error",
                    new System.Text.Json.Nodes.JsonObject
                    {
                        ["message"] = $"未预期错误：{exception.Message}",
                        ["exit_code"] = 6,
                    });
            }
            else
            {
                await error.WriteLineAsync($"错误：{exception}");
            }
            return 6;
        }
    }

    private static bool IsReadOnlyJsonExport(string[] args)
    {
        var isExport = args.Length >= 2 && args[0] == "schema"
            && (args[1] == "export" || (args.Length >= 3 && args[1] == "revisions" && args[2] == "export"));
        var formatIndex = Array.IndexOf(args, "--format");
        // A display-text export must not migrate or create application history as a side effect.
        return isExport && formatIndex >= 0 && formatIndex + 1 < args.Length && args[formatIndex + 1] == "json";
    }

    private static IReadOnlyDictionary<string, string> MergeEnvironment(
        IReadOnlyDictionary<string, string>? overrides)
    {
        var environment = Environment.GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(
                item => (string)item.Key,
                item => Convert.ToString(item.Value) ?? string.Empty,
                StringComparer.OrdinalIgnoreCase);
        if (overrides is null)
        {
            return environment;
        }

        foreach (var item in overrides)
        {
            environment[item.Key] = item.Value;
        }
        return environment;
    }
}
