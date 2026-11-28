"""Bounded, safe ZIP validation shared by the delivery verifier."""

import stat
import re
import zipfile
from pathlib import PurePosixPath
from pathlib import Path


class ArchiveValidationError(ValueError):
    pass


def validate_requirements_file(requirements_path):
    """Reject dependency directives that can escape the offline pinned-wheel policy."""
    path = Path(requirements_path)
    errors = []
    for number, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        if line.startswith(("-", ".", "/", "\\")) or re.search(r"(?i)(?:https?|git\+|ssh://|file:|@)", line):
            errors.append(f"line {number}: index, URL, VCS, local-path and pip directives are not allowed")
        elif not re.match(r"^[A-Za-z0-9][A-Za-z0-9._-]*(?:\[[A-Za-z0-9_,.-]+\])?==[A-Za-z0-9][A-Za-z0-9.!+_-]*$", line):
            errors.append(f"line {number}: dependency must be pinned with an exact == version")
    return errors


def validate_zip(archive_path, slug, *, max_members=5000, max_member_bytes=10 * 1024 * 1024,
                 max_expanded_bytes=100 * 1024 * 1024):
    count = 0
    expanded = 0
    names = set()
    with zipfile.ZipFile(archive_path, "r") as bundle:
        bad = bundle.testzip()
        if bad:
            raise ArchiveValidationError(f"ZIP CRC validation failed for {bad}")
        entries = bundle.infolist()
        if len(entries) > max_members:
            raise ArchiveValidationError(f"ZIP member count exceeds {max_members}")
        for entry in entries:
            name = entry.filename
            path = PurePosixPath(name)
            if (not name or "\\" in name or path.is_absolute() or ".." in path.parts or
                    (path.parts and ":" in path.parts[0]) or not path.parts or path.parts[0] != slug):
                raise ArchiveValidationError(f"unsafe or out-of-root archive member: {name}")
            if name in names:
                raise ArchiveValidationError(f"duplicate archive member: {name}")
            names.add(name)
            if entry.flag_bits & 1:
                raise ArchiveValidationError(f"encrypted archive member is unsupported: {name}")
            mode = (entry.external_attr >> 16) & 0xFFFF
            kind = stat.S_IFMT(mode)
            if kind not in (0, stat.S_IFREG, stat.S_IFDIR):
                raise ArchiveValidationError(f"special or symbolic-link archive member is unsupported: {name}")
            permissions = stat.S_IMODE(mode)
            if permissions & 0o022:
                raise ArchiveValidationError(f"group/world-writable archive member is unsafe: {name}")
            if entry.is_dir():
                continue
            count += 1
            if entry.file_size > max_member_bytes:
                raise ArchiveValidationError(f"archive member exceeds size limit: {name}")
            expanded += entry.file_size
            if expanded > max_expanded_bytes:
                raise ArchiveValidationError("archive expanded size exceeds configured limit")
    if count == 0:
        raise ArchiveValidationError("product archive contains no files")
    return {"memberCount": count, "expandedBytes": expanded, "crcVerified": True}
