#!/usr/bin/env bash
set -euo pipefail

[[ "$#" == 2 ]] || exit 2
certificate="$(cat)"

if ! printf '%s\n' "$certificate" | openssl x509 -noout -checkend 86400 >/dev/null 2>&1; then
  echo 'The namespace TLS secret must contain a certificate valid for at least 24 more hours.' >&2
  exit 1
fi
if ! printf '%s\n' "$certificate" | openssl x509 -noout -ext subjectAltName |
  grep -F 'DNS:' >/dev/null; then
  echo 'The namespace TLS certificate must contain a DNS subject alternative name.' >&2
  exit 1
fi

# OpenSSL can exit after reporting expiration when -checkend and -checkhost share an invocation.
for host in "$@"; do
  if ! printf '%s\n' "$certificate" | openssl x509 -noout -checkhost "$host" |
    grep -F 'does match certificate' >/dev/null; then
    echo 'The namespace TLS certificate must cover both approved marketplace hostnames.' >&2
    exit 1
  fi
done
