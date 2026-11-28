# Configuration

The JSON contract is [`config/ado-variable-search.schema.json`](config/ado-variable-search.schema.json). [`config/ado-variable-search.example.json`](config/ado-variable-search.example.json) is safe to copy and contains no credentials.

| Field | Required | Description |
|---|---|---|
| `organization` | yes | Azure DevOps organization name or canonical HTTPS URL |
| `projects` | yes | Empty array means all accessible projects; otherwise exact project names |
| `repositories` | no | Optional exact repository names or IDs for the repository YAML scan |
| `yamlPaths` | no | Optional exact configured pipeline YAML paths; paths are slash-normalized |
| `searchTerm` | yes | Variable name or regex, up to 256 characters |
| `matchMode` | yes | `exact` or bounded .NET `pattern` |
| `caseSensitive` | yes | Defaults false in command examples |
| `includeRepositoryYaml` | yes | Opt-in; requires Code Read |
| `authMode` | yes | `environment-token`, `azure-cli`, or `pat` |
| `outputFormat` | yes | `json` or `csv` |
| `outputPath` | no | New output path; existing files are never overwritten |

Environment overrides: `ADO_ORGANIZATION`, `ADO_PROJECTS`, `ADO_REPOSITORIES`, `ADO_YAML_PATHS` (comma-separated filters), `ADO_SEARCH_TERM`, `ADO_MATCH_MODE`, `ADO_CASE_SENSITIVE=true`, `ADO_INCLUDE_REPOSITORY_YAML=true`, `ADO_AUTH_MODE`, `ADO_OUTPUT_FORMAT`, `ADO_OUTPUT_PATH`, `ADO_ACCESS_TOKEN`, and `ADO_PAT`. CLI values override file and environment values. `ADO_ACCESS_TOKEN` and `ADO_PAT` are secrets and must be injected through a process/CI secret provider; neither is copied into reports.

The CLI performs schema-compatible strict validation of the fields it consumes. For full JSON Schema validation in CI, the workflow runs the repository's manifest validator and validates this config schema with Python `jsonschema` if available; no runtime schema dependency is added to the CLI.
