# Operations runbook

## Before analysis

1. Confirm authorization to use the exported metrics and retain a minimal time window.
2. Verify UTC timestamps, stable service/metric identifiers, and consistent units.
3. Keep raw input and report access limited to the incident responders who need them.

## Run and review

```sh
python3 src/aiops_signal_analyzer.py metrics.csv --threshold 3.5 --window-minutes 5 --output report.json
```

Capture the package version, command options, input export provenance, and report checksum in the incident record. A successful run only means parsing and analysis completed. It does not mean services are healthy or that a suggested service caused the incident.

## Incident response

Responders should compare each anomaly with deploy/configuration timelines, traces, topology, saturation, and upstream dependencies. Validate the original units and alert thresholds. Do not automate rollback, restart, scaling, or traffic changes from this report; this release has no remediation executor.

## Failure and recovery

For parser errors, correct the export at its source and rerun to a new output filename. Preserve the failed input/error and do not overwrite previous reports. For an unexpectedly empty report, inspect coverage/sample counts and compare against the monitoring system. This tool does not maintain service state and has no recovery action.
