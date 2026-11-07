# Product Factory package and ingestion contract

## Scope

The API supports an initial authenticated product lifecycle: vendors create owned drafts, upload versioned ZIPs into private quarantine, and the API validates the manifest, checksum, archive paths and resource bounds without extracting or executing content. A separate `product-publisher` role can promote a validated release and create/update the public catalogue listing. This does not constitute malware scanning or production readiness.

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

HTTP uploads are limited to 100 MiB by default and are stored under generated release identifiers in a private filesystem quarantine directory. The API reopens the staged artifact for inspection and repeats inspection immediately before publication. The local adapter promotes validated releases to a separate private directory; both directories must be backed by persistent storage. Production should replace this adapter with private write-once object storage and add malware, secrets, license, SBOM, and provenance checks before approval.

No archive entry is extracted to the filesystem. Validation is not malware scanning and does not make executable content safe to run.

## Required future workflow

The controlled publishing flow keeps these steps separate:
1. Generate a package in a trusted Product Factory workflow (vendor-uploaded code is not executed).
2. Authenticate the vendor and verify ownership of the draft product.
3. Store the ZIP in private quarantine and validate the manifest, digest and archive structure.
4. Persist the version and validation evidence; rejected and validated versions cannot be overwritten.
5. Require a separate publisher role to revalidate and promote a validated artifact.
6. Publish the release metadata to the catalogue. Artifact bytes remain private; authorized download links are not implemented.

OIDC issuer and audience are supplied by `Authentication__Authority` and `Authentication__Audience`. The local test host uses a test-only authentication scheme that is not registered in production.
