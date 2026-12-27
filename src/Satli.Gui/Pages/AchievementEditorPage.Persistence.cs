using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core;
using Satli.Core.SatliLite;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Satli_Gui.Localization;

namespace Satli_Gui.Pages;

public sealed partial class AchievementEditorPage
{
    private async void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        if (_inspection is null || _isBusy) return;
        await RunBusyAsync(async () =>
        {
            SchemaEditResult result;
            try
            {
                var destination = await TranslationJsonExportService.PickAsync(XamlRoot,
                    _inspection.AppId, _inspection.VariantId);
                if (destination is null) return;
                result = _project is null
                    ? await _editor.ExportAsync(_inspection, _targetLanguage,
                        _inspection.Rows, true, "json", destination.Output, destination.VariantId)
                    : await TranslationProjectService.ExportAsync(_inspection, _targetLanguage,
                        _inspection.Rows, destination.Output, destination.VariantId);
                await TranslationJsonExportService.LogCompletedAsync(_inspection.AppId, destination);
                App.ViewModel.ShowInfo(UiText.Format("TranslationJsonExported", result.Output), InfoBarSeverity.Success);
            }
            catch (Exception exception)
            {
                await TranslationJsonExportService.ReportFailureAsync(exception);
                return;
            }
            await OfferContributionAsync(result);
        });
    }

    private async void SendLite_Click(object sender, RoutedEventArgs e)
    {
        if (_inspection is null || _game is null) return;
        if (!await ConfirmIncompleteAsync(UiText.Get("SendToSATLILite")))
        {
            await App.Logs.WriteAsync("信息", "SATLI-lite", "用户取消发送编辑器译文。");
            return;
        }
        if (_project is { } project)
        {
            if (!await SaveDraftCheckpointAsync(force: true)) return;
            await App.Logs.WriteAsync("信息", "SATLI-lite", "开始发送前的 JSON 工程校验。");
            JsonObject translation;
            try { translation = await Task.Run(() => LiteTranslation.FromProject(project)); }
            catch (Exception exception)
            {
                App.ViewModel.ShowInfo(UiText.Format("TranslationValidationFailed", exception.Message), InfoBarSeverity.Error);
                await App.Logs.WriteAsync(exception is IntegrityException ? "警告" : "错误", "SATLI-lite",
                    "发送前的 JSON 工程校验未通过，请检查界面提示。");
                await App.Logs.WriteAsync("详细", "SATLI-lite",
                    $"App ID={project.AppId}；异常类型={exception.GetType().Name}。", detailed: true);
                await App.Logs.WriteAsync("调试", "SATLI-lite", exception.StackTrace ?? "", debug: true);
                return;
            }
            await App.Logs.WriteAsync("信息", "SATLI-lite", "发送前的 JSON 工程校验通过。");
            await App.Logs.WriteAsync("详细", "SATLI-lite",
                $"JSON 工程译本已构建。App ID={project.AppId}；语言数={translation["languages"]?.AsArray().Count ?? 0}；目标语言={_targetLanguage}。",
                detailed: true);
            await RunBusyAsync(() => App.ViewModel.Translations.SendEditedLiteAsync(XamlRoot, _game, _targetLanguage, translation));
            return;
        }
        var rows = _inspection.Rows.Select(row => new Satli.Core.Formats.AchievementPreviewRow(row.Index, row.ApiName,
            new Dictionary<string, Satli.Core.Formats.AchievementTranslation>(StringComparer.Ordinal)
            {
                [_targetLanguage] = new(row.TargetName, row.TargetDescription),
            })).ToArray();
        await RunBusyAsync(() => App.ViewModel.Translations.SendEditedLiteAsync(XamlRoot, _game, _targetLanguage, rows,
            "local-edit"));
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        await SaveChangesAsync();
    }

    private async Task<bool> SaveChangesAsync()
    {
        if (_project is not null) return await SaveDraftCheckpointAsync(force: true);
        if (!App.ViewModel.Settings.UseLegacyBinInstallation)
        {
            App.ViewModel.ShowInfo(LegacyBinInstallation.LockedMessage, InfoBarSeverity.Warning);
            return false;
        }
        if (!await ConfirmIncompleteAsync(UiText.Get("SaveLocally")))
        {
            return false;
        }
        if (!await ConfirmAsync(
                UiText.Get("ConfirmLocalAchievementWrite"),
                UiText.Get("LocalWriteCreatesBackup"),
                UiText.Get("ConfirmWriteBack")))
        {
            return false;
        }
        var saved = false;
        await _steamMutations.ExecuteAsync(XamlRoot, async () =>
        {
            await RunBusyAsync(async () =>
            {
                using var monitoringSuppression = App.ViewModel.Translations
                    .BeginSchemaMonitoringSuppression([_inspection!.AppId]);
                var result = await _editor.ApplyAsync(
                    _inspection!, _targetLanguage, _inspection!.Rows, allowIncomplete: true);
                await App.Logs.WriteAsync(
                    "信息",
                    "成就编辑",
                    $"本地编辑已写回；修改 {result.ChangedFields} 个字段。" +
                    (string.IsNullOrWhiteSpace(result.RevisionWarning) ? "" : $" {result.RevisionWarning}"));
                await App.Logs.WriteAsync(
                    "详细",
                    "成就编辑",
                    $"写回完成。App ID={_inspection.AppId}；目标语言={_targetLanguage}；" +
                    $"备份文件={Path.GetFileName(result.Backup)}。",
                    detailed: true);
                App.ViewModel.ShowInfo(
                    string.IsNullOrWhiteSpace(result.RevisionWarning)
                        ? UiText.Format("LocalEditSavedWithRevision", result.ChangedFields, result.Backup)
                        : UiText.Format("LocalEditSavedWithWarning", result.ChangedFields, result.RevisionWarning),
                    string.IsNullOrWhiteSpace(result.RevisionWarning)
                        ? InfoBarSeverity.Success
                        : InfoBarSeverity.Warning);
                try
                {
                    _drafts.Delete(_inspection, _targetLanguage);
                }
                catch (Exception exception)
                {
                    await App.Logs.WriteAsync("警告", "成就草稿", $"本机写回成功，但删除草稿失败：{exception.Message}");
                    await App.Logs.WriteExceptionDetailsAsync("成就草稿", exception);
                }
                _draftNeedsRevision = false;
                await LoadCoreAsync();
                saved = true;
            });
            return saved;
        });
        return saved;
    }

    private async void ExportBin_Click(object sender, RoutedEventArgs e) =>
        await ExportAsync("bin");

    private async void ExportZip_Click(object sender, RoutedEventArgs e) =>
        await ExportAsync("zip");

    private void History_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not null)
        {
            Frame.Navigate(typeof(RevisionHistoryPage), _game);
        }
    }

    private async Task ExportAsync(string format)
    {
        if (_project is not null) return;
        if (!await ConfirmIncompleteAsync(format == "bin" ? UiText.Get("ExportBIN") : UiText.Get("ExportSubmissionZIP")))
        {
            return;
        }
        var output = await PickDestinationAsync(format);
        if (output is null)
        {
            return;
        }
        await RunBusyAsync(async () =>
        {
            var result = await _editor.ExportAsync(
                _inspection!, _targetLanguage, _inspection!.Rows, true, format, output);
            await App.Logs.WriteAsync(
                "信息",
                "成就导出",
                $"已导出 {format.ToUpperInvariant()} 文件。" +
                (string.IsNullOrWhiteSpace(result.RevisionWarning) ? "" : $" {result.RevisionWarning}"));
            await App.Logs.WriteAsync(
                "详细",
                "成就导出",
                $"导出完成。App ID={_inspection.AppId}；目标语言={_targetLanguage}；" +
                $"文件={Path.GetFileName(result.Output)}。",
                detailed: true);
            App.ViewModel.ShowInfo(
                string.IsNullOrWhiteSpace(result.RevisionWarning)
                    ? UiText.Format("ExportedWithRevision", result.Output)
                    : UiText.Format("ExportedWithWarning", result.Output, result.RevisionWarning),
                string.IsNullOrWhiteSpace(result.RevisionWarning)
                    ? InfoBarSeverity.Success
                    : InfoBarSeverity.Warning);
            if (format == "zip" && string.IsNullOrWhiteSpace(result.RevisionWarning))
            {
                await OfferContributionAsync(result);
            }
        });
    }

    private Task OfferContributionAsync(SchemaEditResult result) =>
        _contributions.OfferAsync(XamlRoot, _game!, result, _project is null ? null :
            UiText.Format("ProjectSourceDetails", _project.Source, _project.RetrievedAt));
    private async Task<bool> SaveDraftCheckpointAsync(bool recordHistory = true, bool force = false)
    {
        _autosave.Stop();
        await _draftSaveGate.WaitAsync();
        try
        {
            if (_inspection is null) return false;
            if (!HasUnsavedChanges && !force && (!recordHistory || !_draftNeedsRevision)) return true;
            var language = _targetLanguage;
            var snapshot = _inspection.Rows.Select(row => new AchievementEditorRow
            {
                Index = row.Index, ApiName = row.ApiName, Translations = row.Translations,
                TargetName = row.TargetName, TargetDescription = row.TargetDescription,
            }).ToArray();
            if (_project is not null)
            {
                await TranslationProjectService.SaveAsync(_inspection, language, snapshot);
            }
            else
            {
                await _drafts.SaveAsync(_inspection, language, snapshot);
                _draftNeedsRevision = true;
                if (recordHistory)
                {
                    var revision = await _editor.RecordDraftAsync(_inspection, language, snapshot);
                    _draftNeedsRevision = !string.IsNullOrWhiteSpace(revision.RevisionWarning);
                    if (_draftNeedsRevision)
                    {
                        App.ViewModel.ShowInfo(UiText.Format("DraftSavedWithWarning", revision.RevisionWarning), InfoBarSeverity.Warning);
                        await App.Logs.WriteAsync("警告", "成就草稿", "草稿已保存，但修订历史记录未完成。");
                    }
                }
            }
            _editState.Accept(language, snapshot);
            UpdateStatus();
            StatusText.Text += UiText.Get("DraftSavedSuffix");
            await App.Logs.WriteAsync("信息", "成就草稿", $"草稿已保存；成就={snapshot.Length}。");
            await App.Logs.WriteAsync("详细", "成就草稿",
                $"草稿检查点。App ID={_inspection.AppId}；目标语言={language}。", detailed: true);
            if (HasUnsavedChanges) _autosave.Start();
            return true;
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("DraftSaveFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteAsync("错误", "成就草稿", $"保存失败；异常类型={exception.GetType().Name}。");
            return false;
        }
        finally { _draftSaveGate.Release(); }
    }

    private async Task<string?> PickDestinationAsync(string format)
    {
        try
        {
            var extension = format == "bin" ? ".bin" : ".zip";
            return NativeFilePickerService.PickSaveFile(
                App.WindowHandle,
                format == "bin" ? UiText.Get("ExportSteamAchievementSchema") : UiText.Get("ExportSubmissionZIP"),
                $"UserGameStatsSchema_{_inspection!.AppId}{extension}",
                format == "bin" ? UiText.Get("SteamAchievementSchema") : UiText.Get("SubmissionZip"),
                extension);
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("SavePickerFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("文件选择器", exception);
            return null;
        }
    }
}
