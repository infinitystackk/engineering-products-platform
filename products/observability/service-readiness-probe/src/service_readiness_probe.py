#!/usr/bin/env python3
"""Make a bounded HTTP(S) readiness request without recording response bodies."""
import argparse
import json
import sys
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import Request, urlopen


def safe_target(url):
    parts = urlsplit(url)
    if parts.scheme not in {"http", "https"} or not parts.hostname or parts.username or parts.password:
        raise ValueError("URL must be absolute HTTP(S), include a host and contain no user information")
    host = parts.hostname
    if ":" in host:
        host = f"[{host}]"
    port = f":{parts.port}" if parts.port else ""
    return f"{parts.scheme}://{host}{port}{parts.path or '/'}"


def probe(url, timeout=3.0, attempts=2):
    if not 0.1 <= timeout <= 30:
        raise ValueError("timeout must be between 0.1 and 30 seconds")
    if not 1 <= attempts <= 5:
        raise ValueError("attempts must be between 1 and 5")
    safe = safe_target(url)
    request = Request(url, headers={"User-Agent": "service-readiness-probe/1.0", "Accept": "*/*"}, method="GET")
    last_error, status, elapsed = "request failed", None, 0.0
    for attempt in range(1, attempts + 1):
        started = time.monotonic()
        try:
            with urlopen(request, timeout=timeout) as response:
                status = response.status
                response.read(1)  # Bound data exposure; never retain a response body.
            elapsed = (time.monotonic() - started) * 1000
            if 200 <= status < 400:
                return {"target": safe, "healthy": True, "status": status, "attempts": attempt, "elapsed_ms": round(elapsed, 1), "error": None}
            last_error = f"HTTP status {status}"
        except HTTPError as error:
            status = error.code
            last_error = f"HTTP status {status}"
            elapsed = (time.monotonic() - started) * 1000
        except (URLError, TimeoutError, OSError) as error:
            status = None
            last_error = "network error: " + error.__class__.__name__
            elapsed = (time.monotonic() - started) * 1000
    return {"target": safe, "healthy": False, "status": status, "attempts": attempts, "elapsed_ms": round(elapsed, 1), "error": last_error}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("url")
    parser.add_argument("--timeout", type=float, default=3.0)
    parser.add_argument("--attempts", type=int, default=2)
    args = parser.parse_args(argv)
    try:
        result = probe(args.url, args.timeout, args.attempts)
    except ValueError as exc:
        print(f"probe configuration invalid: {exc}", file=sys.stderr)
        return 2
    print(json.dumps(result, indent=2, sort_keys=True))
    return 0 if result["healthy"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
