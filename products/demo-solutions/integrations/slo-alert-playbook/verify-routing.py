"""Verify the packaged page and ticket routes on a disposable Alertmanager."""
from datetime import datetime, timedelta, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
from pathlib import Path
from queue import Empty, Queue
import socket
import subprocess
import sys
from tempfile import TemporaryDirectory
from threading import Thread
from time import monotonic, sleep
from urllib.error import URLError
from urllib.request import Request, urlopen

DELIVERIES = Queue()


class Hook(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass

    def do_POST(self):
        size = int(self.headers["Content-Length"])
        if size > 32768:
            self.send_error(413)
            return
        labels = json.loads(self.rfile.read(size))["commonLabels"]
        DELIVERIES.put((self.path, labels["severity"], labels["alertname"]))
        self.send_response(204)
        self.end_headers()


def main():
    service = Path(sys.argv[1]).resolve(strict=True)
    with TemporaryDirectory(prefix="routing-test-") as scratch, ThreadingHTTPServer(("127.0.0.1", 0), Hook) as hooks:
        work = Path(scratch)
        thread = Thread(target=hooks.serve_forever, daemon=True)
        thread.start()
        config = Path(__file__).with_name("alertmanager.yaml.example").read_text()
        for name in ("ticket", "page"):
            secret = work / f"{name}-url"
            secret.write_text(f"http://127.0.0.1:{hooks.server_port}/{name}")
            config = config.replace(f"/run/alertmanager/{name}-webhook-url", str(secret))
        (work / "config.yaml").write_text(config)
        with socket.socket() as reservation:
            reservation.bind(("127.0.0.1", 0))
            port = reservation.getsockname()[1]
        address = f"http://127.0.0.1:{port}"
        with (work / "runtime.log").open("wb") as logs:
            process = subprocess.Popen([str(service), f"--config.file={work}/config.yaml", f"--storage.path={work}/data",
                                        f"--web.listen-address=127.0.0.1:{port}", "--cluster.listen-address="],
                                       stdout=logs, stderr=logs)
            try:
                deadline = monotonic() + 15
                while True:
                    try:
                        with urlopen(f"{address}/-/ready", timeout=2):
                            break
                    except URLError:
                        if process.poll() is not None or monotonic() > deadline:
                            raise RuntimeError((work / "runtime.log").read_text()[-3000:]) from None
                        sleep(0.5)
                now = datetime.now(timezone.utc)
                payload = [{"labels": {"alertname": f"Local{name.title()}", "severity": name, "service": "acceptance"},
                            "startsAt": now.isoformat(), "endsAt": (now + timedelta(minutes=2)).isoformat()}
                           for name in ("page", "ticket")]
                request = Request(f"{address}/api/v2/alerts", data=json.dumps(payload).encode(),
                                  headers={"Content-Type": "application/json"})
                with urlopen(request, timeout=5) as response:
                    if response.status != 200:
                        raise RuntimeError("Alertmanager rejected the synthetic local alerts")
                try:
                    delivered = sorted(DELIVERIES.get(timeout=30) for _ in payload)
                except Empty:
                    raise RuntimeError("Expected webhook delivery did not arrive") from None
                if delivered != [("/page", "page", "LocalPage"), ("/ticket", "ticket", "LocalTicket")]:
                    raise RuntimeError("Alert routing mismatch")
                print(json.dumps({"delivered": delivered}))
            finally:
                process.terminate()
                try:
                    process.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()
                hooks.shutdown()


if __name__ == "__main__":
    main()
