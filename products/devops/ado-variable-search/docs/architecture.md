# Architecture

```text
CLI/config → strict validation → auth adapter → Azure DevOps REST 7.1 GET
                                      ├─ Core Projects List (paged)
                                      ├─ Build Definitions List (paged; classic + YAML)
                                      ├─ Variable Groups List (paged)
                                      └─ Git Items List (opt-in configured pipeline YAML only)
               → name-only matcher/classifier → completeness counters → JSON/CSV
```

The CLI and module are split so matching, configuration checks, API pagination, error classification and scan orchestration can be tested independently. Authentication adapters accept an externally acquired Entra resource token, Azure CLI's currently authenticated identity, or a PAT fallback. The default code path is read-only and makes no change call.

Organization projects use [Core Projects List API 7.1](https://learn.microsoft.com/en-us/rest/api/azure/devops/core/projects/list?view=azure-devops-rest-7.1). Classic and YAML build definitions use [Build Definitions List API 7.1](https://learn.microsoft.com/en-us/rest/api/azure/devops/build/definitions/list?view=azure-devops-rest-7.1) with `includeAllProperties=true`; returned `process` metadata identifies YAML definitions and their configured file, and `queueStatus` indicates whether the definition accepts queued builds. Soft-deleted definitions are not exposed by this list operation. Variable groups use [Distributed Task Variable Groups API 7.1](https://learn.microsoft.com/en-us/rest/api/azure/devops/distributedtask/variablegroups/get-variable-groups?view=azure-devops-rest-7.1). Optional YAML reads use [Git Items List API 7.1](https://learn.microsoft.com/en-us/rest/api/azure/devops/git/items/list?view=azure-devops-rest-7.1) for the configured path only. Project, definitions and variable-group continuation tokens are followed from response headers/body.

Secret values in API models are ignored; only variable keys and secret flags are copied to result rows. Raw YAML text is processed in memory and discarded after extracting variable names. Errors have status/category only, not response content. The report lists counts and scan status derived from actual API results.

`repositories` and `yamlPaths` are exact filters on the optional configured-pipeline YAML scan; they do not trigger repository tree enumeration. Known gaps: nested templates are not recursively resolved; all repository files are not enumerated; soft-deleted build definitions, classic release pipelines, runtime macro expansion, secure files and Key Vault contents are not searched. Thus “across all” means all accessible supported resources in the selected project scope, not every possible Azure DevOps variable source.
