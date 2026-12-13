[CmdletBinding()]
param([Parameter(Mandatory)][string] $OutputDirectory, [switch] $Fixture)
$ErrorActionPreference = 'Stop'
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
    [xml] $manifest = $env:SATLI_STORE_MANIFEST
}
$ns = [Xml.XmlNamespaceManager]::new($manifest.NameTable)
$ns.AddNamespace('appx', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
$identity = $manifest.SelectSingleNode('/appx:Package/appx:Identity', $ns)
$apps = $manifest.SelectNodes('/appx:Package/appx:Applications/appx:Application', $ns)
if (-not $identity -or $apps.Count -ne 1 -or
    $identity.GetAttribute('ProcessorArchitecture') -ne 'x64' -or
    $apps[0].GetAttribute('Executable') -ne 'SATLI.exe' -or
    -not $identity.GetAttribute('Name') -or -not $identity.GetAttribute('Publisher') -or
    (-not $Fixture -and $identity.GetAttribute('Name') -eq 'SATLI.CI')) {
    throw 'Expected the existing x64 SATLI Store manifest with exactly one SATLI.exe application.'
}
$identity.SetAttribute('Version', "$version.0")
# Preserve framework-dependent deployment when the existing manifest declares the runtime.
$frameworkDependent = @($manifest.SelectNodes('//*[local-name()="PackageDependency"]') |
    Where-Object { $_.GetAttribute('Name') -like 'Microsoft.WindowsAppRuntime.*' }).Count -ne 0
$selfContained = if ($frameworkDependent) { 'false' } else { 'true' }

$output = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $output -Force | Out-Null
$layout = Join-Path ([IO.Path]::GetTempPath()) ('satli-msix-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $layout | Out-Null
try {
    $publishArgs = @('publish', $project, '-c', 'Release', '-r', 'win-x64', '-o', $layout,
        '-p:WindowsPackageType=None', '-p:PublishSingleFile=false', '-p:SelfContained=true',
        "-p:WindowsAppSDKSelfContained=$selfContained", '-p:WindowsAppSdkBootstrapInitialize=false')
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) { throw 'SATLI publish failed.' }
    foreach ($required in @('SATLI.exe', 'SATLI.pri')) {
        if (-not (Test-Path -LiteralPath (Join-Path $layout $required) -PathType Leaf)) {
            throw "Missing required WinUI build output: $required"
        }
    }
    $manifest.Save((Join-Path $layout 'AppxManifest.xml'))

    Add-Type -AssemblyName System.Drawing
    $icon = [Drawing.Image]::FromFile((Join-Path $root 'src\Satli.Gui\Assets\AppIcon.source.png'))
    $sizes = @{
        Logo = @(50,50); Square30x30Logo = @(30,30); Square44x44Logo = @(44,44)
        Square70x70Logo = @(70,70); Square71x71Logo = @(71,71); Square150x150Logo = @(150,150)
        Square310x310Logo = @(310,310); Wide310x150Logo = @(310,150)
        BadgeLogo = @(24,24); SplashScreen = @(620,300)
    }
    $generated = @{}
    function Save-Logo([string] $path, [int[]] $size) {
        if (-not $path.EndsWith('.png', [StringComparison]::OrdinalIgnoreCase) -or
            [IO.Path]::IsPathRooted($path) -or $path -match '(^|[\\/])\.\.([\\/]|$)|:') {
            throw 'Expected a relative PNG path in the Store manifest.'
        }
        $dest = [IO.Path]::GetFullPath((Join-Path $layout $path))
        $key = "$($size[0])x$($size[1])"
        if ($generated.ContainsKey($dest)) {
            if ($generated[$dest] -ne $key) { throw "Store artwork path reused at different dimensions: $path" }
            return
        }
        $generated[$dest] = $key
        $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dest)
        $bitmap = [Drawing.Bitmap]::new($size[0], $size[1])
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $side = [Math]::Min($size[0], $size[1])
            $graphics.DrawImage($icon, [Drawing.Rectangle]::new(
                [int](($size[0] - $side) / 2), [int](($size[1] - $side) / 2), $side, $side))
            $bitmap.Save($dest, [Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }
    try {
        $storeLogo = $manifest.SelectSingleNode('/appx:Package/appx:Properties/appx:Logo', $ns)
        if (-not $storeLogo) { throw 'Missing Store logo in the package manifest.' }
        Save-Logo $storeLogo.InnerText $sizes.Logo
        foreach ($node in $manifest.SelectNodes('//*[local-name()="VisualElements" or local-name()="DefaultTile" or local-name()="SplashScreen" or local-name()="LockScreen"]')) {
            foreach ($attr in $node.Attributes) {
                if ($sizes.ContainsKey($attr.LocalName)) { Save-Logo $attr.Value $sizes[$attr.LocalName] }
            }
            if ($node.LocalName -eq 'SplashScreen' -and $node.HasAttribute('Image')) {
                Save-Logo ($node.GetAttribute('Image')) $sizes.SplashScreen
            }
        }
    } finally { $icon.Dispose() }

    $sdkBin = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
    $makeAppx = Get-ChildItem -LiteralPath $sdkBin -Directory |
        Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64\makeappx.exe' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if (-not $makeAppx) { throw 'Windows SDK MakeAppx.exe is missing.' }

    $package = Join-Path $output 'SATLI.msix'
    & $makeAppx pack /d $layout /p $package /o
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $package -PathType Leaf)) {
        throw 'MakeAppx could not build the Store package.'
    }
    (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash |
        Set-Content -Encoding ascii -LiteralPath (Join-Path $output 'SATLI.msix.sha256')
} finally {
    Remove-Item -LiteralPath $layout -Recurse -Force
}
