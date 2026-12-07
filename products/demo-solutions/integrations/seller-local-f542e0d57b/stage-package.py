"""Validate a private immutable ZIP copy and stage its contents without publishing."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import sys
from tempfile import TemporaryDirectory
from zipfile import BadZipFile, ZipFile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from operate import MAX, read_json, require, seller  # noqa: E402


def stage(config, target):
    original = Path(config["archive"])
    require(original.is_file() and not original.is_symlink(), "Expected an ordinary ZIP")
    require(target.parent.is_dir() and target.parent.stat().st_mode & 0o077 == 0,
            "Staging parent must be access restricted")
    require("expectedMembers" in config, "A reviewed member manifest is required for staging")
    with TemporaryDirectory(prefix=".stage-", dir=target.parent) as scratch:
        copied = Path(scratch) / "subject.zip"
        with original.open("rb") as source:
            payload = source.read(MAX + 1)
        require(len(payload) <= MAX, "Archive exceeds scan limit")
        copied.write_bytes(payload)
        report = seller(config | {"archive": str(copied)})
        require(report["passed"], "Archive was not cleared for staging")
        target.mkdir(mode=0o700)
        try:
            contents = target / "contents"
            with ZipFile(copied) as archive:
                for entry in archive.infolist():
                    data = archive.read(entry)
                    relative = Path(entry.filename)
                    expected = report["memberSha256"][relative.as_posix()]
                    require(hashlib.sha256(data).hexdigest() == expected, "Staged bytes differ from verified member")
                    destination = contents / relative
                    destination.parent.mkdir(parents=True, exist_ok=True)
                    with destination.open("xb") as output:
                        output.write(data)
            (target / "READY.json").write_text(json.dumps(report, sort_keys=True))
        except BaseException:
            shutil.rmtree(target)
            raise
    return {"staged": True, "sha256": report["sha256"], "members": len(report["memberSha256"])}


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("config", type=Path)
    cli.add_argument("destination", type=Path)
    args = cli.parse_args()
    os.umask(0o077)
    try:
        print(json.dumps(stage(read_json(args.config), args.destination)))
        return 0
    except (ValueError, TypeError, KeyError, OSError, BadZipFile):
        print(json.dumps({"staged": False, "decision": "hold"}))
        return 1


if __name__ == "__main__":
    sys.exit(main())
