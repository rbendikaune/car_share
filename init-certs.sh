#!/usr/bin/env bash
# Generates the local development TLS certificate with mkcert.
# Run once (re-run after a machine CA reset). Certs land in ./local/certificates
# and are auto-discovered by each service's Kestrel + the Nuxt dev server.
set -euo pipefail

if ! command -v mkcert >/dev/null 2>&1; then
  echo "mkcert is not installed. Install it (e.g. 'brew install mkcert' / 'choco install mkcert') and re-run." >&2
  exit 1
fi

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CERT_DIR="$REPO_ROOT/local/certificates"
mkdir -p "$CERT_DIR"

echo "Installing local mkcert CA (idempotent)…"
mkcert -install

echo "Generating certificate -> $CERT_DIR"
mkcert -cert-file "$CERT_DIR/carshare-dev.pem" -key-file "$CERT_DIR/carshare-dev-key.pem" \
  localhost '*.localhost' 127.0.0.1 ::1

echo "Done. Certificate: $CERT_DIR/carshare-dev.pem"
