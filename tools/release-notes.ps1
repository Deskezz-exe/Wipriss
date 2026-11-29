<#
.SYNOPSIS
  Takes the notes of one version from CHANGELOG.md. Fails when the tag, Directory.Build.props and the changelog disagree.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][string]$Output
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if ($Tag -notmatch '^v(\d+\.\d+\.\d+)$') { throw "Bad tag: $Tag" }
$version = $Matches[1]

$props = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if ($props -ne $version) { throw "The tag says $version, Directory.Build.props says $props." }

$lines = [IO.File]::ReadAllLines((Join-Path $root 'CHANGELOG.md'))
$notes = New-Object System.Collections.Generic.List[string]
$inside = $false
foreach ($line in $lines) {
    if ($line -match '^## ') { $inside = $line -match ('^## ' + [regex]::Escape($version) + '\b'); continue }
    if ($inside) { $notes.Add($line) }
}
$text = ($notes -join "`n").Trim()
if (-not $text) { throw "CHANGELOG.md has nothing about $version." }

# The update window in Wipriss shows the lines above the rule. English on purpose: the file stays plain ASCII.
$text += @"


---

Download **Wipriss-Setup-$version.exe** and run it. No admin rights needed, .NET is inside.
Windows may warn about an unknown publisher: press **More info**, then **Run anyway**.

The file was built by GitHub Actions from this tag. To check it: compare its SHA-256 with ``SHA256SUMS.txt``, or run
``gh attestation verify Wipriss-Setup-$version.exe --repo Deskezz-exe/Wipriss``.
"@
[IO.File]::WriteAllText((Join-Path (Get-Location) $Output), $text.Replace("`r`n", "`n") + "`n", (New-Object Text.UTF8Encoding $false))
Write-Host "notes for $version -> $Output"
