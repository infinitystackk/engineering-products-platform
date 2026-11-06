# Product Guides

Every distributable product must have a versioned `product.yaml` manifest validated against a versioned JSON Schema.

A releasable product package must include, as appropriate:
- Source and configuration.
- Setup and usage documentation.
- Tests and examples.
- Explicit license and third-party notices.
- Supported toolchain and compatibility information.
- Packaging metadata and release notes.

The Product Factory must build the archive, extract it into a clean temporary directory, run package-level smoke tests, and emit a SHA-256 checksum and release evidence. A source workspace passing tests is not sufficient proof that the ZIP is usable.
