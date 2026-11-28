#!/usr/bin/env python3
"""Explainable offline anomaly detection and incident correlation for exported metrics."""

import argparse
import csv
import json
import math
import statistics
import sys
from collections import defaultdict
from datetime import datetime, timezone
from pathlib import Path

MAX_INPUT_BYTES = 50 * 1024 * 1024
MAX_ROWS = 100_000
REQUIRED = {"timestamp", "service", "metric", "value"}


def parse_timestamp(value):
    normalized = value.strip().replace("Z", "+00:00")
    parsed = datetime.fromisoformat(normalized)
    if parsed.tzinfo is None:
        raise ValueError("timestamps must include a timezone")
    return parsed.astimezone(timezone.utc)


def load_observations(path):
    source = Path(path)
    if source.is_symlink() or not source.is_file():
        raise ValueError("input must be a regular, non-symlink file")
    if source.stat().st_size > MAX_INPUT_BYTES:
        raise ValueError("input exceeds the 50 MiB limit")
    observations = []
    with source.open("r", encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        fields = set(reader.fieldnames or [])
        missing = REQUIRED - fields
        if missing:
            raise ValueError("missing required CSV columns: " + ", ".join(sorted(missing)))
        for line_number, row in enumerate(reader, 2):
            if len(observations) >= MAX_ROWS:
                raise ValueError(f"input exceeds the {MAX_ROWS} row limit")
            try:
                service = row["service"].strip()
                metric = row["metric"].strip()
                value = float(row["value"])
                timestamp = parse_timestamp(row["timestamp"])
                if not service or not metric or not math.isfinite(value):
                    raise ValueError("service/metric must be non-empty and value finite")
            except (AttributeError, TypeError, ValueError) as error:
                raise ValueError(f"invalid row {line_number}: {error}") from error
            observations.append({
                "timestamp": timestamp,
                "service": service,
                "metric": metric,
                "value": value,
                "unit": (row.get("unit") or "").strip(),
                "host": (row.get("host") or "").strip(),
            })
    if not observations:
        raise ValueError("input contains no observations")
    return observations


def detect_anomalies(observations, threshold=3.5):
    """Score each series against its own median and median absolute deviation."""
    series = defaultdict(list)
    for item in observations:
        series[(item["service"], item["metric"])].append(item)
    anomalies = []
    for (service, metric), points in sorted(series.items()):
        if len(points) < 4:
            continue
        values = [point["value"] for point in points]
        median = statistics.median(values)
        mad = statistics.median(abs(value - median) for value in values)
        if mad == 0:
            # Zero-MAD series are flat or mostly flat. Any non-baseline value is
            # exposed with an infinite score instead of silently suppressing it.
            scored = [(point, math.inf) for point in points if point["value"] != median]
        else:
            scored = [(point, 0.67448975 * abs(point["value"] - median) / mad)
                      for point in points]
        for point, score in scored:
            if score >= threshold:
                anomalies.append({
                    **point,
                    "baselineMedian": median,
                    "baselineMad": mad,
                    "modifiedZScore": None if math.isinf(score) else score,
                    "reason": ("value differs from a flat median baseline" if math.isinf(score)
                               else f"modified Z-score {score:.2f} meets threshold {threshold:.2f}"),
                })
    return sorted(anomalies, key=lambda item: (item["timestamp"], item["service"], item["metric"]))


def correlate_incidents(anomalies, window_minutes=5):
    """Group temporally adjacent anomalies; groups do not assert causality."""
    window_seconds = window_minutes * 60
    incidents = []
    for anomaly in anomalies:
        if not incidents or (anomaly["timestamp"] - incidents[-1]["lastTimestamp"]).total_seconds() > window_seconds:
            incidents.append({"firstTimestamp": anomaly["timestamp"], "lastTimestamp": anomaly["timestamp"], "anomalies": []})
        incidents[-1]["lastTimestamp"] = anomaly["timestamp"]
        incidents[-1]["anomalies"].append(anomaly)
    for index, incident in enumerate(incidents, 1):
        by_service = defaultdict(list)
        for item in incident["anomalies"]:
            by_service[item["service"]].append(item)
        ranked = sorted(by_service.items(), key=lambda pair: (
            min(item["timestamp"] for item in pair[1]), -len(pair[1]), pair[0]))
        candidates = []
        for service, items in ranked:
            earliest = min(item["timestamp"] for item in items)
            candidates.append({
                "service": service,
                "confidence": "low",
                "evidence": [f"{len(items)} anomalous metric observation(s)",
                             "first observed at " + earliest.isoformat()],
                "explanation": "Ranked by earliest observed anomaly, then anomaly count. Temporal order is a lead for human investigation, not proof of root cause.",
            })
        incidents[index - 1] = {
            "id": f"incident-{index:04d}",
            "firstTimestamp": incident["firstTimestamp"].isoformat(),
            "lastTimestamp": incident["lastTimestamp"].isoformat(),
            "anomalyCount": len(incident["anomalies"]),
            "services": sorted(by_service),
            "anomalies": [{**item, "timestamp": item["timestamp"].isoformat()}
                          for item in incident["anomalies"]],
            "rootCauseCandidates": candidates,
            "remediation": {"status": "not-executed", "reason": "This analyzer has no remediation adapter or execution permission."},
        }
    return incidents


def analyze(path, threshold=3.5, window_minutes=5):
    if not math.isfinite(threshold) or not 1.0 <= threshold <= 20:
        raise ValueError("threshold must be between 1 and 20")
    if not 1 <= window_minutes <= 1440:
        raise ValueError("correlation window must be between 1 and 1440 minutes")
    observations = load_observations(path)
    anomalies = detect_anomalies(observations, threshold)
    incidents = correlate_incidents(anomalies, window_minutes)
    return {
        "schemaVersion": "1.0",
        "analyzer": {"name": "AIOps Signal Analyzer", "version": "1.0.0", "mode": "offline"},
        "input": {"path": Path(path).name, "observationCount": len(observations)},
        "method": {"anomaly": "modified Z-score using median absolute deviation", "threshold": threshold,
                   "minimumSeriesSamples": 4, "correlationWindowMinutes": window_minutes},
        "incidentCount": len(correlate_incidents(anomalies, window_minutes)),
        "anomalyCount": len(anomalies),
        "incidents": incidents,
        "limitations": ["Correlation and temporal ordering do not establish causality.",
                        "Input is limited to the metrics supplied; missing telemetry can hide causes.",
                        "No alert is sent and no remediation is executed."],
    }


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", help="CSV with timestamp,service,metric,value columns")
    parser.add_argument("--threshold", type=float, default=3.5, help="modified Z-score threshold (1-20)")
    parser.add_argument("--window-minutes", type=int, default=5, help="incident correlation window (1-1440)")
    parser.add_argument("--output", help="write JSON report to this new file; stdout by default")
    args = parser.parse_args(argv)
    try:
        report = analyze(args.input, args.threshold, args.window_minutes)
        encoded = json.dumps(report, indent=2, sort_keys=True, allow_nan=False) + "\n"
        if args.output:
            destination = Path(args.output)
            if destination.exists() or destination.is_symlink():
                raise ValueError("output already exists; choose a new path")
            with destination.open("x", encoding="utf-8") as stream:
                stream.write(encoded)
        else:
            sys.stdout.write(encoded)
        return 0
    except (OSError, ValueError, csv.Error) as error:
        print(f"aiops-signal-analyzer: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
