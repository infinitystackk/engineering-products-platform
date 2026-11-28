"""Static IAM, OIDC and credential exposure checks; never claims provider auth."""

import re

from .common import files_under, read_text, rel, result

WORKFLOW_SUFFIXES = {".yml", ".yaml", ".json", ".tf", ".bicep", ".md"}
SECRET_ASSIGNMENT = re.compile(
    r"(?i)(?:password|client_secret|clientsecret|access_key|secret_access_key|api[_-]?key|token)\s*[:=]\s*['\"]?([^\s'\"]+)"
)
AWS_KEY = re.compile(r"\bAKIA[0-9A-Z]{16}\b")
PRIVATE_KEY = re.compile(r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----")
PLACEHOLDER = re.compile(r"(?i)(?:\$\{[^}]+\}|\$\([^)]+\)|\*{4,}|<[^>]+>|\b(?:example|placeholder|changeme|change_me|redacted|not-a-real|fake)\b)")


def _applicable_text(files):
    return [(path, read_text(path)) for path in files if path.suffix.lower() in WORKFLOW_SUFFIXES]


def check_identity(roots, context_roots=None):
    roots = list(roots)
    context_roots = list(context_roots or roots)
    identity_tokens = ("oidc", "id-token", "workload_identity", "workloadidentity", "federated", "assumerole",
                       "managed_identity", "service_account", "serviceconnection", "service connection",
                       "client_secret", "access_key", "secret_access_key", "secrets.", "keyvault", "secretsmanager")
    def identity_asset(path):
        if path.suffix.lower() not in WORKFLOW_SUFFIXES:
            return False
        if path.name == "PRODUCT.json":
            return False
        workflow = any("workflow" in part.lower() for part in path.parts) or path.name in {"azure-pipelines.yml", "azure-pipelines.yaml"}
        if workflow:
            try:
                content = read_text(path).lower()
                return any(token in content for token in identity_tokens)
            except (OSError, ValueError):
                return False
        if path.suffix.lower() in {".tf", ".bicep", ".json"}:
            if any(token in path.name.lower() for token in ("iam", "policy", "trust", "federated", "credential")):
                return True
            try:
                content = read_text(path).lower()
                return any(token in content for token in identity_tokens)
            except (OSError, ValueError):
                return False
        return False
    files = files_under(roots, [identity_asset])
    texts = _applicable_text(files)
    if not texts:
        return [result("IAM-APPLICABILITY", "NOT_APPLICABLE", "No workflow or identity-policy assets are present.",
                       reason="This package contains no cloud, repository, or service identity configuration.")]
    records = []
    for path, content in texts:
        file_ref = rel(path, context_roots)
        lower = content.lower()
        uses_oidc = any(token in lower for token in ("id-token: write", "workloadidentityfederation", "workload_identity_pool_provider", "federatedidentitycredentials", "assumerolewithwebidentity"))
        records.append(result("IAM-STATIC-IDENTITY", "PASSED" if uses_oidc else "NOT_VERIFIED",
                              "OIDC/workload identity configuration markers were found; provider authentication was not exercised." if uses_oidc else
                              "Identity-related automation exists, but no supported workload-identity configuration was recognized.",
                              file=file_ref, severity="info" if uses_oidc else "warning",
                              verification="static-only" if uses_oidc else "static-review-required",
                              recommendation="Use short-lived workload identity and verify the issuer, audience, subject and scope with the provider."))
        if re.search(r"(?i)permissions\s*:\s*write-all|\*\s*:\s*write", content):
            records.append(result("IAM-LEAST-PRIVILEGE", "FAILED", "Workflow grants broad write permissions.", severity="high", file=file_ref,
                                  recommendation="Set workflow/job permissions to the minimum required scopes."))
        if re.search(r'(?is)(?:"Action"\s*:\s*"\*"|actions\s*=\s*\[?\s*"\*"?)', content) and re.search(r'(?is)(?:"Resource"\s*:\s*"\*"|resources?\s*=\s*\[?\s*"\*"?)', content):
            records.append(result("IAM-WILDCARD-ADMIN", "FAILED", "IAM policy grants wildcard actions over wildcard resources.", severity="critical", file=file_ref,
                                  recommendation="Replace broad wildcards with documented actions and resource ARNs/IDs; separate read and write identities."))
        if re.search(r'(?is)(?:"Principal"\s*:\s*\{[^}]*"AWS"\s*:\s*"\*"|principal\s*=\s*["\']\*["\'])', content):
            records.append(result("IAM-WILDCARD-TRUST", "FAILED", "Identity trust policy accepts any principal.", severity="critical", file=file_ref,
                                  recommendation="Constrain the principal, issuer, audience and subject claims to the intended workload."))
        if re.search(r"(?i)roles/(?:owner|editor)\b|roleDefinitionName\s*[:=]\s*['\"]?(?:Owner|Contributor)\b", content):
            records.append(result("IAM-OVERPRIVILEGED-ROLE", "WARNING", "A broad cloud role (Owner, Editor, or Contributor) is referenced.", severity="high", file=file_ref,
                                  recommendation="Use a narrower role scoped to the required resource and actions."))
        if re.search(r"(?i)id-token\s*:\s*write", content) and not re.search(r"(?i)permissions\s*:\s*(?:\n\s*\w|\{)", content):
            records.append(result("IAM-OIDC-SCOPE", "WARNING", "OIDC token permission is requested; inspect all other token permissions and job scope.",
                                  severity="medium", file=file_ref, recommendation="Scope id-token: write to the smallest job and declare other permissions explicitly."))
        if "pull_request_target" in lower and ("secrets." in lower or "id-token: write" in lower):
            records.append(result("IAM-UNTRUSTED-PR-CREDENTIALS", "FAILED", "Privileged pull_request_target workflow references credentials or requests OIDC.",
                                  severity="critical", file=file_ref, recommendation="Do not expose secrets/OIDC to untrusted pull request code; move privileged work to a protected, reviewed event."))
        if re.search(r"(?i)(aws_access_key_id|aws_secret_access_key|azure_client_secret|client_secret)\s*[:=]\s*(?!\$\{|\$\(|['\"]?\*{4})[^\s'\"]{8,}", content):
            records.append(result("IAM-LONG-LIVED-CREDENTIAL", "FAILED", "A credential-like value is embedded in identity or pipeline configuration.", severity="critical", file=file_ref,
                                  recommendation="Replace long-lived credentials with short-lived federation and secret-manager references."))
        if uses_oidc:
            records.append(result("IAM-EXTERNAL-FEDERATION", "NOT_VERIFIED", "Static configuration cannot prove trust relationship, permissions, or successful token exchange.",
                                  file=file_ref, verification="external-provider-test-required",
                                  recommendation="Run an authorized provider-side federation and least-privilege test."))
        if re.search(r"(?i)(?:secrets\.[A-Z0-9_]+|secretmanager|keyvault|secretsmanager|secret_manager)", content):
            records.append(result("IAM-SECRET-REFERENCE", "PASSED", "A secret-manager or CI secret reference is present; access controls and resolution remain external checks.",
                                  file=file_ref, verification="reference-only"))
    if not any(item["ruleId"] == "IAM-LEAST-PRIVILEGE" for item in records):
        records.append(result("IAM-LEAST-PRIVILEGE", "PASSED", "No broad workflow permission declaration was detected.", evidence="scanned identity/workflow text"))
    for path, content in texts:
        for match in SECRET_ASSIGNMENT.finditer(content):
            value = match.group(1).strip(",;")
            if PLACEHOLDER.search(value):
                continue
            records.append(result("SEC-PLAINTEXT-CREDENTIAL", "FAILED", "Credential-like assignment contains a non-placeholder literal.",
                                  severity="critical", file=rel(path, context_roots),
                                  recommendation="Remove the value, rotate it if it was real, and use an approved secret store or workload identity."))
            break
        if AWS_KEY.search(content) or PRIVATE_KEY.search(content):
            records.append(result("SEC-EMBEDDED-KEY-MATERIAL", "FAILED", "AWS access-key identifier or private-key material is present.",
                                  severity="critical", file=rel(path, context_roots), recommendation="Revoke exposed credentials and remove them from source history."))
    return records
