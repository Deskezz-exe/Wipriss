<#
.SYNOPSIS
  Builds Wipriss-Setup-<version>.exe (with .NET inside) and SHA256SUMS.txt into artifacts\installer\out.

.DESCRIPTION
  The same script runs on a developer's computer and in GitHub Actions. The version comes from Directory.Build.props.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1
#>
[CmdletBinding()]
param(
    # Another version number, for checks of the update on this computer only.
    [string]$Version,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$work = Join-Path $root 'artifacts\installer'
$app = Join-Path $work 'app'
$out = Join-Path $work 'out'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Bad version: $Version" }

Write-Host "menu   Explorer menu"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-explorer-menu.ps1') | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'build-explorer-menu.ps1 failed' }

Write-Host "build  Wipriss $Version"
foreach ($folder in $app, $out) { if (Test-Path $folder) { Remove-Item $folder -Recurse -Force } }
& dotnet publish (Join-Path $root 'src\Wipriss.App') -c $Configuration -r win-x64 --self-contained true `
    -p:PublishReadyToRun=true "-p:Version=$Version" -o $app -v q -clp:ErrorsOnly
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
foreach ($need in 'Wipriss.exe', 'Wipriss.Updater.exe', 'WiprissExplorerMenu.dll', 'WiprissExplorerMenu.msix', 'coreclr.dll') {
    if (-not (Test-Path (Join-Path $app $need))) { throw "$need is missing" }
}

# Only for debugging .NET itself.
Remove-Item (Join-Path $app '*.pdb'), (Join-Path $app 'createdump.exe'), (Join-Path $app 'mscordaccore*.dll'), (Join-Path $app 'mscordbi.dll'), `
    (Join-Path $app 'Microsoft.DiaSymReader.Native.amd64.dll') -ErrorAction SilentlyContinue

# Licenses: ours, third parties', and .NET's (it ships inside).
$licenses = Join-Path $app 'licenses'
New-Item -ItemType Directory -Force $licenses | Out-Null
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $licenses 'Wipriss-LICENSE.txt')
Copy-Item (Join-Path $root 'THIRD-PARTY-NOTICES.md') $licenses
$framework = (Get-Content (Join-Path $app 'Wipriss.runtimeconfig.json') -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks
$packages = (& dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
foreach ($pack in @{ Id = 'Microsoft.NETCore.App'; Name = 'NET' }, @{ Id = 'Microsoft.WindowsDesktop.App'; Name = 'NET-WindowsDesktop' }) {
    $packVersion = ($framework | Where-Object name -eq $pack.Id).version
    $folder = Join-Path $packages "$($pack.Id.ToLowerInvariant()).runtime.win-x64/$packVersion"
    $texts = @(Get-ChildItem $folder -File | Where-Object Name -match '^(LICENSE|THIRD-PARTY-NOTICES)(\.TXT)?$')
    if (-not ($texts | Where-Object Name -match '^LICENSE')) { throw ".NET license not found in $folder" }
    foreach ($text in $texts) { Copy-Item $text.FullName (Join-Path $licenses "$($pack.Name)-$($text.BaseName).txt") }
}

Write-Host 'pack   installer'
$iscc = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'get-innosetup.ps1') | Select-Object -Last 1
if (-not $iscc -or -not (Test-Path $iscc)) { throw 'Inno Setup not found' }
& $iscc /Qp "/DAppVersion=$Version" "/DSourceDir=$app" "/DOutputDir=$out" (Join-Path $root 'installer\wipriss.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed' }

$setup = Get-Item (Join-Path $out "Wipriss-Setup-$Version.exe")
$hash = (Get-FileHash $setup.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $out 'SHA256SUMS.txt'), "$hash  $($setup.Name)`n")
Write-Host ("done   {0}  {1:N1} MB  {2}" -f $setup.Name, ($setup.Length / 1MB), $hash)
