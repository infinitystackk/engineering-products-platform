# Product Factory package and ingestion contract

## Scope

This milestone defines package validation only. It does not execute generated code, extract archives, persist artifacts, create releases, publish products, or expose an upload endpoint.

## Deterministic package layout

A generated release is delivered as two sibling files:

```text
<product-slug>/
  <semantic-version>/
    product-manifest.json
    <artifact-file-name>
```

The manifest is a sidecar, not part of the artifact archive. This avoids a self-referential digest: the manifest contains the SHA-256 of the exact archive bytes, while those bytes do not contain the digest-bearing manifest.

The archive contains only product payload files, for example:

```text
README.md
docs/
  architecture.md
  deployment.md
src/
  ...
examples/
  ...
```

The generator must produce stable paths, stable file ordering, normalized timestamps and permissions, and no machine-specific absolute paths. Compression settings and generator version must be recorded by the future build pipeline if byte-for-byte reproducibility is required.

## Ingestion validation

`ProductPackageInspector` is a validation-only component. It:
1. Validates the Product Manifest v1.0 contract.
2. Reads package bytes into a bounded staging buffer.
3. Computes SHA-256 over the exact package bytes and compares it to the manifest.
4. Inspects ZIP or TAR.GZ entries without extracting them.
5. Rejects absolute paths, drive-qualified paths, null bytes, dot segments, symbolic links, hard links and special TAR entries.
6. Enforces package size, archive entry count, per-entry size and total expanded size limits.
7. Returns validation findings and measured metadata; it never writes a ProductRelease.

Default limits:
- Package bytes: 100 MiB
- Archive entries: 1,000
- Expanded bytes: 500 MiB
- Single entry: 100 MiB

These are initial safety defaults, not a promise that every future product will fit. Make limits configurable per trusted deployment configuration before enabling external ingestion.

## Stream and resource behavior

The first implementation uses bounded in-memory staging, capped at 100 MiB by default. Callers must not pass unbounded request bodies. A future upload adapter should enforce request limits before buffering and should move staging to a private temporary-file or object-storage quarantine workflow before accepting larger packages.

No archive entry is extracted to the filesystem. Validation is not malware scanning and does not make executable content safe to run.

## Required future workflow

A future controlled publishing flow must keep these steps separate:
1. Generate package in an isolated Product Factory worker.
2. Validate manifest and package bytes.
3. Quarantine the artifact and record immutable digest metadata.
4. Review or policy-check the artifact.
5. Explicitly publish a ProductRelease.
6. Only then expose authorized download links.

No step in this milestone performs steps 3–6.
