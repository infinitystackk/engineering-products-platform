# Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| `missing required CSV columns` | Header differs from the contract | Provide `timestamp,service,metric,value`; optional fields may follow |
| `timestamps must include a timezone` | Naive local timestamps | Convert at export time to ISO-8601 UTC with `Z` or an explicit offset |
| `input exceeds...` | Input is over the deliberate bound | Filter the export to a bounded time range or split it into smaller files |
| No anomalies reported | Fewer than four samples per series, no threshold crossing, or missing telemetry | Confirm sample count, metric units, threshold, and export scope; silence is not a health assertion |
| Many anomalies in a flat series | Zero median absolute deviation | Inspect the source for quantization, resets, missing values encoded as zeros, and unit changes |
| One incident contains unrelated services | Time-only grouping intentionally does not use a topology graph | Reduce the window and review each lead against a service dependency map |
| Output path already exists | Safe no-overwrite behavior | Choose a new report path; preserve the earlier report for audit |

For a suspected false positive, retain the input, CLI version, options, and report together. Do not tune away a signal without documenting the reason.
