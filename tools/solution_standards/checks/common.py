"""Shared result and file-discovery helpers for standards checks."""

from pathlib import Path

STATUSES = {"APPLICABLE", "NOT_APPLICABLE", "NOT_IMPLEMENTED", "NOT_VERIFIED", "NOT_SCANNED", "PASSED", "FAILED", "WARNING"}


def result(rule_id, status, explanation, *, severity="info", file=None, recommendation=None,
           verification="static", reason=None, evidence=None):
    if status not in STATUSES:
        raise ValueError(f"unsupported standards status: {status}")
    return {
        "ruleId": rule_id,
        "severity": severity,
        "status": status,
        "file": file,
        "explanation": explanation,
        "recommendation": recommendation,
        "verification": verification,
        "notApplicableReason": reason,
        "evidence": evidence,
    }


def files_under(roots, predicates):
    found = {}
    for root in roots:
        root = Path(root)
        if root.is_file():
            paths = [root]
        elif root.is_dir():
            paths = root.rglob("*")
        else:
            continue
        for path in paths:
            if path.is_file() and not path.is_symlink() and any(predicate(path) for predicate in predicates):
                try:
                    found[path.resolve()] = path
                except OSError:
                    continue
    return sorted(found.values(), key=lambda item: str(item))


def rel(path, roots):
    path = Path(path).resolve()
    for index, root in enumerate(roots):
        try:
            relative = path.relative_to(Path(root).resolve()).as_posix()
            return relative if index == 0 else f"repository/{relative}"
        except ValueError:
            continue
    return path.name


def read_text(path, limit=2_000_000):
    path = Path(path)
    if path.stat().st_size > limit:
        raise ValueError(f"file exceeds {limit} byte standards scan limit")
    return path.read_text(encoding="utf-8", errors="replace")
