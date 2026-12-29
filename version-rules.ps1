# The version format shared by the build and release scripts: YYYY.MM.DD.#, the release date, then the release count
# for that day. The count starts at 1 and is never padded: 2026.12.29.1, then .2, ... .10.
# Releases up to 2026.12.28.01 padded the count to two digits; they are still read, as the number they stand for.

# Throws unless $version can be used for a new release.
function Assert-VersionFormat([string]$version) {
  if ($version -cnotmatch '^[0-9]{4}\.(0[1-9]|1[0-2])\.(0[1-9]|[12][0-9]|3[01])\.[1-9][0-9]*\z') {
    throw "The version must be YYYY.MM.DD.#, with the day's release count unpadded and starting at 1 (such as 2026.12.29.1); found '$version'. Set <Version> in VideoTrimmer.csproj."
  }
}

# Throws unless $version can be built. Between releases that is the version already released, which can be a padded one, so
# only a new version has to be in today's format. It must not repeat one of the $tags either: .1 is the same as .01.
function Assert-BuildVersion([string]$version, [string[]]$tags) {
  if ($version -match '^[0-9]{4}\.[0-9]{2}\.[0-9]{2}\.0[1-9]\z' -and [version]$version -le [version]'2026.12.28.1') { return }
  Assert-VersionFormat $version
  foreach ($tag in $tags) {
    if ($tag -match '^v([0-9]{4}\.[0-9]{2}\.[0-9]{2}\.[0-9]+)$' -and $Matches[1] -ne $version -and [version]$Matches[1] -eq [version]$version) {
      throw "Version $version repeats the released $tag. Use the next number for that day."
    }
  }
}

# Throws unless $version is the next one after the released $tags: later than all of them, and counting on from the
# same day's releases, padded or not (.01 is followed by .2).
function Assert-NextVersion([string]$version, [string[]]$tags) {
  Assert-VersionFormat $version
  $new = [version]$version
  $count = 0
  foreach ($tag in $tags) {
    if ($tag -notmatch '^v([0-9]{4})\.([0-9]{2})\.([0-9]{2})(?:\.([0-9]+))?$') { continue }
    $day = [version]"$($Matches[1]).$($Matches[2]).$($Matches[3])"
    $number = if ($Matches[4]) { [int]$Matches[4] } else { 0 }
    $newDay = [version]"$($new.Major).$($new.Minor).$($new.Build)"
    if ($day -gt $newDay) { throw "Version $version is older than the released $tag." }
    if ($day -eq $newDay -and $number -gt $count) { $count = $number }
  }
  if ($new.Revision -ne $count + 1) {
    $date = $version.Substring(0, 10)
    throw "Version $version is out of step: the next release for that day is $date.$($count + 1)."
  }
}
