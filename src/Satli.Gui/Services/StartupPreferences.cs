using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Satli.Core.FileSystem;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

/// <summary>Access only the startup preferences, without migrating or decrypting other settings.</summary>
internal sealed class StartupPreferences(string path)
{
    private JsonObject Read()
    {
        try
        {
            using var stream = File.OpenRead(path);
            return JsonNode.Parse(stream, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })
                as JsonObject ?? throw new JsonException();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new JsonObject();
        }
    }

    public string ReadUiLanguage()
    {
        try
        {
            return Read()["UiLanguage"] is JsonValue value && value.TryGetValue<string>(out var language)
                ? UiText.Normalize(language)
                : UiText.SystemLanguage;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return UiText.SystemLanguage;
        }
    }

    public void EnableOffline()
    {
        // Never overwrite an unreadable settings file with defaults to save a single checkbox.
        var settings = Read();
        settings["Offline"] = true;
        FileOperations.WriteDurable(path, Encoding.UTF8.GetBytes(settings.ToJsonString(new() { WriteIndented = true })));
    }
}
