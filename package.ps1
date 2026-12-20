# Windows x64 portable package. Only the explicit file list may enter the archive.
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$presentMon = 'PresentMon-2.6.1-x64.exe'
$expected = '809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A'
if (!(Test-Path -LiteralPath $presentMon -PathType Leaf) -or (Get-FileHash -LiteralPath $presentMon -Algorithm SHA256).Hash -ne $expected) {
    throw "Place the verified $presentMon from https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1 in the repository root."
}
& .\build.ps1 -Stage
$app = Get-Item -LiteralPath '.\build\VidMK.exe'
$version = $app.VersionInfo.ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid assembly product version' }
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /out:build\ReleaseSmoke.exe /r:System.Xaml.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" tests\ReleaseSmoke.cs
if ($LASTEXITCODE) { throw 'Smoke test build failed' }
& .\build\ReleaseSmoke.exe $app.FullName $version
if ($LASTEXITCODE) { throw 'Release smoke test failed' }
$files = @('VidMK.exe', $presentMon, 'PresentMon-LICENSE.txt', 'PresentMon-THIRD_PARTY.txt',
           'README.md', 'docs/guide.md', 'docs/images/orbit.png', 'docs/images/candy.png')
$folder = Join-Path $PSScriptRoot "VidMK-$version-win-x64"
foreach ($name in $files) {
    $source = if ($name -eq 'VidMK.exe') { $app.FullName } else { Join-Path $PSScriptRoot $name }
    $target = Join-Path $folder $name
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    Copy-Item -LiteralPath $source -Destination $target -Force
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipPath = "$folder.zip"
$stream = [IO.File]::Create($zipPath)
try {
    $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $folder $name), $name)
        }
    } finally { $archive.Dispose() }
} finally { $stream.Dispose() }
$archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    if ($archive.Entries.Count -ne $files.Count) { throw 'Unexpected file count' }
    foreach ($name in $files) {
        $stream = $archive.GetEntry($name).Open()
        try { $hash = (Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash }
        finally { $stream.Dispose() }
        if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $folder $name) -Algorithm SHA256).Hash) {
            throw "Package verification failed for $name"
        }
    }
} finally { $archive.Dispose() }
$sha = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
"$sha  $([IO.Path]::GetFileName($zipPath))" | Set-Content -LiteralPath "$zipPath.sha256" -Encoding ascii
Get-Content -LiteralPath "$zipPath.sha256"
