using System.Diagnostics;
using Satli_Gui.Localization;
using Windows.System;

namespace Satli_Gui.Services;

internal static class GitHubIssueLauncher
{
    public static async Task OpenAsync(Uri uri, string failureKey, string? attachmentPath = null)
    {
        if (!await Launcher.LaunchUriAsync(uri))
        {
            throw new InvalidOperationException(UiText.Get(failureKey));
        }
        if (attachmentPath is null)
        {
            return;
        }

        var startInfo = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
        startInfo.ArgumentList.Add($"/select,{attachmentPath}");
        Process.Start(startInfo);
    }
}
