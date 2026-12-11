# Deployment Guides

Deployment automation is not yet configured. Production deployment is explicitly approval-gated.

Future deployment documentation must cover environment separation, secret management, immutable artifacts, database migration strategy, health checks, rollback, backups, observability, and incident response.

## Private ClamAV scanning for seller uploads

The marketplace chart runs a private ClamAV daemon in the same namespace as the API. Its default `digests.clamav` pins the official ClamAV 1.5.5 multi-platform image index to `sha256:486d0e5f2f54efe773304043ea26b74b1e4d64d7d22c54b32e596ad3634c58fd`; the chart rejects a mutable tag. The upstream [Docker Hub manifest](https://hub.docker.com/layers/clamav/clamav/1.5.5-debian13-slim/images/sha256-423e7bbcd1390bc67ce4bc4d6a636cab09882af5f92c24b95d4ff2a71f1a257d) reports the linux/amd64 child manifest and this index digest. The ClamAV Service is `ClusterIP` only, and its NetworkPolicy accepts TCP 3310 only from this release's API pods. Do not add a public Service, ingress, or cross-namespace caller. ClamAV database updates are managed by the official container's `freshclam` process. The pod requests 4 GiB of memory because signature loading is memory intensive.

On API startup the scanner host is configured by the chart as `<release>-clamav.<namespace>.svc:3310`. The upload flow validates the ZIP first, streams the exact bytes to ClamAV before writing anything to private artifact storage, and rejects infected packages with 422. Missing scanner configuration, unreachable ClamAV, malformed responses, unsupported version output, stale/future signature database, or a digest mismatch fail closed with 503. The scanner retries transient and invalid scan responses once. Evidence recorded with the draft release contains ClamAV engine version, signature database timestamp, scan timestamp, and matching SHA-256 values before and after scanning; review and publication continue to enforce fresh hash-bound evidence. The candidate blob is therefore written only after a clean scan.

The chart configures `StreamMaxLength=100M`, matching the API's 100 MiB package limit. ClamD's TCP protocol is not encrypted or authenticated, so network restrictions are mandatory. The included NetworkPolicy requires a CNI that enforces Kubernetes NetworkPolicy; verify enforcement on the target cluster before rollout. ClamAV is one replica to bound memory; if it is unavailable or its database is older than seven days, uploads fail closed. Monitor ClamAV pod readiness, memory, restart count, signature update logs, upload 503 rate, and ClamAV detections. Image digest approval, cluster CNI/network-policy enforcement, image mirror access, and adequate node memory remain deployment prerequisites. No infrastructure was provisioned by this change.

The local validation suite exercises the ClamD protocol client against a loopback fake daemon with harmless bytes. It does not establish production signature quality or replace a controlled infrastructure rollout and a harmless EICAR validation performed inside the approved deployment environment.

No paid cloud resources or public endpoints should be provisioned as part of local development.
