using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal static class LegacyBinInstallation
{
    public static string LockedMessage => UiText.Get("LegacyBinLocked");

    public static bool IsInstallation(IReadOnlyList<string> arguments) => arguments.Count > 0
        && !arguments.Contains("--dry-run", StringComparer.Ordinal)
        && (arguments[0] is "install" or "local-import"
            || arguments[0] == "schema" && arguments.Count > 1
                && (arguments[1] == "apply"
                    || arguments.Count > 2 && arguments[1] == "revisions" && arguments[2] == "activate"));
}
