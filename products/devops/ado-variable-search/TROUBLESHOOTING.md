# Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| `ADO_ACCESS_TOKEN is not configured` | Environment token absent in environment-token mode | Inject a short-lived Entra token via the approved secret/identity mechanism. |
| Azure CLI cannot obtain token | `az` is absent or not logged in to an identity with Azure DevOps resource access | Use AzureCLI task with an Azure DevOps resource WIF connection, or export the token as `ADO_ACCESS_TOKEN`. |
| Authentication failed | Token expired, wrong audience, organization membership missing | Acquire a fresh token for Azure DevOps resource audience and check organization membership. |
| Permission denied / partial status | Missing project, Build, Library, or optional Code Read access | Request only the corresponding read permission; review sanitized `errors` and `incompleteScans`. |
| YAML path skipped | Definition lacks repository ID, path or default branch | Review the pipeline definition. Results remain incomplete when YAML was requested but unavailable. |
| HTTP 429 / 5xx | Service throttling or transient issue | Client applies bounded exponential retry and honors numeric Retry-After; rerun later if status remains partial. |
| Invalid regex | Malformed expression or timeout | Validate the pattern with a small sample; exact matching is safer for ordinary variable names. |
| Existing output file error | Tool refuses overwrite | Choose a new report path and preserve prior evidence. |
| No results | The configured name is absent from inspected metadata or resources are hidden/unsearched | Check filters and scan status. Secret values are never searched; inaccessible resources are not interpreted as absent. |

Do not attach raw HTTP traces or response payloads to tickets; they may contain variable values.
