using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public static class SteamLibraryCliOptions
{
    public static string? AppendScanArguments(
        List<string> arguments,
        GuiSettings settings)
    {
        var steamLibrary = SteamLibrarySettingsValidator.Normalize(settings.SteamLibrary);
        if (!steamLibrary.Enabled || settings.Offline)
        {
            return null;
        }
        if (!SteamLibrarySettingsValidator.IsConfigured(steamLibrary))
        {
            return UiText.Get("SteamLibraryCredentialsIncomplete");
        }
        arguments.Add("--include-owned-games");
        arguments.Add("--owned-account");
        arguments.Add(steamLibrary.SteamId);
        return null;
    }
}
