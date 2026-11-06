# Product Factory

The repository's Product Factory has two cooperating parts:

- Python orchestration (planned): manifest discovery and validation, allowlisted builds, tests, scans, SBOMs, and release reports.
- .NET deterministic package worker (implemented in this milestone): creates reproducible ZIP artifacts and sidecar Product Manifest v1.0 files, then verifies the archive with the API package inspector.

## Build the .NET worker

```bash
dotnet build services/product-factory/EngineeringProducts.ProductFactory.Worker/EngineeringProducts.ProductFactory.Worker.csproj --configuration Release
```

## Run the worker

```bash
dotnet run --project services/product-factory/EngineeringProducts.ProductFactory.Worker -- \
  products/sample-cloud-foundation \
  services/product-factory/EngineeringProducts.ProductFactory.Worker/build-request.example.json \
  artifacts/sample-cloud-foundation/1.0.0
```

The output directory receives:
- `<product-slug>-<version>.zip`
- `product-manifest.json`

The manifest is a sidecar, not included in the archive, so the SHA-256 digest is calculated over the exact archive bytes without self-reference.

## Reproducibility rules

- Source files are sorted by ordinal archive path.
- Archive paths use forward slashes.
- ZIP entry timestamps are fixed at the ZIP epoch.
- File permissions are normalized to regular-file mode 0644.
- Compression uses .NET `CompressionLevel.Optimal`.
- Manifest JSON uses stable record property order and indentation.
- Build output must be outside the source tree.

Byte-for-byte reproducibility is expected for identical source bytes and compatible .NET runtime/compression implementations. Pin the SDK/runtime image before comparing artifacts across environments.

## Input safety and trust boundary

The worker rejects symbolic links, reparse points, device entries, empty source trees, case-insensitive path collisions, unsafe archive paths, and invalid manifest metadata. The package inspector enforces package digest and archive resource limits.

Only trusted, reviewed source trees should be supplied. The worker does not execute templates, shell scripts, source files, or generated code. This is not a sandbox for untrusted generation instructions.

## Current limitations

- ZIP generation only; the inspector separately supports ZIP and TAR.GZ.
- Local build output only; no upload, remote quarantine, artifact persistence, release creation, publication, or customer download.
- This first worker is a deterministic packager, not yet an autonomous template/code generator.
