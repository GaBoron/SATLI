namespace Satli.Core.SatliLite;

/// <summary>Official release metadata used when unauthenticated GitHub API access is unavailable.</summary>
internal static class ComponentReleaseFallbacks
{
    // Published asset metadata from the official release endpoints. Keep each tuple together when updating.
    public static readonly OfficialReleaseAsset Millennium = new(
        "v3.7.0", "millennium-v3.7.0-windows-x86_64.zip", 4765800,
        "d85efc841fa92780823cc9c58d2041667d440e86a61857a231f9af329c04c31c",
        "https://github.com/SteamClientHomebrew/Millennium/releases/download/v3.7.0/millennium-v3.7.0-windows-x86_64.zip");

    public static readonly OfficialReleaseAsset Lite = new(
        "v0.3.0", "satli-lite.star", 103491,
        "cb19ca3c5dbdafd07725bb200d9a5b891c4a2a100966cbbb5f7c5c5f16af765c",
        "https://github.com/GaBoron/SATLI-lite/releases/download/v0.3.0/satli-lite.star");
}
