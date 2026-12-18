using Satli.Core.TranslationProjects;
using Satli_Gui.Localization;

namespace Satli_Gui.Models;

public sealed record TranslationProjectItem(TranslationProject Project)
{
    public string Name => Project.GameName;
    public string Identity => $"App ID {Project.AppId} · {Project.VariantId} · {Project.TargetLanguage}";
    public string Status => Project.IsReady ? UiText.Get("ProjectEditable") : UiText.Get("ProjectMissingSource");
    public string DeleteLabel => Project.IsReady ? UiText.Get("ProjectDeleteDraft") : UiText.Get("ProjectDeleteRecord");
    public string Saved => UiText.Format("ProjectSavedAt", Project.SavedAt.ToLocalTime());
}
