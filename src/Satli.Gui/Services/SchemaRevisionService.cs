using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed class SchemaRevisionService
{
    private readonly SatliCliService _cli = new();

    public async Task<IReadOnlyList<SchemaRevisionItem>> ListAsync(GameItem game)
    {
        var result = await RunAsync(["schema", "revisions", "list", game.AppId, "--jsonl"]);
        return result.Events
            .Where(item => item.Operation == "schema-revisions-list" && item.Event == "item-succeeded")
            .Select(item =>
            {
                var revision = SchemaRevisionItem.FromPayload(item.Payload);
                revision.BinInstallationEnabled = App.ViewModel.Settings.UseLegacyBinInstallation;
                return revision;
            })
            .ToArray();
    }

    public async Task<SchemaRevisionDiff> PreviewDiffAsync(
        GameItem game,
        SchemaRevisionItem revision)
    {
        var payload = await ShowPayloadAsync(game, revision);
        var current = RevisionPreview(payload.GetProperty("preview"), game, revision);
        if (string.IsNullOrWhiteSpace(revision.ParentSchemaSha256))
        {
            return new SchemaRevisionDiff(null, current);
        }

        var parent = (await ListAsync(game)).FirstOrDefault(item =>
            item.IsAvailable
            && item.SchemaSha256.Equals(
                revision.ParentSchemaSha256,
                StringComparison.OrdinalIgnoreCase));
        if (parent is null)
        {
            throw new InvalidDataException(UiText.Get("RevisionParentMissing"));
        }
        var parentPayload = await ShowPayloadAsync(game, parent);
        return new SchemaRevisionDiff(
            RevisionPreview(parentPayload.GetProperty("preview"), game, parent),
            current);
    }

    public async Task<IReadOnlyList<ReplacementPreview>> CompareAsync(
        GameItem game,
        SchemaRevisionItem revision)
    {
        var payload = await ShowPayloadAsync(game, revision);
        var target = RevisionPreview(payload.GetProperty("preview"), game, revision);
        if (!payload.TryGetProperty("current_preview", out var currentPayload))
        {
            return [target];
        }
        var current = ReplacementPreview.FromPayload(currentPayload, game.GameName) with
        {
            AppId = game.AppId,
            GameName = game.GameName,
            VariantId = UiText.Get("CurrentFile"),
            Action = "replace",
        };
        return [current, target];
    }

    public Task ExportAsync(
        GameItem game,
        SchemaRevisionItem revision,
        string format,
        string output) =>
        RunAsync(
            [
                "schema", "revisions", "export", game.AppId, revision.Commit,
                "--format", format,
                "--output", output,
                "--jsonl",
            ]);

    public Task ActivateAsync(GameItem game, SchemaRevisionItem revision, bool force)
    {
        var arguments = new List<string>
        {
            "schema", "revisions", "activate", game.AppId, revision.Commit,
            "--yes", "--jsonl",
        };
        if (force)
        {
            arguments.Add("--force");
        }
        return RunAsync(arguments);
    }

    private async Task<CliRunResult> RunAsync(List<string> arguments)
    {
        AddConfiguredPaths(arguments);
        var result = await _cli.RunAsync(
            arguments,
            networkSettings: App.ViewModel.Settings.Network,
            downloadSourceSettings: App.ViewModel.Settings.DownloadSources);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? UiText.Format("SatliRevisionOperationFailed", result.ExitCode)
                    : result.ErrorMessage);
        }
        return result;
    }

    private async Task<System.Text.Json.JsonElement> ShowPayloadAsync(
        GameItem game,
        SchemaRevisionItem revision)
    {
        var result = await RunAsync(
            ["schema", "revisions", "show", game.AppId, revision.Commit, "--jsonl"]);
        return RequiredPayload(result, "schema-revisions-show");
    }

    private static ReplacementPreview RevisionPreview(
        System.Text.Json.JsonElement previewPayload,
        GameItem game,
        SchemaRevisionItem revision) =>
        ReplacementPreview.FromPayload(previewPayload, game.GameName) with
        {
            AppId = game.AppId,
            GameName = game.GameName,
            VariantId = UiText.Format("TargetRevision", revision.ShortCommit),
            Action = "replace",
        };

    private static System.Text.Json.JsonElement RequiredPayload(
        CliRunResult result,
        string operation) =>
        result.Events.LastOrDefault(item =>
            item.Operation == operation && item.Event == "item-succeeded")?.Payload
        ?? throw new InvalidDataException(UiText.Format("SatliRevisionResultMissing", operation));

    private static void AddConfiguredPaths(List<string> arguments)
    {
        var settings = App.ViewModel.Settings;
        CliConfiguredPaths.AppendSteamDirectory(
            arguments,
            settings,
            App.ViewModel.Translations.DetectedSteamDirectory);
        CliConfiguredPaths.AppendDataDirectory(arguments, settings);
    }
}
