param([switch]$Zip)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
# The project's <Version> is the only place the version is set: YYYY.MM.DD.# (release date, then that day's release count).
$project = Join-Path $projectRoot 'VideoTrimmer.csproj'
$version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
. (Join-Path $projectRoot 'version-rules.ps1')
$tags = @()
# Without Git, or outside a repository, only the format is checked.
if (Test-Path -LiteralPath (Join-Path $projectRoot '.git')) { try { $tags = @(& git -C $projectRoot tag --list 'v*') } catch { } }
Assert-BuildVersion $version $tags

# This builds three things:
# - artifacts\VideoTrimmer-<version>-win-x64 (and its .zip with -Zip): the portable copy. It is self-contained and
#   carries FFmpeg in its tools folder.
# - obj\installer-payload: what Setup installs into Program Files\WarmButter\VideoTrimmer. It is framework-dependent
#   (installed Warm Butter apps share the machine-wide .NET 8 Desktop Runtime) and has no FFmpeg of its own.
# - obj\shared-ffmpeg\WarmButter\_Common\FFmpeg\<build>: the FFmpeg that Setup installs into
#   Program Files\WarmButter\_Common, shared with the other installed Warm Butter apps.
# The last three lines of output name them for build-installer.ps1.

# Pinned GPL shared Windows FFmpeg build. Exact-frame exports need libx264, which LGPL builds leave out.
# Every Warm Butter app installs exactly the same files into the shared folder, so the archive, its hash and
# FFmpeg-BUILD.txt must match the other apps byte for byte.
$ffmpegRelease = 'autobuild-2026-10-27-18-38'
$ffmpegName = 'ffmpeg-n9.0.2-36-g6882969ce9-win64-gpl-shared-9.0'
$ffmpegSha256 = 'dbfef481021a393424c9bd4e588c8d568f0ebba780c01c63dfcb87c87be901c7'
$ffmpegBuildTxtSha256 = 'baadb53861f87162b2c01a12c301dcdc2c875ff84491f8685639483ce31ca1f0'
$ffmpegBuild = (Select-String -LiteralPath (Join-Path $projectRoot 'src\FfmpegRunner.cs') -Pattern 'SharedFfmpegBuild = "([^"]+)"').Matches[0].Groups[1].Value
if (!(Select-String -LiteralPath (Join-Path $projectRoot 'installer\VideoTrimmer.iss') -SimpleMatch "#define FfmpegBuild ""$ffmpegBuild""")) {
  throw 'installer\VideoTrimmer.iss and src\FfmpegRunner.cs name different FFmpeg builds.'
}

$cacheRoot = Join-Path $projectRoot "artifacts\.cache\ffmpeg-$ffmpegRelease"
$archivePath = Join-Path $cacheRoot "$ffmpegName.zip"
$extractRoot = Join-Path $cacheRoot 'extracted'
$ffmpegRoot = Join-Path $extractRoot $ffmpegName
New-Item -ItemType Directory -Path $cacheRoot -Force | Out-Null
if (!(Test-Path -LiteralPath $archivePath)) {
  $ffmpegUrl = "https://github.com/dgoldwas/ffmpeg-builds/releases/download/$ffmpegName/$ffmpegName.zip"
  Invoke-WebRequest -Uri $ffmpegUrl -OutFile "$archivePath.part" -UseBasicParsing
  Move-Item -LiteralPath "$archivePath.part" -Destination $archivePath -Force
}
$actualSha256 = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualSha256 -ne $ffmpegSha256) { throw "FFmpeg archive checksum mismatch. Expected $ffmpegSha256; got $actualSha256. Delete $archivePath and build again." }
# Always extract afresh, so the staged files come from the verified archive.
if (Test-Path -LiteralPath $extractRoot) { Remove-Item -LiteralPath $extractRoot -Recurse -Force }
Expand-Archive -LiteralPath $archivePath -DestinationPath $extractRoot -Force

# Stage the shared FFmpeg folder exactly as Setup installs it, under a stand-in Program Files folder.
$programFilesStandIn = Join-Path $projectRoot 'obj\shared-ffmpeg'
$sharedFfmpeg = Join-Path $programFilesStandIn "WarmButter\_Common\FFmpeg\$ffmpegBuild"
if (Test-Path -LiteralPath $programFilesStandIn) { Remove-Item -LiteralPath $programFilesStandIn -Recurse -Force }
New-Item -ItemType Directory -Path $sharedFfmpeg -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $ffmpegRoot 'bin\ffmpeg.exe'), (Join-Path $ffmpegRoot 'bin\ffprobe.exe') -Destination $sharedFfmpeg
Get-ChildItem -LiteralPath (Join-Path $ffmpegRoot 'bin') -Filter *.dll | Copy-Item -Destination $sharedFfmpeg
Copy-Item -LiteralPath (Join-Path $ffmpegRoot 'LICENSE.txt') -Destination (Join-Path $sharedFfmpeg 'FFmpeg-LICENSE.txt')
$buildText = "Build source: https://github.com/dgoldwas/ffmpeg-builds/releases/tag/$ffmpegName`r`n" +
  "FFmpeg archive: $ffmpegName.zip (SHA-256 $ffmpegSha256)`r`n" +
  "This is a GPL build of FFmpeg (it includes libx264). See FFmpeg-LICENSE.txt and https://ffmpeg.org/legal.html.`r`n"
$buildTxt = Join-Path $sharedFfmpeg 'FFmpeg-BUILD.txt'
[IO.File]::WriteAllText($buildTxt, $buildText, (New-Object Text.UTF8Encoding $false))
if ((Get-FileHash -LiteralPath $buildTxt -Algorithm SHA256).Hash.ToLowerInvariant() -ne $ffmpegBuildTxtSha256) {
  throw 'FFmpeg-BUILD.txt differs from the one the other Warm Butter apps install.'
}
$expectedFiles = @('FFmpeg-BUILD.txt', 'FFmpeg-LICENSE.txt', 'avcodec-63.dll', 'avdevice-63.dll', 'avfilter-12.dll', 'avformat-63.dll',
  'avutil-61.dll', 'ffmpeg.exe', 'ffprobe.exe', 'swresample-7.dll', 'swscale-10.dll')
$stagedFiles = @(Get-ChildItem -LiteralPath $sharedFfmpeg -Recurse | ForEach-Object Name | Sort-Object)
if (($stagedFiles -join ',') -ne (($expectedFiles | Sort-Object) -join ',')) { throw "Unexpected shared FFmpeg files: $($stagedFiles -join ', ')" }

$ffmpegExe = Join-Path $sharedFfmpeg 'ffmpeg.exe'
# FFmpeg writes its banner to stderr; Windows PowerShell 5.1 treats redirected stderr as errors under 'Stop'.
$ErrorActionPreference = 'Continue'
$encoders = (& $ffmpegExe -hide_banner -encoders 2>&1 | ForEach-Object { "$_" } | Out-String)
$filters = (& $ffmpegExe -hide_banner -filters 2>&1 | ForEach-Object { "$_" } | Out-String)
$ErrorActionPreference = 'Stop'
if ($encoders -notmatch 'libx264') { throw 'The bundled FFmpeg has no libx264 encoder, which exact-frame export needs.' }
foreach ($filter in @('zscale', 'tonemap', 'libplacebo', 'sidedata')) {
  if ($filters -notmatch "\b$filter\b") { throw "The bundled FFmpeg has no $filter filter, which HDR export needs." }
}

# Runs a packaged VideoTrimmer.exe's self-check and confirms which FFmpeg it finds. $programFiles stands in for
# Program Files, so the result doesn't depend on what this machine has installed.
function Test-Package([string]$folder, [string]$programFiles, [string]$expectedFfmpegFolder) {
  $exe = Join-Path $folder 'VideoTrimmer.exe'
  if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -ne $version) { throw "$exe does not report version $version." }
  $saved = $env:ProgramW6432
  $env:ProgramW6432 = $programFiles
  try {
    # VideoTrimmer is a GUI app, so wait for it explicitly.
    $check = Start-Process -FilePath $exe -ArgumentList '--check' -WindowStyle Hidden -Wait -PassThru
    $checkResult = Get-Content -LiteralPath (Join-Path $env:TEMP 'vt-check.txt') -Raw
    if ($check.ExitCode -ne 0 -or $checkResult.Trim() -ne 'ok') { throw "Self-check of $exe failed:`n$checkResult" }
    $find = Start-Process -FilePath $exe -ArgumentList '--find-ffmpeg' -WindowStyle Hidden -Wait -PassThru
    $found = @(Get-Content -LiteralPath (Join-Path $env:TEMP 'vt-ffmpeg.txt'))
    $expected = @((Join-Path $expectedFfmpegFolder 'ffmpeg.exe'), (Join-Path $expectedFfmpegFolder 'ffprobe.exe'))
    if ($find.ExitCode -ne 0 -or ($found -join '|') -ne ($expected -join '|')) { throw "$exe found FFmpeg at '$($found -join "', '")', expected '$($expected -join "', '")'." }
  } finally { $env:ProgramW6432 = $saved }
}

function Add-Docs([string]$folder) {
  Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination $folder
  Copy-Item -LiteralPath (Join-Path $projectRoot 'UPDATE.md') -Destination $folder
  Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination $folder -Recurse
  Set-Content -LiteralPath (Join-Path $folder 'VERSION.txt') -Value $version -NoNewline
}

# Portable: self-contained, with FFmpeg in tools\.
$publishRoot = Join-Path $projectRoot "artifacts\VideoTrimmer-$version-win-x64"
if (Test-Path -LiteralPath $publishRoot) { Remove-Item -LiteralPath $publishRoot -Recurse -Force }
& dotnet publish $project -c Release -r win-x64 --self-contained true -o $publishRoot
if ($LASTEXITCODE -ne 0) { throw 'Portable publish failed' }
if (!(Test-Path -LiteralPath (Join-Path $publishRoot 'coreclr.dll'))) { throw 'The portable publish is not self-contained.' }
$toolsRoot = Join-Path $publishRoot 'tools'
if (Test-Path -LiteralPath $toolsRoot) { Remove-Item -LiteralPath $toolsRoot -Recurse -Force }
Copy-Item -LiteralPath $sharedFfmpeg -Destination $toolsRoot -Recurse
Test-Package $publishRoot (Join-Path $projectRoot 'obj\no-program-files') $toolsRoot
Add-Docs $publishRoot

# Installer payload: framework-dependent, no FFmpeg.
$payloadRoot = Join-Path $projectRoot 'obj\installer-payload'
if (Test-Path -LiteralPath $payloadRoot) { Remove-Item -LiteralPath $payloadRoot -Recurse -Force }
& dotnet publish $project -c Release -r win-x64 --self-contained false -o $payloadRoot
if ($LASTEXITCODE -ne 0) { throw 'Installer payload publish failed' }
$unexpected = @(Get-ChildItem -LiteralPath $payloadRoot -Recurse | Where-Object { $_.Name -in @('coreclr.dll', 'hostfxr.dll', 'tools', 'ffmpeg.exe', 'ffprobe.exe') })
if ($unexpected) { throw "The installer payload should be framework-dependent without FFmpeg, but has $($unexpected.Name -join ', ')." }
Test-Package $payloadRoot $programFilesStandIn $sharedFfmpeg
Add-Docs $payloadRoot

if ($Zip) {
  $zipPath = "$publishRoot.zip"
  if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
  Add-Type -AssemblyName System.IO.Compression
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $archive = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
  try {
    Get-ChildItem -LiteralPath $publishRoot -File -Recurse | ForEach-Object {
      $entry = $_.FullName.Substring($publishRoot.Length).TrimStart([char[]]'\/').Replace('\', '/')
      [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
  } finally { $archive.Dispose() }
  Write-Host "Zipped $zipPath"
}
# build-installer.ps1 reads these last three lines.
Write-Output "Portable=$publishRoot"
Write-Output "Payload=$payloadRoot"
Write-Output "SharedFfmpeg=$sharedFfmpeg"
