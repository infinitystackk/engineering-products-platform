# Usage

Input is UTF-8 CSV with required columns `timestamp,service,metric,value`; optional `unit,host` columns are accepted. Timestamps must be ISO-8601 and include `Z` or an explicit UTC offset. Values must be finite numbers. Each service/metric series needs at least four samples.

```sh
python3 src/aiops_signal_analyzer.py examples/metrics.csv
python3 src/aiops_signal_analyzer.py examples/metrics.csv --threshold 4.0 --window-minutes 10 --output report.json
```

The result groups anomalies whose adjacent observations are at most the selected window apart. It ranks investigation leads by earliest observed anomaly, then number of anomalies. Every lead is marked low confidence and explains its ranking evidence. Temporal order is not causal proof.

Output is deterministic for identical input and options except that the input field contains only the input basename. Existing output files are never overwritten. Without `--output`, JSON is written to stdout and diagnostics to stderr.

Do not use this output as an automatic paging, incident-severity, or remediation decision. Confirm signals against telemetry, deployment changes, topology, and operator knowledge.
