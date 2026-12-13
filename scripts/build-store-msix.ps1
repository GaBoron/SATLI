#requires -Version 7.3
[CmdletBinding()]
param([Parameter(Mandatory)][string] $OutputDirectory, [switch] $Fixture)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'StoreResources.psm1') -Force
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\Satli.Gui\Satli.Gui.csproj'
[xml] $projectXml = Get-Content -Raw -LiteralPath $project
$version = $projectXml.SelectSingleNode('/Project/PropertyGroup/Version').InnerText.Trim()
if ($version -notmatch '^[1-9]\d{0,4}\.(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})$' -or
    @($version.Split('.') | Where-Object { [int]$_ -gt 65535 }).Count -ne 0) {
    throw 'Expected a stable Store-compatible project version (major.minor.patch).'
}
if ($Fixture) {
    [xml] $manifest = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'store-fixture.AppxManifest.xml')
} else {
    if (-not $env:SATLI_STORE_MANIFEST) {
        throw 'Set SATLI_STORE_MANIFEST to AppxManifest.xml from the existing Store package.'
    }
    try { [xml] $manifest = $env:SATLI_STORE_MANIFEST }
    catch { throw 'Invalid Store manifest XML.' }
}
$ns = [Xml.XmlNamespaceManager]::new($manifest.NameTable)
$ns.AddNamespace('appx', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
$identity = $manifest.SelectSingleNode('/appx:Package/appx:Identity', $ns)
$apps = $manifest.SelectNodes('/appx:Package/appx:Applications/appx:Application', $ns)
if (-not $identity -or $apps.Count -ne 1 -or
    $identity.GetAttribute('ProcessorArchitecture') -ne 'x64' -or
    $apps[0].GetAttribute('Executable') -ne 'SATLI.exe' -or
    $apps[0].GetAttribute('Id') -cne 'App' -or
    $apps[0].GetAttribute('EntryPoint') -ne 'Windows.FullTrustApplication' -or
    $identity.GetAttribute('Name') -notmatch '^[A-Za-z0-9.-]{3,50}$' -or
    $identity.GetAttribute('Publisher') -notmatch '^CN=.+' -or
    ($Fixture.IsPresent -ne ($identity.GetAttribute('Name') -eq 'SATLI.CI'))) {
    throw 'Expected the x64 SATLI Store identity and a single full-trust SATLI.exe application.'
}
if ($manifest.SelectNodes('//*[local-name()="PackageDependency"]/@Name') |
    Where-Object { $_.Value -like 'Microsoft.WindowsAppRuntime*' }) {
    throw 'Use a self-contained Store manifest without a Windows App Runtime dependency.'
}
$identity.SetAttribute('Version', "$version.0")

$output = [IO.Path]::GetFullPath($OutputDirectory)
$package = Join-Path $output "SATLI-Store-v$version.msix"
if ((Test-Path -LiteralPath $package) -or (Test-Path -LiteralPath "$package.sha256")) {
    throw 'A package or checksum already exists. Refusing to overwrite it.'
}
[void][IO.Directory]::CreateDirectory($output)
$work = [IO.Directory]::CreateTempSubdirectory('satli-msix-')
$layout = Join-Path $work.FullName 'layout'
try {
    $publishArgs = @('publish', $project, '-c', 'Release', '-r', 'win-x64', '-o', $layout,
        '-p:Platform=x64', "-p:OutDir=$($work.FullName)\bin", '-p:PublishSingleFile=false',
        '-p:SelfContained=true', '-p:WindowsAppSDKSelfContained=true', '-p:CopyOutputSymbolsToPublishDirectory=false')
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) { throw 'SATLI publish failed.' }
    foreach ($name in 'SATLI.exe','SATLI.dll','Satli.CommandLine.dll','Satli.Core.dll') {
        if ((Get-Item -LiteralPath (Join-Path $layout $name)).VersionInfo.ProductVersion -cne $version) {
            throw "Unexpected version for $name."
        }
    }
    foreach ($name in 'README.md','LICENSE','THIRD_PARTY_NOTICES.md') {
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination $layout
    }
    $manifestPath = Join-Path $layout 'AppxManifest.xml'
    $manifest.Save($manifestPath)
    $icon = Join-Path $root 'src\Satli.Gui\Assets\AppIcon.source.png'
    New-SatliStoreIconResources -PayloadRoot $layout -SourcePath $icon -ManifestPath $manifestPath -WorkDirectory $work.FullName
    $makeAppx = Get-SatliWindowsSdkTool 'makeappx.exe'
    & $makeAppx pack /d $layout /p $package /no | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'MakeAppx failed.' }

    & python (Join-Path $PSScriptRoot 'store_package.py') $package
    if ($LASTEXITCODE -ne 0) { throw 'MSIX validation failed.' }
    (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash |
        Set-Content -Encoding ascii -LiteralPath "$package.sha256"
    if ($env:GITHUB_OUTPUT) {
        "package=$package" | Add-Content -LiteralPath $env:GITHUB_OUTPUT
        "version=$version" | Add-Content -LiteralPath $env:GITHUB_OUTPUT
    }
} finally {
    $work.Refresh()
    if ($work.Parent.FullName -ne [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath())) -or
        $work.LinkType -or -not $work.Name.StartsWith('satli-msix-')) {
        throw 'Unexpected temporary MSIX staging directory. Cleanup skipped.'
    }
    [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory(
        $work.FullName, [Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs,
        [Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin,
        [Microsoft.VisualBasic.FileIO.UICancelOption]::ThrowException)
}
