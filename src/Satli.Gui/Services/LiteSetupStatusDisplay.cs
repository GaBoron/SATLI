using Satli.Core.SatliLite;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

/// <summary>Keeps installation, persisted activation and live connection distinct in setup guidance.</summary>
internal sealed record LiteSetupStatusDisplay(string Millennium, string Installed, string Enabled, string Connection, string NextStep)
{
    public static string SummaryFor(LiteSetupStatus status)
    {
        if (status.Connection.State == "millennium_paused") return UiText.Get("LiteSetupMillenniumPaused");
        if (status.Connection.State == "millennium_incomplete") return UiText.Get("LiteSetupMillenniumIncomplete");
        if (status.Connection.State == "legacy_bridge") return UiText.Get("LiteSetupLegacyBridgePending");
        if (!status.MillenniumInstalled) return UiText.Get("LiteSetupMillenniumMissing");
        if (!status.PluginInstalled) return UiText.Get("LiteSetupLiteMissing");
        if (status.PluginEnabled == false) return UiText.Get("LiteSetupInstalledDisabled");
        if (status.Connection.State == "incompatible") return UiText.Get("LiteSetupInstalledNeedsUpdate");
        if (status.Connection.Connected) return UiText.Get("LiteSetupConnectedReady");
        if (status.PluginEnabled == true)
            return status.Connection.State == "steam_stopped" ? UiText.Get("LiteSetupAwaitingSteam") : UiText.Get("LiteSetupAwaitingConnection");
        return UiText.Get("LiteSetupEnablementUnknown");
    }

    public static LiteSetupStatusDisplay From(LiteSetupStatus status)
    {
        var connection = status.Connection;
        if (connection.State is "millennium_paused" or "millennium_incomplete")
            return new(connection.State == "millennium_paused" ? UiText.Get("LiteStatusPaused") : UiText.Get("LiteStatusIncompleteFiles"),
                status.PluginInstalled ? UiText.Get("FilterInstalled") : UiText.Get("FilterNotInstalled"), UiText.Get("LiteStatusWaitingForMillennium"), UiText.Get("LiteStatusNotConnected"), connection.Message);
        var enabled = !status.PluginInstalled ? UiText.Get("LiteStatusPendingInstall")
            : !status.MillenniumInstalled ? UiText.Get("LiteStatusWaitingForMillennium")
            : status.PluginEnabled switch { true => UiText.Get("LiteStatusEnabled"), false => UiText.Get("LiteStatusDisabled"), null => UiText.Get("LiteStatusUnconfirmed") };
        var runtime = connection.Connected ? UiText.Get("LiteStatusConnected")
            : connection.State == "steam_stopped" ? UiText.Get("LiteStatusSteamNotRunning")
            : status.PluginEnabled == false ? UiText.Get("LiteStatusWaitingForActivation")
            : connection.State == "incompatible" ? UiText.Get("LiteStatusUpdateRequired")
            : connection.State == "legacy_bridge" ? UiText.Get("LiteStatusLegacyMigration")
            : UiText.Get("LiteStatusNotConnected");
        return new(status.MillenniumInstalled ? UiText.Get("FilterInstalled") : UiText.Get("FilterNotInstalled"), status.PluginInstalled ? UiText.Get("FilterInstalled") : UiText.Get("FilterNotInstalled"),
            enabled, runtime, NextStepFor(status));
    }

    private static string NextStepFor(LiteSetupStatus status)
    {
        var connection = status.Connection;
        if (connection.State == "legacy_bridge")
            return UiText.Get("LiteSetupRemoveLegacyFirst");
        if (!status.MillenniumInstalled)
            return UiText.Get("LiteSetupInstallBoth");
        if (!status.PluginInstalled)
            return UiText.Get("LiteSetupInstallOnlyLite");
        if (status.PluginEnabled == false)
            return UiText.Get("LiteSetupEnableInstructions");
        if (connection.State == "steam_stopped")
            return UiText.Get("LiteSetupSteamThenRefresh");
        if (connection.State == "incompatible")
            return UiText.Get("LiteSetupUpdateAndRestart");
        if (connection.Connected)
            return UiText.Get("LiteSetupReadyInstructions");
        if (status.PluginEnabled == true)
            return UiText.Get("LiteSetupRestartAndRefresh");
        return UiText.Get("LiteSetupCheckPluginToggle");
    }
}
