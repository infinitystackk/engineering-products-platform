"""Validate and execute a trusted, local acceptance zipapp."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
from zipfile import ZipFile

stage, path = sys.argv[1:]
artifact = Path(path).resolve(strict=True)
checksum = "sha256:" + hashlib.sha256(artifact.read_bytes()).hexdigest()
if stage in {"test", "scan"}:
    with ZipFile(artifact) as archive:
        assert archive.testzip() is None and archive.namelist() == ["__main__.py"]
        source = archive.read("__main__.py")
        if stage == "test":
            compile(source, "__main__.py", "exec")
        else:
            # This narrowly scoped source policy is not a malware scan.
            assert source == b'print("healthy")\n'
else:
    assert stage in {"smoke", "deploymentStatus"}
    execution = subprocess.run([sys.executable, "-I", str(artifact)], capture_output=True,
                               text=True, check=True, timeout=10)
    assert execution.stdout.strip() == "healthy"
print(json.dumps({"digest": checksum, "passed": True, "check": stage, "scope": "local zipapp"}))
