# Security

The analyzer is offline and read-only. It does not load code from input, execute commands, make network calls, inspect environment secrets, or perform remediation. It limits input size and row count and rejects symlink inputs, malformed timestamps, non-finite values, and overwrite of existing output files. The package workflow creates an SPDX 2.3 source-file inventory with per-file and archive SHA-256 values; it does not claim to inventory the host OS or Python runtime.

Input labels and report content may still contain sensitive operational details. Restrict file permissions, minimize exported fields, and use approved storage/retention controls. Do not place credentials or customer payloads in labels. Treat CSV and JSON as untrusted data when sharing or rendering reports.

The algorithm is statistical triage, not security detection, causal inference, SLO evaluation, or a substitute for production observability. It has no cloud identity or security integration. Package verification records archive validation, SHA-256, and an SPDX file inventory. No dedicated malware scanner is configured; do not approve or publish artifacts based on these supply-chain records alone.
