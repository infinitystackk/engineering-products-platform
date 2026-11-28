"""Provider-agnostic static IaC checks plus explicit external-tool evidence."""

import re
import shutil
import subprocess

from .common import files_under, read_text, rel, result

TERRAFORM = {".tf", ".tf.json"}
IAC_SUFFIXES = TERRAFORM | {".bicep", ".yaml", ".yml", ".json"}


def _is_iac(path):
    parts = {part.lower() for part in path.parts}
    name = path.name.lower()
    return path.suffix.lower() in IAC_SUFFIXES and (
        name.endswith(".tf.json") or "terraform" in parts or "infrastructure" in parts or "k8s" in parts or
        "kubernetes" in parts or "charts" in parts or "helm" in parts or name.endswith(".bicep") or
        name in {"chart.yaml", "values.yaml", "template.yaml", "template.yml"})


def _ruby_yaml(path):
    ruby = shutil.which("ruby")
    if not ruby:
        return None, "Ruby/Psych YAML parser is unavailable"
    try:
        proc = subprocess.run([ruby, "-e", 'require "yaml"; Psych.parse_file(ARGV.fetch(0))', str(path)],
                              capture_output=True, text=True, timeout=5,
                              env={"PATH": "/usr/bin:/bin:/usr/local/bin:/opt/homebrew/bin", "RUBYOPT": ""})
    except subprocess.TimeoutExpired:
        return False, "YAML parser exceeded 5 second timeout"
    return (proc.returncode == 0, (proc.stderr or proc.stdout).strip()[:500])


def check_iac(roots, context_roots=None):
    roots = list(roots)
    context_roots = list(context_roots or roots)
    files = files_under(roots, [_is_iac])
    if not files:
        return [result("IAC-APPLICABILITY", "NOT_APPLICABLE", "No Terraform, Bicep, Kubernetes, or Helm assets are present.",
                       reason="The package has no infrastructure or cluster deployment requirement.")]
    records = []
    terraform_files = [p for p in files if p.name.endswith(".tf") or p.name.endswith(".tf.json")]
    for path in files:
        ref = rel(path, context_roots)
        content = read_text(path)
        if path.suffix.lower() in {".yaml", ".yml"}:
            valid, explanation = _ruby_yaml(path)
            records.append(result("IAC-YAML-SYNTAX", "NOT_VERIFIED" if valid is None else "PASSED" if valid else "FAILED",
                                  explanation or ("YAML parsed successfully." if valid else "YAML syntax is invalid."),
                                  severity="warning" if valid is None else "info" if valid else "high", file=ref,
                                  verification="syntax-only"))
        if re.search(r"(?i)(?:password|client_secret|access_key|secret_access_key)\s*=\s*['\"][^'\"]{6,}", content):
            records.append(result("IAC-HARDCODED-CREDENTIAL", "FAILED", "Credential-like literal is assigned in infrastructure configuration.", severity="critical", file=ref,
                                  recommendation="Use workload identity and secret-manager references; rotate exposed values."))
        if re.search(r"(?i)(?:0\.0\.0\.0/0|\*\s*\*\s*\*|publicly_accessible\s*=\s*true|publicAccess\s*:\s*true)", content):
            records.append(result("IAC-PUBLIC-EXPOSURE", "WARNING", "A public access pattern was detected; contextual network policy review is required.", severity="high", file=ref,
                                  recommendation="Constrain source ranges and public access to a documented, least-privilege requirement."))
        if re.search(r"(?i)(?:source\s*=\s*['\"][^'\"]+['\"]|version\s*=\s*['\"]\*['\"]|image:\s*[^\s]+:latest)", content) and "module " in content:
            if not re.search(r"(?m)^\s*version\s*=\s*['\"][^'\"]+['\"]", content):
                records.append(result("IAC-UNPINNED-MODULE", "WARNING", "A Terraform module block has no explicit version constraint.", severity="medium", file=ref,
                                      recommendation="Pin registry modules to a reviewed version; use a reviewed immutable ref for VCS modules."))
        if "resource " in content and re.search(r"(?i)\bdestroy\b|force_destroy\s*=\s*true|deletion_protection\s*=\s*false", content):
            records.append(result("IAC-DESTRUCTIVE-DEFAULT", "WARNING", "Potentially destructive behavior is present in infrastructure code.", severity="high", file=ref,
                                  recommendation="Require explicit environment-specific approval and protect stateful resources."))
    if terraform_files:
        joined = "\n".join(read_text(path) for path in terraform_files)
        root_module = any(re.search(r"(?m)^\s*(?:resource|module)\s+\"", read_text(path)) for path in terraform_files)
        module_layout = any(any(part.lower() in {"module", "modules"} for part in path.parts) for path in terraform_files)
        module_layout = module_layout or all(any(path.name == expected for path in terraform_files)
                                             for expected in ("variables.tf", "outputs.tf"))
        has_constraint = bool(re.search(r"(?m)^\s*required_version\s*=", joined) and re.search(r"(?m)^\s*version\s*=", joined))
        records.append(result("IAC-TERRAFORM-VERSION-CONSTRAINTS", "PASSED" if has_constraint else "WARNING",
                              "Terraform/provider constraints are present." if has_constraint else "Terraform or provider version constraints are incomplete.",
                              severity="info" if has_constraint else "medium", verification="static"))
        backend = re.search(r'backend\s+"([^"]+)"\s*\{([^}]*)\}', joined, re.S)
        if not root_module or module_layout:
            records.append(result("IAC-REMOTE-STATE", "NOT_APPLICABLE", "Reusable Terraform module does not own state backend configuration.",
                                  reason="State lifecycle belongs to the consuming root module."))
        elif backend is None:
            records.append(result("IAC-REMOTE-STATE", "WARNING", "Root Terraform configuration has no declared remote backend.", severity="medium",
                                  recommendation="Configure an encrypted, access-isolated backend with that backend's supported locking mechanism."))
        else:
            kind, body = backend.groups()
            if kind == "s3":
                locked = bool(re.search(r"(?i)\b(?:use_lockfile|dynamodb_table)\s*=", body))
                encrypted = bool(re.search(r"(?i)\bencrypt\s*=\s*true\b", body))
            elif kind == "azurerm":
                locked = True  # Azure blob leases provide backend locking.
                encrypted = True  # Storage service encryption is built in; CMK remains environment policy.
            elif kind == "gcs":
                locked = True  # GCS generation preconditions implement Terraform locking.
                encrypted = True  # GCS service-side encryption is built in.
            else:
                locked = bool(re.search(r"(?i)lock", body))
                encrypted = bool(re.search(r"(?i)(?:encrypt|kms|key)", body))
            records.append(result("IAC-REMOTE-STATE", "PASSED" if locked and encrypted else "WARNING",
                                  f"Remote backend {kind!r} declares {'locking' if locked else 'no recognized locking'} and {'encryption' if encrypted else 'no explicit encryption setting'}.",
                                  severity="info" if locked and encrypted else "high", verification="static-backend-capability-review",
                                  recommendation="Verify backend-specific state encryption, lock semantics, identity scope and recovery procedure."))
        tool = shutil.which("terraform")
        records.append(result("IAC-TERRAFORM-VALIDATION", "NOT_VERIFIED" if not tool else "APPLICABLE",
                              "Terraform CLI unavailable; format/init/validate were not run." if not tool else "Terraform CLI is available; format/init/validate still require an explicit safe environment.",
                              severity="warning", verification="external-tool", evidence=tool))
    return records
