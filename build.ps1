param(
    [switch]$SkipIcon
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$iconPath = Join-Path $root 'assets\app.ico'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'

function New-AppIcon {
    param([string]$OutputPath)

    Add-Type -AssemblyName System.Drawing
    Add-Type -Namespace LiteTranslateBuild -Name IconNative -MemberDefinition '[DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);'
    # DIB frames (not PNG-compressed frames): .NET Framework's Icon class reads
    # these reliably for the tray icon, the header logo, and the exe resource.
    $sizes = @(16, 20, 24, 32, 48, 64, 128)
    $frames = New-Object System.Collections.ArrayList

    foreach ($size in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $g.Clear([System.Drawing.Color]::Transparent)

        $pad = [float]($size * 0.035)
        $w = [float]($size - 2 * $pad)
        $r = [float]($size * 0.23)
        $d = [float]($r * 2)
        $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
        $gp.AddArc($pad, $pad, $d, $d, 180, 90)
        $gp.AddArc($pad + $w - $d, $pad, $d, $d, 270, 90)
        $gp.AddArc($pad + $w - $d, $pad + $w - $d, $d, $d, 0, 90)
        $gp.AddArc($pad, $pad + $w - $d, $d, $d, 90, 90)
        $gp.CloseFigure()

        $rect = New-Object System.Drawing.RectangleF($pad, $pad, $w, $w)
        $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.Color]::FromArgb(255, 59, 130, 246), [System.Drawing.Color]::FromArgb(255, 37, 99, 235), 45.0)
        $g.FillPath($brush, $gp)

        $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(70, 255, 255, 255), [float]([Math]::Max(1.0, $size * 0.025)))
        $g.DrawPath($pen, $gp)

        $fontPx = [float]($size * 0.56)
        $font = New-Object System.Drawing.Font('Microsoft YaHei UI', $fontPx, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $sf = New-Object System.Drawing.StringFormat
        $sf.Alignment = [System.Drawing.StringAlignment]::Center
        $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
        $sf.FormatFlags = [System.Drawing.StringFormatFlags]::NoWrap
        $textRect = New-Object System.Drawing.RectangleF(0, [float](-$size * 0.035), $size, $size)
        $glyph = [string][char]0x8BD1
        $g.DrawString($glyph, $font, [System.Drawing.Brushes]::White, $textRect, $sf)

        $g.Dispose()

        $hIcon = $bmp.GetHicon()
        $singleIcon = [System.Drawing.Icon]::FromHandle($hIcon)
        $ms = New-Object System.IO.MemoryStream
        $singleIcon.Save($ms)
        $single = $ms.ToArray()
        $ms.Dispose()
        $singleIcon.Dispose()
        [void][LiteTranslateBuild.IconNative]::DestroyIcon($hIcon)
        $bmp.Dispose()

        $imageSize = [BitConverter]::ToUInt32($single, 14)
        $imageOffset = [BitConverter]::ToUInt32($single, 18)
        $planes = [BitConverter]::ToUInt16($single, 10)
        $bitCount = [BitConverter]::ToUInt16($single, 12)
        $imageData = New-Object byte[] $imageSize
        [Array]::Copy($single, $imageOffset, $imageData, 0, $imageSize)
        [void]$frames.Add([PSCustomObject]@{ Size = $size; Bytes = $imageData; Planes = $planes; BitCount = $bitCount })
    }

    $fs = [System.IO.File]::Create($OutputPath)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$frames.Count)

    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        $dim = if ($frame.Size -ge 256) { 0 } else { [byte]$frame.Size }
        $bw.Write([byte]$dim)
        $bw.Write([byte]$dim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]$frame.Planes)
        $bw.Write([UInt16]$frame.BitCount)
        $bw.Write([UInt32]$frame.Bytes.Length)
        $bw.Write([UInt32]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) {
        $bw.Write($frame.Bytes)
    }
    $bw.Flush()
    $bw.Dispose()
    $fs.Dispose()
}

if (-not $SkipIcon -or -not (Test-Path $iconPath)) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $iconPath) -Force | Out-Null
    New-AppIcon -OutputPath $iconPath
    Write-Host "icon: $iconPath"
}

$common = @('/nologo', '/codepage:65001', '/utf8output', '/optimize+', "/lib:$framework")

$cscArgs = @()
$cscArgs += $common
$cscArgs += @('/target:winexe', '/platform:anycpu', "/out:$root\LiteTranslate.exe")
$cscArgs += @("/win32icon:$iconPath", "/win32manifest:$root\src\app.manifest", "/resource:$iconPath,app.ico")
foreach ($ref in @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll')) {
    $cscArgs += "/reference:$ref"
}
$cscArgs += (Get-ChildItem (Join-Path $root 'src\*.cs') | Sort-Object Name | ForEach-Object { $_.FullName })

Write-Host 'building LiteTranslate.exe ...'
& $csc $cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }

$testExe = Join-Path $root 'build\TranslatorTests.exe'
New-Item -ItemType Directory -Path (Split-Path -Parent $testExe) -Force | Out-Null
$testArgs = @()
$testArgs += $common
$testArgs += @('/target:exe', '/platform:anycpu', "/out:$testExe")
foreach ($ref in @('System.dll', 'System.Core.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll')) {
    $testArgs += "/reference:$ref"
}
$testArgs += @((Join-Path $root 'src\Translator.cs'), (Join-Path $root 'src\Config.cs'), (Join-Path $root 'tests\TranslatorTests.cs'))

Write-Host 'building build\TranslatorTests.exe ...'
& $csc $testArgs
if ($LASTEXITCODE -ne 0) { throw "test compile failed with exit code $LASTEXITCODE" }

$uiTestExe = Join-Path $root 'build\UiTests.exe'
$uiTestArgs = @()
$uiTestArgs += $common
$uiTestArgs += @('/target:exe', '/platform:anycpu', '/main:LiteTranslateUiTests.UiTests', "/win32manifest:$root\src\app.manifest", "/win32icon:$iconPath", "/resource:$iconPath,app.ico", "/out:$uiTestExe")
foreach ($ref in @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll')) {
    $uiTestArgs += "/reference:$ref"
}
$uiTestArgs += (Get-ChildItem (Join-Path $root 'src\*.cs') | Sort-Object Name | ForEach-Object { $_.FullName })
$uiTestArgs += (Join-Path $root 'tests\UiTests.cs')

Write-Host 'building build\UiTests.exe ...'
& $csc $uiTestArgs
if ($LASTEXITCODE -ne 0) { throw "UI test compile failed with exit code $LASTEXITCODE" }

Get-Item (Join-Path $root 'LiteTranslate.exe'), $testExe, $uiTestExe | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
