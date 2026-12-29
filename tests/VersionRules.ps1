# Checks version-rules.ps1. Run: powershell -NoProfile -File tests\VersionRules.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\version-rules.ps1')
$script:failed = 0
function Expect([bool]$accepted, [string]$name, [scriptblock]$check) {
  $why = ''
  try { & $check; $ok = $true } catch { $ok = $false; $why = "$_" }
  if ($ok -ne $accepted) { $script:failed++; Write-Output "FAIL $name $why" }
}
foreach ($good in '2026.12.29.1', '2026.12.29.9', '2026.12.29.10', '2027.01.02.100') {
  Expect $true "accepts $good" { Assert-VersionFormat $good }
}
foreach ($bad in '2026.12.29.01', '2026.12.29.010', '2026.12.29.0', '2026.12.29', '2026.12.29.', '2026.1.2.1', '2026.13.01.1', '2026.12.32.1', 'v2026.12.29.1', "2026.12.29.1`n", '') {
  Expect $false "refuses '$bad'" { Assert-VersionFormat $bad }
}
$tags = 'v2026.12.02.02', 'v2026.12.28.01', 'nightly'
foreach ($released in '2026.12.28.01', '2026.12.02.02') { Expect $true "builds the released $released" { Assert-BuildVersion $released $tags } }
Expect $true 'builds the released .1' { Assert-BuildVersion '2026.12.29.1' @('v2026.12.29.1') }
Expect $true 'builds a new .2' { Assert-BuildVersion '2026.12.28.2' $tags }
Expect $true 'builds without tags' { Assert-BuildVersion '2026.12.28.01' @() }
foreach ($bad in '2026.12.29.01', '2026.12.28.02', '2026.12.29', '2026.12.28.1', '2026.12.29.0') { Expect $false "does not build a new $bad" { Assert-BuildVersion $bad $tags } }
Expect $true 'a new day starts at .1' { Assert-NextVersion '2026.12.29.1' $tags }
Expect $false 'a new day cannot start at .2' { Assert-NextVersion '2026.12.29.2' $tags }
Expect $true '.01 is followed by .2' { Assert-NextVersion '2026.12.28.2' $tags }
Expect $false '.1 repeats .01' { Assert-NextVersion '2026.12.28.1' $tags }
Expect $false '.3 skips .2' { Assert-NextVersion '2026.12.28.3' $tags }
Expect $true '.10 follows .9' { Assert-NextVersion '2026.12.29.10' @('v2026.12.29.10x', 'v2026.12.29.9', 'v2026.12.29.2') }
Expect $true '.11 follows .10' { Assert-NextVersion '2026.12.29.11' @('v2026.12.29.10', 'v2026.12.29.9') }
Expect $false 'an earlier day' { Assert-NextVersion '2026.12.27.1' $tags }
Expect $true 'a release without a count is the day''s zeroth' { Assert-NextVersion '2026.12.28.1' @('v2026.12.28') }
Expect $true 'the first release ever' { Assert-NextVersion '2026.12.29.1' @() }
if ($script:failed) { Write-Output "$script:failed failed"; exit 1 }
Write-Output 'ok'
