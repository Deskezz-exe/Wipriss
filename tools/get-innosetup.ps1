<#
.SYNOPSIS
  Gets the Inno Setup compiler (ISCC.exe) into artifacts/.cache and prints its path.

.DESCRIPTION
  Inno Setup only builds the installer; it is not part of Wipriss. The official installer is downloaded once, checked
  by SHA-256 and unpacked in its own portable mode: nothing is registered in Windows.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$cache = Join-Path $root 'artifacts\.cache'

# Inno Setup 6.7.4. Update the version, hash and size together.
$version = '6.7.4'
$sha256 = 'A549929319F9120716677C685535CA4671E4B937B5FDC87E2585F32D8EB30E8C'
$url = "https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-$version.exe"

$folder = Join-Path $cache "innosetup-$version"
$iscc = Join-Path $folder 'ISCC.exe'
if (-not (Test-Path $iscc)) {
    New-Item -ItemType Directory -Force $cache | Out-Null
    $setup = Join-Path $cache "innosetup-$version.exe"
    if (-not (Test-Path $setup) -or (Get-FileHash $setup -Algorithm SHA256).Hash -ne $sha256) {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest -Uri $url -OutFile $setup -UseBasicParsing
    }
    $actual = (Get-FileHash $setup -Algorithm SHA256).Hash
    if ($actual -ne $sha256) {
        Remove-Item $setup -Force
        throw "Inno Setup: SHA-256 is $actual, expected $sha256. The file was deleted."
    }
    $process = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/PORTABLE=1', "/DIR=`"$folder`"" -Wait -PassThru
    if ($process.ExitCode -ne 0 -or -not (Test-Path $iscc)) { throw "Inno Setup was not unpacked (code $($process.ExitCode))." }
    Remove-Item $setup -Force
}
$iscc
