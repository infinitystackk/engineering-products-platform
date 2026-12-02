"""Verify and back up foundation state using an already authenticated Azure CLI."""
import base64
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


class VerificationError(Exception):
    pass


def az(*args):
    result = subprocess.run(
        ["az", *args, "--only-show-errors", "--output", "json"],
        capture_output=True, text=True, check=True,
    )
    return json.loads(result.stdout or "null")


def snapshot_lease(lease):
    state = lease["state"].lower()
    status = lease["status"].lower()
    if state in {"available", "broken"} and status == "unlocked":
        return state.capitalize()
    safe_state = state if state in {"available", "broken", "breaking", "leased", "expired"} else "unknown"
    safe_status = status if status in {"locked", "unlocked"} else "unknown"
    raise VerificationError(f"State blob lease rejected (state={safe_state}, status={safe_status})")


def observed_version(*versions):
    reported = {version for version in versions if version}
    if len(reported) > 1:
        raise VerificationError("Conflicting blob version IDs during snapshot verification")
    return next(iter(reported), None)


def verify():
    common = ("--account-name", "tfstaterk", "--container-name", "tfstate", "--auth-mode", "login")
    key = "foundation.tfstate"
    blob = (*common, "--name", key)
    principal = "b9452187-592a-4277-ae0f-94bdc82023d9"
    encoded = az("account", "get-access-token", "--query", "accessToken").split(".")[1]
    claims = json.loads(base64.urlsafe_b64decode(encoded + "=" * (-len(encoded) % 4)))
    if claims.get("oid") != principal:
        raise VerificationError("Azure CLI is not authenticated as the expected deployment principal")

    def inspect():
        result = az("storage", "blob", "show", *blob)
        props = result["properties"]
        return props["etag"], snapshot_lease(props["lease"]), result.get("versionId")

    def download(path, etag):
        result = az("storage", "blob", "download", *blob, "--if-match", etag, "--file", str(path))
        return hashlib.sha256(path.read_bytes()).hexdigest(), (result or {}).get("versionId")

    etag, lease, initial_version = inspect()
    os.umask(0o077)
    root = Path.home() / ".epp-foundation-recovery"
    root.mkdir(mode=0o700, exist_ok=True)
    if root.is_symlink() or root.stat().st_uid != os.getuid() or root.stat().st_mode & 0o077:
        raise VerificationError("Backup directory is not restricted to the runner owner")
    folder = Path(tempfile.mkdtemp(prefix="snapshot-", dir=root))
    backup = folder / key
    reference = folder / "comparison"
    try:
        checksum, backup_version = download(backup, etag)
        comparison, comparison_version = download(reference, etag)
        final_etag, final_lease, final_version = inspect()
        if checksum != comparison or (final_etag, final_lease) != (etag, lease):
            raise VerificationError("State changed or verification downloads did not match")
        version = observed_version(initial_version, backup_version, comparison_version, final_version)
        state = json.loads(backup.read_bytes())
        lineage = state["lineage"]
        serial = state["serial"]
        if lineage != "823bcc64-360c-83fd-a5ed-08788892e450" or type(serial) is not int or serial < 4:
            raise VerificationError("State lineage or serial differs unexpectedly from the recovery baseline")
        reference.unlink()
        backup.chmod(0o400)
    except Exception:
        shutil.rmtree(folder)
        raise
    print(json.dumps(dict(lease=lease, etag=etag, version=version, lineage=lineage,
                          serial=serial, sha256=checksum, backup=str(backup),
                          managed_instances=sum(len(r["instances"]) for r in state["resources"]
                                                if r["mode"] == "managed"))))


if __name__ == "__main__":
    try:
        verify()
    except subprocess.CalledProcessError as error:
        print(f"Azure CLI read failed (exit {error.returncode}). Raw diagnostics withheld.")
        raise SystemExit(1) from None
    except VerificationError as error:
        print(str(error))
        raise SystemExit(1) from None
    except (OSError, ValueError, KeyError, TypeError, IndexError):
        print("Snapshot verification failed. Raw diagnostics withheld.")
        raise SystemExit(1) from None
