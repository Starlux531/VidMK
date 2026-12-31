param([switch]$Test,[switch]$Stage,[switch]$SkinTest,[switch]$References)
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\build")
Add-Type -AssemblyName System.Drawing
$bitmap = New-Object Drawing.Bitmap 64,64
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = 'AntiAlias'
$brush = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#086C69'))
$graphics.FillEllipse($brush,1,1,62,62)
$white = [Drawing.Brushes]::White
$graphics.FillRectangle($white,10,16,44,25)
foreach ($x in 15,28,41) { $graphics.FillRectangle($brush,$x,22,8,13) }
$graphics.FillRectangle($white,14,44,14,5)
$graphics.FillRectangle($white,32,44,18,5)
$icon = [Drawing.Icon]::FromHandle($bitmap.GetHicon())
$stream = [IO.File]::Create("$PSScriptRoot\build\VidMK.ico")
try { $icon.Save($stream) } finally { $stream.Dispose(); $graphics.Dispose(); $brush.Dispose(); $bitmap.Dispose() }
$options = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/win32icon:build\VidMK.ico',
    '/resource:src\labels.tsv,labels.tsv','/resource:src\actions.tsv,actions.tsv','/resource:src\monitor.tsv,monitor.tsv',
    '/resource:src\Main.xaml,Main.xaml','/resource:src\TaiCore.png,TaiCore.png','/resource:build\VidMK.ico,VidMK.ico','/r:System.Xaml.dll',
    "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",
    '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','src\Memory.cs','src\Graphics.cs','src\Frames.cs','src\DiagnosticContext.cs','src\SessionLog.cs','src\Monitoring.cs','src\StrongSession.cs','src\Skins.cs','src\Meter.cs','src\Pressure.cs',
    'src\Design.cs','src\Layout.cs','src\Languages.cs','src\Notices.cs','src\MetricCard.cs','src\Rankings.cs','src\OptimizationArt.cs','src\OrbitArt.cs','src\SkinEffects.cs','src\WindowMemory.cs','src\Alerts.cs','src\DesktopSession.cs','src\LoginStartup.cs','src\App.cs')
& "$fx\csc.exe" /target:winexe /out:build\VidMK.exe @options
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test -or $SkinTest -or $References) {
    & "$fx\csc.exe" /target:exe /out:build\Probe.exe /define:PROBE /main:VidMK.Tests @options tests\Tests.cs tests\LifetimeTests.cs tests\VisualTests.cs tests\PressureTests.cs tests\LanguageTests.cs tests\WindowTests.cs tests\CsvTests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    if ($References) { & .\build\Probe.exe --references } elseif ($SkinTest) { & .\build\Probe.exe --skins } else { & .\build\Probe.exe }
    if ($LASTEXITCODE) { throw 'Test failed' }
}
if (-not $Stage) { Copy-Item -LiteralPath build\VidMK.exe -Destination VidMK.exe -Force }
