namespace Satli_Gui.Models;

public sealed class GuiSettings
{
    public string SteamDirectory { get; set; } = string.Empty;
    public string DataDirectory { get; set; } = string.Empty;
    public bool Offline { get; set; }
    public bool UseLegacyBinInstallation { get; set; }
    public string UiLanguage { get; set; } = "system";
    public string Theme { get; set; } = "system";
    public string Material { get; set; } = "mica";
    public bool LoggingEnabled { get; set; } = true;
    public string LogLevel { get; set; } = "standard";
    public int LogRetentionDays { get; set; } = 30;
    public bool LogWordWrap { get; set; } = true;
    public bool CheckForUpdatesOnStartup { get; set; } = true;
    public NetworkSettings Network { get; set; } = new();
    public DownloadSourceSettings DownloadSources { get; set; } = new();
    public SteamLibrarySettings SteamLibrary { get; set; } = new();
    public AiSettings Ai { get; set; } = new();
}
