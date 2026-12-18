using System.Text;
using Satli_Gui.Localization;

namespace Satli_Gui.Models;

public sealed record InstallFailure(string AppId, string GameName, string Message);

public sealed record InstallOperationSummary(
    int Succeeded,
    int Failed,
    IReadOnlyList<InstallFailure> Failures)
{
    public bool HasSucceededItems => Succeeded > 0;

    public string Message
    {
        get
        {
            if (Failed == 0)
            {
                return Succeeded == 1
                    ? UiText.Get("SelectedTranslationInstalled")
                    : UiText.Format("SelectedTranslationsInstalled", Succeeded);
            }

            var builder = new StringBuilder();
            builder.Append(UiText.Format("BatchInstallSummary", Succeeded, Failed));
            if (Succeeded > 0)
            {
                builder.Append(UiText.Get("BatchInstallDidNotStop"));
            }
            foreach (var failure in Failures)
            {
                builder.AppendLine();
                builder.Append($"{failure.AppId} {failure.GameName}：{failure.Message}");
            }
            return builder.ToString();
        }
    }

    public static InstallOperationSummary? TryCreate(CliRunResult result)
    {
        var completed = result.Events.LastOrDefault(item =>
            item.Operation == "install" && item.Event == "completed");
        if (completed is null
            || !completed.Payload.TryGetProperty("succeeded", out var succeededValue)
            || !succeededValue.TryGetInt32(out var succeeded)
            || !completed.Payload.TryGetProperty("failed", out var failedValue)
            || !failedValue.TryGetInt32(out var failed))
        {
            return null;
        }

        var failures = result.Events
            .Where(item => item.Operation == "install" && item.Event == "item-failed")
            .Select(item => new InstallFailure(
                StringValue(item, "app_id"),
                StringValue(item, "game_name"),
                StringValue(item, "message")))
            .ToList();
        return new InstallOperationSummary(succeeded, failed, failures);
    }

    private static string StringValue(SatliEvent item, string property) =>
        item.Payload.TryGetProperty(property, out var value)
            ? value.GetString() ?? string.Empty
            : string.Empty;
}
