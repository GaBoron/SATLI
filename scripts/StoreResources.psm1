function Get-SatliWindowsSdkTool {
    param([Parameter(Mandatory)][string] $Name)

    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $kitsRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $candidate = Get-ChildItem -LiteralPath $kitsRoot -Directory -ErrorAction SilentlyContinue |
        Sort-Object { try { [Version]$_.Name } catch { [Version]'0.0.0.0' } } -Descending |
        ForEach-Object { Join-Path $_.FullName "x64\$Name" } |
        Where-Object { Test-Path -LiteralPath $_ } |
        Select-Object -First 1
    if (-not $candidate) {
        throw "$Name was not found. Install the Windows SDK packaging tools."
    }
    return $candidate
}

function New-SatliStoreAsset {
    param(
        [Parameter(Mandatory)][string] $SourcePath,
        [Parameter(Mandatory)][string] $DestinationPath,
        [Parameter(Mandatory)][int] $Size
    )

    Add-Type -AssemblyName System.Drawing
    $smallSource = Join-Path (Split-Path -Parent $SourcePath) 'AppIcon.small.source.png'
    if ($Size -le 24 -and
        (Split-Path -Leaf $SourcePath) -eq 'AppIcon.source.png' -and
        (Test-Path -LiteralPath $smallSource)) {
        $SourcePath = $smallSource
    }
    $source = [System.Drawing.Bitmap]::FromFile($SourcePath)
    try {
        if ($source.Width -ne $source.Height) {
            throw "Store asset source must be square: $SourcePath"
        }
        $bitmap = [System.Drawing.Bitmap]::new(
            $Size,
            $Size,
            [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.Clear([System.Drawing.Color]::Transparent)
                $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
                $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                $graphics.DrawImage(
                    $source,
                    [System.Drawing.Rectangle]::new(0, 0, $Size, $Size),
                    0,
                    0,
                    $source.Width,
                    $source.Height,
                    [System.Drawing.GraphicsUnit]::Pixel)
            }
            finally {
                $graphics.Dispose()
            }
            $bitmap.Save($DestinationPath, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $bitmap.Dispose()
        }
    }
    finally {
        $source.Dispose()
    }
}

function New-SatliStoreIconResources {
    param(
        [Parameter(Mandatory)][string] $PayloadRoot,
        [Parameter(Mandatory)][string] $SourcePath,
        [Parameter(Mandatory)][string] $ManifestPath,
        [Parameter(Mandatory)][string] $WorkDirectory
    )

    $assetRoot = Join-Path $PayloadRoot 'Assets'
    foreach ($logo in @(
        @{ Name = 'StoreLogo'; Size = 50 },
        @{ Name = 'Square44x44Logo'; Size = 44 },
        @{ Name = 'Square150x150Logo'; Size = 150 })) {
        New-SatliStoreAsset $SourcePath (Join-Path $assetRoot "$($logo.Name).png") $logo.Size
        foreach ($scale in @(100, 125, 150, 200, 400)) {
            $size = [int][Math]::Round($logo.Size * $scale / 100.0, [MidpointRounding]::AwayFromZero)
            New-SatliStoreAsset $SourcePath (Join-Path $assetRoot "$($logo.Name).scale-$scale.png") $size
        }
    }
    foreach ($size in @(16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256)) {
        foreach ($form in @('', '_altform-unplated', '_altform-lightunplated')) {
            $name = "Square44x44Logo.targetsize-$size$form.png"
            New-SatliStoreAsset $SourcePath (Join-Path $assetRoot $name) $size
        }
    }

    # The package's primary map must contain both shell logos and compiled XAML.
    # Stage only the app PRI and assets: merging the separate WinUI PRIs again
    # conflicts with the WinUI resources already included in the app PRI.
    $makePri = Get-SatliWindowsSdkTool 'makepri.exe'
    $configRoot = $WorkDirectory
    $inputRoot = Join-Path $configRoot 'input'
    New-Item -ItemType Directory -Path $inputRoot | Out-Null
    Copy-Item -LiteralPath $assetRoot -Destination (Join-Path $inputRoot 'Assets') -Recurse
    Copy-Item -LiteralPath (Join-Path $PayloadRoot 'SATLI.pri') -Destination $inputRoot
    $configPath = Join-Path $configRoot 'priconfig.xml'
    & $makePri createconfig /cf $configPath /dq lang-zh-CN_scale-100 /o | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw 'MakePri did not create the Store icon resource configuration'
    }
    [xml] $config = Get-Content -LiteralPath $configPath -Raw -Encoding UTF8
    [void] $config.resources.RemoveChild($config.resources.packaging)
    $config.resources.index.SetAttribute('startIndexAt', '')
    $config.Save($configPath)
    $indexPath = Join-Path $PayloadRoot 'resources.pri'
    & $makePri new /pr $inputRoot /cf $configPath /mn $ManifestPath /of $indexPath /o | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $indexPath)) {
        throw 'MakePri did not produce the Store icon resource index'
    }
}

Export-ModuleMember -Function Get-SatliWindowsSdkTool, New-SatliStoreIconResources
