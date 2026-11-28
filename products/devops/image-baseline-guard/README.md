# Image Baseline Guard

An offline, read-only Dockerfile linter for mutable/unpinned base tags, missing runtime user, explicit root user, remote `ADD`, and curl/wget piped to a shell. It is a small baseline checker, not a complete Dockerfile parser or container security scanner.

## Install and run

Python 3.9+, no third-party packages or Docker daemon required.

```sh
python3 src/image_baseline_guard.py Dockerfile
python3 src/image_baseline_guard.py Dockerfile --json
python3 -m unittest discover -s tests -v
```

Exit codes: 0 clean under these rules, 1 findings, 2 invalid input. A version tag is permitted; pinning by digest provides stronger reproducibility but requires an explicit update policy.

## Rationale and limits

Docker documents that tags are mutable and recommends digest pinning for supply-chain integrity: https://docs.docker.com/build/building/best-practices/#pin-base-image-versions

The checker is heuristic, does not build images, evaluate build contexts, parse every Dockerfile continuation/variable, resolve image digests, or inspect final image contents. Review findings and use a dedicated policy/scanning tool for release gates.
