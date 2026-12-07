#!/usr/bin/env bash
# Build and scan a local preview candidate from the approved Git tree.
set -euo pipefail
umask 077
[[ $# == 2 && $1 =~ ^[a-f0-9]{40}$ && $2 == /* && ! -e $2 && ! -L $2 ]] ||
    { echo 'Usage: build-preview-images.sh APPROVED_COMMIT NEW_ABSOLUTE_EVIDENCE_DIRECTORY' >&2; exit 2; }
commit=$1
evidence=$2
[[ $(git rev-parse HEAD) == "$commit" ]] || { echo 'Checkout differs from the approved commit.'; exit 1; }
command -v docker >/dev/null
command -v trivy >/dev/null
mkdir -m 700 -- "$evidence"
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
git archive "$commit" | tar -xf - -C "$work"
for component in api web; do
    ref="marketplace-preview/$component:$commit"
    if docker image inspect "$ref" >/dev/null 2>&1; then
        echo "Local preview tag already exists for $component. Review its recorded evidence before reusing it." >&2
        exit 1
    fi
    case "$component" in
        api) docker build --platform linux/amd64 --label "org.opencontainers.image.revision=$commit" \
                --tag "$ref" "$work/services/api/EngineeringProducts.Api" ;;
        web) docker build --platform linux/amd64 --label "org.opencontainers.image.revision=$commit" \
                --tag "$ref" --file "$work/apps/web/Dockerfile" "$work" ;;
    esac
    trivy image --image-src docker --scanners vuln --severity HIGH,CRITICAL --exit-code 1 "$ref"
    trivy image --image-src docker --scanners secret --format json --exit-code 1 \
        --output "$evidence/$component.secret-scan.json" "$ref"
    trivy image --image-src docker --format cyclonedx --output "$evidence/$component.cdx.json" "$ref"
    docker image inspect --format '{{.Id}}' "$ref" > "$evidence/$component.image-id"
done
printf '%s\n' "$commit" > "$evidence/approved-source-commit"
echo 'Local preview candidate built and scanned. Registry publication and signing need separate authorization.'
