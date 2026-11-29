# Wipriss: downloads the latest installer from GitHub, checks its SHA-256 and starts it. No admin rights.
#   irm https://raw.githubusercontent.com/Deskezz-exe/Wipriss/main/install.ps1 | iex
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    if (-not [Environment]::Is64BitOperatingSystem) { throw 'Wipriss needs 64-bit Windows 10 or 11.' }

    $release = Invoke-RestMethod 'https://api.github.com/repos/Deskezz-exe/Wipriss/releases/latest' -Headers @{ Accept = 'application/vnd.github+json' }
    if ($release.tag_name -notmatch '^v(\d{1,5}\.\d{1,5}\.\d{1,5})$') { throw 'There is no release on GitHub yet.' }
    $version = $Matches[1]
    $name = "Wipriss-Setup-$version.exe"
    $asset = @($release.assets | Where-Object { $_.name -ceq $name })
    if ($asset.Count -ne 1 -or $asset[0].digest -notmatch '^sha256:([0-9a-f]{64})$') { throw 'The release has no installer or no SHA-256.' }
    $expected = $Matches[1]

    $folder = Join-Path ([IO.Path]::GetTempPath()) ('Wipriss-update-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory $folder | Out-Null
    $file = Join-Path $folder $name
    try {
        Write-Host "Downloading Wipriss $version ($([math]::Round($asset[0].size / 1MB)) MB)..."
        Invoke-WebRequest "https://github.com/Deskezz-exe/Wipriss/releases/download/v$version/$name" -OutFile $file -UseBasicParsing
        if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $expected) { throw 'SHA-256 does not match. The file was deleted and nothing was started.' }
        Write-Host 'The file is checked, opening the installer.'
        # Not -Wait: that would also wait for Wipriss, which the installer starts.
        (Start-Process $file -PassThru).WaitForExit()
    }
    finally { Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue }
}
