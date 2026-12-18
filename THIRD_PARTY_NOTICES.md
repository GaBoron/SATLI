# Third-Party Notices

This document summarizes the third-party software and content distributed with or accessed by SATLI. Each project retains its own copyright and license terms.

## Desktop application

### Framework and libraries

The Windows desktop interface uses the following dependencies:

- Microsoft Windows App SDK — MIT License
- Microsoft Windows SDK Build Tools — MIT License
- CommunityToolkit.Mvvm — MIT License
- [Microsoft IdentityModel](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet) (Microsoft, 8.19.1) — MIT License, used to validate OpenID Connect ID tokens
- [Microsoft.Bcl.Cryptography](https://github.com/dotnet/runtime) (Microsoft, 10.0.16) — MIT License, cryptographic support for IdentityModel
- Markdig — BSD 2-Clause License; used to render GitHub Release Markdown

### Distribution packaging

The independently distributed Windows installer is built with Inno Setup and includes the official Simplified Chinese message file from the Inno Setup source repository. Inno Setup and its message files remain subject to the Inno Setup license and their respective copyright notices.

### Command-line and core runtime

SATLI's command core and shared business logic are implemented with .NET and run
inside the desktop application. A separate command-line host is available in the
source tree for development and automation and is not included in desktop packages.
No Python runtime, Dulwich, urllib3, or Git installation is included or required.

### Optional AI services

SATLI can send translation requests to a service the user selects. Each provider's terms and usage limits apply.
The optional [GitHub Copilot CLI](https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-command-reference)
integration uses a separately installed client. SATLI does not distribute that client or any model weights.

### Steam display integration

SATLI can download the independent MIT-licensed
[SATLI-lite](https://github.com/GaBoron/SATLI-lite) plugin from its official GitHub Releases
when the user confirms installation in Settings or during JSON display management.
No display plugin or its JavaScript/Lua build dependencies are bundled.
SATLI-lite requires the MIT-licensed
[Millennium](https://github.com/SteamClientHomebrew/Millennium) framework.
When the user confirms setup, SATLI downloads missing Millennium components from
the framework's official GitHub Releases, verifies the published asset digest,
and installs the Windows archive into the selected Steam directory. Existing
installations are preserved. Neither Millennium nor its standalone installer is
bundled with SATLI; Millennium retains its own copyright and [MIT license](https://github.com/SteamClientHomebrew/Millennium/blob/main/LICENSE.md).

## Translation data and game content

SATLI downloads community-maintained achievement schema files from [GaBoron/steam-achievement-translation-library](https://github.com/GaBoron/steam-achievement-translation-library). That repository has its own mixed-rights notice.

Original game content, achievement text, Steam schema content, names, and trademarks remain the property of their respective rights holders.

## Acknowledgements

Thanks to GitHub user [KneeArcher](https://github.com/KneeArcher) for sharing a prototype in translation-library Issue #94 and for helping define the desired workflow. The contributor explicitly licensed the source ZIP attached to that issue under the MIT License in [this comment](https://github.com/GaBoron/steam-achievement-translation-library/issues/94#issuecomment-4935293487). The initial SATLI implementation remains an independent clean-room implementation and does not copy the prototype's source.

The separate MIT-licensed [PanVena/SteamAchievementLocalizer](https://github.com/PanVena/SteamAchievementLocalizer) project edits and authors Steam achievement localizations. SATLI integrates translation discovery, import, editing, installation, restoration, and management in one Windows application.
