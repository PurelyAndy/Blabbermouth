$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$publish = Join-Path $root 'Blabbermouth/bin/Release/net11.0/win-x64/publish'
$payload = Join-Path $root 'WindowsInstaller/Payload.zip'

if (-not (Test-Path $publish)) {
    throw "Missing win-x64 publish output: $publish"
}

if (Test-Path $payload) {
    Remove-Item $payload -Force
}

Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $payload -CompressionLevel Optimal
Write-Host "Created $payload"

