"""Static observability asset validation; never equates assets with live telemetry."""

import json
import re
from pathlib import Path

from .common import files_under, read_text, rel, result


def _is_observability_asset(path):
    parts = {part.lower() for part in path.parts}
    name = path.name.lower()
    return path.suffix.lower() in {".json", ".yaml", ".yml"} and (
        "monitoring" in parts or "observability" in parts or "grafana" in parts or "prometheus" in parts or
        "alertmanager" in name or "prometheus" in name or "dashboard" in name or "alert-rules" in name)


def check_observability(roots, context_roots=None, *, monitoring_required=False, implemented_metrics=()):
    roots = list(roots)
    context_roots = list(context_roots or roots)
    def scoped_asset(path):
        if path.suffix.lower() not in {".json", ".yaml", ".yml"}:
            return False
        for root in roots:
            try:
                relative = path.relative_to(root).parts
            except ValueError:
                continue
            if _is_observability_asset(Path(*relative)):
                return True
        return False
    files = files_under(roots, [scoped_asset])
    if not files:
        return [result("OBS-APPLICABILITY", "NOT_IMPLEMENTED" if monitoring_required else "NOT_APPLICABLE",
                       "No Prometheus/Grafana/alert/OpenTelemetry configuration is present.",
                       reason=None if monitoring_required else "This package is not a continuously operated service and declares no monitoring requirement.",
                       recommendation="Add actual instrumentation and matching monitoring assets." if monitoring_required else None)]
    records = []
    metrics = set(implemented_metrics)
    contents = {}
    for path in files:
        text = read_text(path)
        contents[path] = text
        ref = rel(path, context_roots)
        if path.suffix.lower() == ".json":
            try:
                parsed = json.loads(text)
                records.append(result("OBS-JSON-VALID", "PASSED", "JSON monitoring asset parsed successfully.", file=ref))
            except json.JSONDecodeError as error:
                parsed = None
                records.append(result("OBS-JSON-VALID", "FAILED", f"Invalid JSON at line {error.lineno}: {error.msg}.", severity="high", file=ref,
                                      recommendation="Correct the JSON and validate dashboard/plugin schema."))
            if isinstance(parsed, dict) and isinstance(parsed.get("panels"), list):
                queries = []
                for panel in parsed["panels"]:
                    for target in panel.get("targets", []) if isinstance(panel, dict) else []:
                        expr = target.get("expr") or target.get("target")
                        if isinstance(expr, str): queries.extend(re.findall(r"\b[a-zA-Z_:][a-zA-Z0-9_:]*\b", expr))
                dashboard_metrics = {q for q in queries if q not in {"sum", "rate", "increase", "avg", "max", "min", "by", "without", "irate", "histogram_quantile", "on", "group_left", "group_right"}}
                missing = sorted(dashboard_metrics - metrics) if metrics else sorted(dashboard_metrics)
                records.append(result("OBS-DASHBOARD-METRIC-CONSISTENCY", "NOT_VERIFIED" if not metrics else "FAILED" if missing else "PASSED",
                                      "No implemented metric inventory was supplied for dashboard comparison." if not metrics else
                                      f"Dashboard queries reference metrics not found in declared/instrumented metrics: {missing}." if missing else
                                      "Dashboard query metrics match the declared/instrumented metric inventory.",
                                      severity="warning" if not metrics else "high" if missing else "info", file=ref,
                                      verification="metric-name-static-check" if metrics else "instrumentation-evidence-required",
                                      recommendation="Declare/export the queried metrics and verify them against a running endpoint." if missing or not metrics else None))
        elif path.suffix.lower() in {".yaml", ".yml"}:
            records.append(result("OBS-YAML-ASSET", "NOT_VERIFIED", "Observability YAML was located but no Prometheus/Alertmanager schema validator is installed.",
                                  severity="warning", file=ref, verification="external-tool-required",
                                  recommendation="Validate with promtool and exercise the configuration against a test endpoint."))
    records.append(result("OBS-LIVE-INTEGRATION", "NOT_VERIFIED", "Static assets do not prove instrumentation, scrape success, alert delivery, or dashboard data.",
                          verification="runtime-integration-required"))
    return records
