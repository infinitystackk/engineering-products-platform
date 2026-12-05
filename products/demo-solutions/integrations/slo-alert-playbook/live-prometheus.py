"""Exercise the unmodified alert rules on a disposable loopback Prometheus."""
import argparse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
import shutil
from pathlib import Path
import socket
import subprocess
from tempfile import TemporaryDirectory
from threading import Thread
from time import monotonic, sleep
from urllib.error import URLError
from urllib.request import urlopen

RULES = Path(__file__).with_name("prometheus-rules.yaml")


class Metrics(BaseHTTPRequestHandler):
    started = monotonic()

    def log_message(self, *_):
        pass

    def do_GET(self):
        seconds = int(monotonic() - self.started)
        response = (
            "# TYPE http_requests_total counter\n"
            f'http_requests_total{{service="acceptance-high",code="200"}} {seconds * 100}\n'
            f'http_requests_total{{service="acceptance-high",code="500"}} {seconds * 10}\n'
            f'http_requests_total{{service="acceptance-low",code="200"}} {seconds * 5000}\n'
            f'http_requests_total{{service="acceptance-low",code="500"}} {seconds}\n'
        ).encode()
        self.send_response(200)
        self.send_header("Content-Type", "text/plain; version=0.0.4")
        self.end_headers()
        self.wfile.write(response)


def free_port():
    with socket.socket() as reservation:
        reservation.bind(("127.0.0.1", 0))
        return reservation.getsockname()[1]


def verify_grafana(home, work, prometheus_port):
    # Use file provisioning, a private SQLite DB, no telemetry and no external data source.
    directory = work / "grafana"
    dashboard_dir = directory / "dashboards"
    dashboard_dir.mkdir(parents=True)
    dashboard = RULES.with_name("grafana-dashboard.json")
    shutil.copyfile(dashboard, dashboard_dir / dashboard.name)
    provisioning = directory / "provisioning"
    sources = provisioning / "datasources"
    providers = provisioning / "dashboards"
    for path in (sources, providers):
        path.mkdir(parents=True)
    (sources / "prometheus.yaml").write_text(json.dumps({"apiVersion": 1, "datasources": [{
        "name": "Local acceptance", "uid": "service-slo-prometheus", "type": "prometheus",
        "access": "proxy", "url": f"http://127.0.0.1:{prometheus_port}", "isDefault": True,
    }]}))
    (providers / "dashboard.yaml").write_text(json.dumps({"apiVersion": 1, "providers": [{
        "name": "local acceptance", "type": "file", "options": {"path": str(dashboard_dir)},
    }]}))
    for name in ("plugins", "alerting"):
        (provisioning / name).mkdir()
    plugins = directory / "plugins"
    if (home / "plugins").is_dir():
        shutil.copytree(home / "plugins", plugins)
    port = free_port()
    env = dict(os.environ, GF_PATHS_DATA=str(directory / "data"), GF_PATHS_LOGS=str(directory / "logs"),
               GF_PATHS_PLUGINS=str(directory / "plugins"), GF_PATHS_PROVISIONING=str(provisioning),
               GF_SERVER_HTTP_ADDR="127.0.0.1", GF_SERVER_HTTP_PORT=str(port), GF_AUTH_ANONYMOUS_ENABLED="true",
               GF_ANALYTICS_REPORTING_ENABLED="false", GF_ANALYTICS_CHECK_FOR_UPDATES="false",
               GF_ANALYTICS_CHECK_FOR_PLUGIN_UPDATES="false", GF_PLUGINS_PLUGIN_ADMIN_ENABLED="false",
               GF_PLUGINS_PREINSTALL_DISABLED="true")
    log_path = directory / "grafana.log"
    with log_path.open("wb") as logs:
        process = subprocess.Popen([str(home / "bin/grafana"), "server", f"--homepath={home / 'share/grafana' if (home / 'share/grafana/conf').is_dir() else home}"],
                                   env=env, stdout=logs, stderr=logs)
        try:
            base = f"http://127.0.0.1:{port}"
            for _ in range(40):
                if process.poll() is not None:
                    break
                try:
                    with urlopen(base + "/api/dashboards/uid/service-slo-burn", timeout=2) as result:
                        panels = json.load(result)["dashboard"]["panels"]
                    with urlopen(base + "/api/datasources/proxy/uid/service-slo-prometheus"
                                 "/api/v1/query?query=service:slo_error_budget_burn:ratio5m", timeout=2) as result:
                        samples = json.load(result)["data"]["result"]
                except URLError:
                    sleep(1)
                    continue
                if samples:
                    assert panels[0]["datasource"]["uid"] == "service-slo-prometheus"
                    assert {sample["metric"]["service"] for sample in samples} == {"acceptance-high", "acceptance-low"}
                    return "dashboard provisioned; both recorded series returned through its datasource"
                sleep(1)
            raise RuntimeError("Grafana dashboard or metrics unavailable: " + log_path.read_text()[-2000:])
        finally:
            stop(process)


def stop(process):
    if process.poll() is None:
        process.terminate()
        try:
            process.wait(timeout=10)
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prometheus", type=Path)
    parser.add_argument("grafana", nargs="?", type=Path)
    parser.add_argument("--dashboard-only", action="store_true", help="Skip the firing hold after a separate alert test")
    args = parser.parse_args()
    if args.dashboard_only and args.grafana is None:
        parser.error("--dashboard-only requires the Grafana installation")
    prometheus = args.prometheus.resolve(strict=True)
    with TemporaryDirectory(prefix="slo-prometheus-") as work, ThreadingHTTPServer(("127.0.0.1", 0), Metrics) as metrics:
        thread = Thread(target=metrics.serve_forever, daemon=True)
        thread.start()
        port = free_port()
        config = Path(work) / "prometheus.yml"
        config.write_text(json.dumps({
            "global": {"scrape_interval": "1s", "evaluation_interval": "1s"},
            "rule_files": [str(RULES)],
            "scrape_configs": [{"job_name": "acceptance",
                                "static_configs": [{"targets": [f"127.0.0.1:{metrics.server_port}"]}]}],
        }))
        with (Path(work) / "prometheus.log").open("wb") as logs:
            process = subprocess.Popen([str(prometheus), f"--config.file={config}", f"--storage.tsdb.path={work}/data",
                                        f"--web.listen-address=127.0.0.1:{port}"],
                                       stdout=logs, stderr=logs)
            try:
                started = monotonic()
                while monotonic() - started < 150:
                    if process.poll() is not None:
                        raise RuntimeError("Prometheus exited before alert evaluation: " +
                                           (Path(work) / "prometheus.log").read_text()[-3000:])
                    try:
                        with urlopen(f"http://127.0.0.1:{port}/api/v1/alerts", timeout=2) as result:
                            alerts = json.load(result)["data"]["alerts"]
                    except URLError:
                        sleep(1)
                        continue
                    assert all(a["labels"].get("service") != "acceptance-low" for a in alerts), alerts
                    active = [a["state"] for a in alerts if a["labels"].get("service") == "acceptance-high"]
                    if "firing" in active or (args.dashboard_only and active):
                        report = {"highBurn": active[0], "lowBurn": "inactive",
                                  "elapsedSeconds": int(monotonic() - started)}
                        if args.grafana:
                            report["grafana"] = verify_grafana(args.grafana.resolve(strict=True), Path(work), port)
                        print(json.dumps(report))
                        return
                    sleep(2)
                raise RuntimeError("High-burn alert did not reach firing within 150 seconds")
            finally:
                stop(process)
                metrics.shutdown()


if __name__ == "__main__":
    main()
