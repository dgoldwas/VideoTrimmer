param(
  [string]$Compiler = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
  # Installs the new Setup.exe into Program Files after building it.
  [switch]$Install,
  # Publishes the Setup.exe as GitHub release v<version>, which installed copies offer as an update.
  [switch]$Release,
  # Also zips the portable copy (artifacts\VideoTrimmer-<version>-win-x64.zip).
  [switch]$Zip
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Compiler)) { throw "Inno Setup compiler not found: $Compiler" }
if ($Release -and (& git -C $PSScriptRoot status --porcelain)) { throw 'Commit your changes before releasing, so the release tag matches the build.' }
. (Join-Path $PSScriptRoot 'version-rules.ps1')
if ($Release) {
  # Before the long build: the version must be the next one after what is on GitHub.
  $next = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VideoTrimmer.csproj') -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
  $remoteTags = @(& git ls-remote --tags --refs https://github.com/dgoldwas/VideoTrimmer.git)
  if ($LASTEXITCODE -ne 0) { throw 'The released versions could not be read from GitHub.' }
  Assert-NextVersion $next @($remoteTags | ForEach-Object { ($_ -split 'refs/tags/')[-1] })
}
# build.ps1 publishes and checks the portable copy and the installer payload, stages the shared FFmpeg,
# and names the three folders in its last lines.
$built = @{}
& (Join-Path $PSScriptRoot 'build.ps1') -Zip:$Zip | ForEach-Object {
  Write-Host $_
  if ("$_" -match '^(Portable|Payload|SharedFfmpeg)=(.+)$') { $built[$Matches[1]] = $Matches[2] }
}
if ($LASTEXITCODE -ne 0 -or $built.Count -ne 3) { throw 'Publish failed' }
$version = Get-Content -LiteralPath (Join-Path $built.Payload 'VERSION.txt') -Raw
if ($version -notmatch '^\d{4}\.\d{2}\.\d{2}\.\d+$') { throw "Unexpected version '$version'." }
& $Compiler "/DAppVersion=$version" "/DPayloadRoot=$($built.Payload)" "/DFfmpegRoot=$($built.SharedFfmpeg)" (Join-Path $PSScriptRoot 'installer\VideoTrimmer.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
$setup = Join-Path $PSScriptRoot "artifacts\VideoTrimmer-$version-Setup.exe"
Write-Output "Built $setup (SHA-256 $((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash))."

if ($Install) {
  # Setup elevates through UAC and closes a running VideoTrimmer itself.
  $process = Start-Process -FilePath $setup -ArgumentList '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CLOSEAPPLICATIONS' -Verb RunAs -Wait -PassThru
  if ($process.ExitCode -ne 0) { throw "Setup exited with code $($process.ExitCode)." }
  $installed = Join-Path $env:ProgramFiles 'WarmButter\VideoTrimmer\VideoTrimmer.exe'
  if ((Get-Item -LiteralPath $installed).VersionInfo.ProductVersion -ne $version) { throw "Installed VideoTrimmer.exe does not report version $version." }
  Write-Output "Installed VideoTrimmer $version to $(Split-Path $installed)."
}

if ($Release) {
  $tag = "v$version"
  $notes = "VideoTrimmer $version. Install with the Setup.exe below; installed copies offer this release from Help > Check for updates. Setup installs the Microsoft .NET 8 Desktop Runtime if it is missing and the FFmpeg build shared by Warm Butter apps (Program Files\WarmButter\_Common\FFmpeg)."
  # Tag the commit that was built, not whatever the default branch points at.
  $commit = (& git -C $PSScriptRoot rev-parse HEAD).Trim()
  & gh release create $tag $setup --repo dgoldwas/VideoTrimmer --target $commit --title "VideoTrimmer $version" --notes $notes
  if ($LASTEXITCODE -ne 0) { throw "Creating GitHub release $tag failed." }
  Write-Output "Released $tag."
}

# Keep only the newest installer on disk. The build, and any release, is done by now, so a problem here is only a warning.
try { & (Join-Path $PSScriptRoot 'prune-installers.ps1') -JustBuilt $setup }
catch { Write-Warning "Old installers were not removed: $($_.Exception.Message)" }
