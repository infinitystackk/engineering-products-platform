# Credential Tripwire

Offline, read-only source-tree scanner for likely credential patterns. It emits path, line, pattern class and a redacted value; it never uploads source or prints the matched secret. It is a heuristic and does not replace provider-side secret scanning or a full secret-detection engine.

## Install and run

Requires Python 3.9+. No third-party dependencies or credentials.

```sh
python3 src/credential_tripwire.py ./repository
python3 src/credential_tripwire.py ./repository --json
python3 -m unittest discover -s tests -v
```

Exit codes: 0 complete scan with no matches, 1 likely credential found, 2 invalid path, scan error or any skipped file. Traversal skips VCS/dependency/build directories and symlinks; binary/oversized/unreadable files are counted as skipped and make the scan fail as incomplete. The scan stops after 20,000 files.

## Security and limits

Read-only; no shell execution or network access. Pattern matches can be false positives and many credential formats are not covered. Review findings and rotate exposed credentials. Do not treat a clean scan as proof that a repository contains no secrets.

Problem rationale: OWASP recommends preventing secrets from entering repositories and monitoring for leakage: https://cheatsheetseries.owasp.org/cheatsheets/Secrets_Management_Cheat_Sheet.html
