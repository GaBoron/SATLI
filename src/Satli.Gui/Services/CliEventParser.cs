using System.Text.Json;
using Satli_Gui.Models;
using Satli_Gui.Serialization;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal static class CliEventParser
{
    public static SatliEvent Parse(string line)
    {
        SatliEvent parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(
                line,
                SatliJsonSerializerContext.Default.SatliEvent)
                ?? throw new InvalidDataException(UiText.Get("EmptySatliEvent"));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(UiText.Get("InvalidSatliEvent"), exception);
        }

        if (parsed.ProtocolVersion != 1)
        {
            throw new InvalidDataException(UiText.Format("UnsupportedGuiProtocol", parsed.ProtocolVersion));
        }
        return parsed;
    }
}
