# Security and authentication

## Read-only scope and secret handling

The client issues GET requests only. It never searches variable values. Variable-group and classic definition responses may contain values, but the implementation extracts only the property names and `isSecret` metadata; response bodies are not logged, cached, or written. Reports identify a matching secret name as `secret-metadata-only` and state that its value was not read or searched. Error bodies are suppressed. YAML is held in memory for variable-name/reference parsing and only names and file metadata are retained.

Output paths refuse overwrite. Avoid storing reports in public workspaces: project, pipeline, repository and variable names may themselves be sensitive. Set restrictive file permissions and retention appropriate to your organization.

## Authentication methods

1. **Microsoft Entra bearer token (preferred):** `authMode=environment-token` reads a short-lived token from `ADO_ACCESS_TOKEN`; `azure-cli` can obtain the Azure DevOps resource token from the current `az` identity. Entra application/service principal or managed identity must first be explicitly added as an Azure DevOps organization user and assigned Azure DevOps access level, group membership, project access, and resource permissions. Entra API permissions alone do not grant Azure DevOps access. Tokens must target the Azure DevOps resource audience (`499b84ac-1321-427f-aa17-267ca6975798`). The tool does not acquire refresh tokens or persist credentials; renew the token and rerun. See Microsoft's [service principal and managed identity guidance](https://learn.microsoft.com/en-us/azure/devops/integrate/get-started/authentication/service-principal-managed-identity?view=azure-devops).
2. **Workload identity federation:** For Azure Pipelines, configure a Microsoft Entra WIF service connection and use its authenticated Azure CLI session to acquire the Azure DevOps resource token before calling this CLI. Microsoft's [Azure DevOps resource WIF service connection guidance](https://learn.microsoft.com/en-us/azure/devops/pipelines/library/add-devops-entra-service-connection?view=azure-devops) documents this supported scenario. Federation issuer, subject, audience, service-connection authorization, organization membership and actual REST access must be verified in that tenant. This package does not assert that GitHub Actions OIDC by itself is trusted by Azure DevOps; external CI needs its own Entra federated credential and organization membership.
3. **PAT fallback:** `ADO_PAT` is accepted only for environments where Entra is unavailable. Create the shortest-lived, narrow-scope token your organization permits, grant only code/build/project/variable-group read as needed, store it in an approved secret manager, rotate it, and revoke it after use. PAT support is not recommended for production automation.

Azure DevOps OAuth legacy app registrations are not implemented. Interactive browser auth is not implemented. There is no automatic PAT fallback. No authentication method has been externally tested by this package yet.

## Minimum permissions

| Resource | Permission |
|---|---|
| Organization/project inventory | Project and Team Read; visible project membership |
| Build definitions and configuration | Build Read |
| Variable groups | Library Read |
| Pipeline YAML content (optional) | Code Read on each repository |
| Search | No build queue, edit, variable update, group administration, repository write or deployment permission |

Azure DevOps authorization can still hide projects or individual resources. Such failures are reported as incomplete; no hidden resource is treated as absent. Variable-group APIs can expose secret metadata and may return secret values in API payloads. This client discards values after deserialization; use a read identity with minimum permissions and an approved environment.

## Threats and limitations

- API transport uses HTTPS and bounded retries; response content is never included in errors.
- Report search criteria may themselves reveal sensitive variable names.
- Regex is capped at 250 ms and 256 input characters; avoid broad patterns on sensitive output.
- Repository scanning reads only definition-referenced YAML, not every repo file, and does not prove that all templates or runtime expansions were resolved.
- No external identity validation, dependency scanner, or malware scanner was available locally. The acceptance report must remain partial until those checks run.
