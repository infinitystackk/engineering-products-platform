"""Secret and unsafe-default scans over bounded package text files."""

import re
import json
from pathlib import Path

from .common import files_under, read_text, rel, result

TEXT_SUFFIXES = {".py", ".sh", ".ps1", ".cs", ".json", ".yaml", ".yml", ".tf", ".bicep", ".md", ".toml", ".ini", ".cfg", ".env", ".txt", ".xml", ".properties"}
LITERAL_SECRET = re.compile(r"(?i)(?:password|client_secret|secret_access_key|api[_-]?key|access_token)\s*[:=]\s*['\"]([^'\"]{8,})['\"]")
FAKE = re.compile(r"(?i)(?:example|placeholder|changeme|change_me|redacted|not-a-real|fake|sample-fake|\$\{|\$\()")
PRIVATE = re.compile(r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----")


def check_security(roots, context_roots=None, *, exceptions_path=None):
    roots = list(roots)
    context_roots = list(context_roots or roots)
    files = files_under(roots, [lambda p: p.suffix.lower() in TEXT_SUFFIXES or p.name in {"Dockerfile", ".env"}])
    exceptions = {}
    if exceptions_path:
        path = exceptions_path
        if path.is_file():
            try:
                exceptions = json.loads(path.read_text(encoding="utf-8"))
            except (OSError, json.JSONDecodeError) as error:
                exceptions = None
                invalid_exceptions = str(error)
            else:
                invalid_exceptions = None
        else:
            invalid_exceptions = None
    else:
        invalid_exceptions = None
    records = []
    if invalid_exceptions:
        records.append(result("SEC-EXCEPTION-FORMAT", "FAILED", "Security exception file could not be parsed.", severity="high",
                              file=Path(exceptions_path).name, recommendation="Use JSON objects with a rule ID and a technical justification."))
        exceptions = {}
    elif exceptions:
        invalid = (not isinstance(exceptions, dict) or any(not isinstance(key, str) or not isinstance(value, dict) or
                   not isinstance(value.get("justification"), str) or not value["justification"].strip() or
                   value.get("severity", "warning") not in {"info", "low", "medium", "high", "warning"}
                   for key, value in exceptions.items()))
        records.append(result("SEC-EXCEPTION-FORMAT", "FAILED" if invalid else "PASSED",
                              "Security exception entries require an allowed severity and non-empty technical justification.",
                              severity="high" if invalid else "info", file=Path(exceptions_path).name,
                              recommendation="Correct invalid exception entries; exceptions remain visible as warnings." if invalid else None))
        if invalid:
            exceptions = {}
    for path in files:
        ref = rel(path, context_roots)
        try:
            content = read_text(path)
        except ValueError as error:
            records.append(result("SEC-FILE-SIZE", "WARNING", str(error), severity="medium", file=ref,
                                  recommendation="Review large or generated files separately."))
            continue
        suspicious = bool(PRIVATE.search(content)) or bool(re.search(r"\bAKIA[0-9A-Z]{16}\b", content))
        assignments = [match for match in LITERAL_SECRET.finditer(content) if not FAKE.search(match.group(1))]
        if suspicious or assignments:
            rule = "SEC-EMBEDDED-KEY-MATERIAL" if suspicious else "SEC-PLAINTEXT-CREDENTIAL"
            exception = exceptions.get(rule) if isinstance(exceptions, dict) else None
            justified = isinstance(exception, dict) and bool(exception.get("justification", "").strip())
            records.append(result(rule, "WARNING" if justified else "FAILED",
                                  "Finding has a documented exception." if justified else "Credential or private-key pattern detected; content is intentionally not echoed.",
                                  severity=exception.get("severity", "warning") if justified else "critical", file=ref,
                                  recommendation=exception.get("justification") if justified else "Remove and rotate exposed credential material; use a secret manager or workload identity.",
                                  verification="documented-exception" if justified else "static-pattern-scan"))
        if path.name.lower() == "dockerfile":
            if re.search(r"(?m)^\s*USER\s+root\s*$", content, re.I) or re.search(r"(?m)^\s*FROM\s+[^\s:]+:latest\b", content, re.I):
                records.append(result("SEC-CONTAINER-BASELINE", "WARNING", "Container definition uses root explicitly or a mutable latest tag.", severity="medium", file=ref,
                                      recommendation="Use a non-root runtime user and pin the base image to an immutable digest."))
        if path.stat().st_mode & 0o002:
            records.append(result("SEC-WORLD-WRITABLE-SOURCE", "FAILED", "Source file is world-writable.", severity="high", file=ref,
                                  recommendation="Remove world-write permission and verify the package file mode."))
        in_test_fixture = any(part.lower() in {"tests", "examples", "docs"} for part in path.parts)
        if not in_test_fixture and re.search(r"(?i)\b(?:eval\s*\(|shell\s*=\s*true|curl\b[^\n|]*\|\s*(?:sh|bash)|wget\b[^\n|]*\|\s*(?:sh|bash))", content):
            records.append(result("SEC-DYNAMIC-SHELL", "WARNING", "Dynamic shell or shell-pipe execution pattern detected; review input provenance.", severity="high", file=ref,
                                  recommendation="Avoid shell evaluation of dynamic input; validate arguments and pin downloaded scripts."))
    if not any(record["ruleId"].startswith("SEC-") and record["status"] == "FAILED" for record in records):
        records.append(result("SEC-SECRET-SCAN", "PASSED", "Bounded text-file scan found no non-placeholder credential pattern.", evidence={"filesScanned": len(files)}))
    if not any(path.name in {"SECURITY.md", "security.md"} for path in files):
        records.append(result("SEC-DOCUMENTATION", "WARNING", "No SECURITY.md file was found in the scanned package.", severity="low",
                              recommendation="Document trust boundaries, credential handling and reporting contacts."))
    dependencies = [path for path in files if path.name in {"requirements.txt", "pyproject.toml", "package.json", "package-lock.json", "poetry.lock", "Pipfile.lock"}]
    if not dependencies:
        records.append(result("SEC-DEPENDENCY-MANIFEST", "NOT_APPLICABLE", "No third-party dependency manifest or lockfile was found.",
                              reason="This package declares no third-party runtime dependencies."))
    for path in dependencies:
        if path.name == "requirements.txt":
            lines = [line.strip() for line in read_text(path).splitlines() if line.strip() and not line.lstrip().startswith("#")]
            unpinned = [line for line in lines if not re.match(r"^[A-Za-z0-9_.-]+(?:\[[A-Za-z0-9_,.-]+\])?==[^\s;]+(?:\s*;.*)?$", line)]
            records.append(result("SEC-PYTHON-DEPENDENCY-PINNING", "WARNING" if unpinned else "PASSED",
                                  f"Unpinned or non-PEP-440 requirement entries: {len(unpinned)}." if unpinned else "All direct Python dependencies are exact-version pinned.",
                                  severity="medium" if unpinned else "info", file=rel(path, context_roots),
                                  recommendation="Pin direct dependencies and use hashes from a controlled lock process." if unpinned else None,
                                  evidence=unpinned or lines))
    return records
