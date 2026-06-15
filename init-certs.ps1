#!/usr/bin/env pwsh
# Generates the local development TLS certificate with mkcert.
# Run once (re-run after a machine CA reset). Certs land in ./local/certificates
# and are auto-discovered by each service's Kestrel + the Nuxt dev server.

$ErrorActionPreference = 'Stop'

if (-not (Get-Command mkcert -ErrorAction SilentlyContinue)) {
    Write-Error "mkcert is not installed. Install it (e.g. 'choco install mkcert') and re-run."
}

$repoRoot = $PSScriptRoot
$certDir = Join-Path $repoRoot 'local/certificates'
New-Item -ItemType Directory -Force -Path $certDir | Out-Null

Write-Host "Installing local mkcert CA (idempotent)…" -ForegroundColor Cyan
mkcert -install

$certFile = Join-Path $certDir 'carshare-dev.pem'
$keyFile = Join-Path $certDir 'carshare-dev-key.pem'

Write-Host "Generating certificate -> $certDir" -ForegroundColor Cyan
mkcert -cert-file $certFile -key-file $keyFile `
    localhost '*.localhost' 127.0.0.1 ::1

Write-Host "Done. Certificate: $certFile" -ForegroundColor Green
