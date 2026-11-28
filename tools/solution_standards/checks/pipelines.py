"""Static CI/CD checks. Static inspection is not evidence of a remote run."""

import re
import shutil
import subprocess

from .common import files_under, read_text, rel, result


def _is_pipeline(path):
    name = path.name.lower()
    return (".github" in path.parts and "workflows" in path.parts and path.suffix.lower() in {".yml", ".yaml"}) or name in {
        "azure-pipelines.yml", "azure-pipelines.yaml"}


def _parse_yaml(path):
    ruby = shutil.which("ruby")
    if not ruby:
        return None, "Ruby/Psych YAML parser is unavailable"
    try:
        proc = subprocess.run([ruby, "-e", 'require "yaml"; Psych.parse_file(ARGV.fetch(0))', str(path)],
                              capture_output=True, text=True, timeout=5,
                              env={"PATH": "/usr/bin:/bin:/usr/local/bin:/opt/homebrew/bin", "RUBYOPT": ""})
    except subprocess.TimeoutExpired:
        return False, "YAML parser exceeded 5 second timeout"
    return proc.returncode == 0, (proc.stderr or proc.stdout).strip()[:500]


def check_pipelines(roots, context_roots=None, *, require_workflow=False):
    roots = list(roots)
    context_roots = list(context_roots or roots)
    files = files_under(roots, [_is_pipeline])
    if not files:
        status = "NOT_IMPLEMENTED" if require_workflow else "NOT_APPLICABLE"
        return [result("CICD-APPLICABILITY", status, "No GitHub Actions or Azure DevOps pipeline file is present.",
                       reason=None if require_workflow else "The declared solution is a local/offline package without pipeline automation.",
                       recommendation="Add a real validation pipeline if the solution requires CI/CD." if require_workflow else None)]
    records = []
    for path in files:
        text = read_text(path)
        lower = text.lower()
        ref = rel(path, context_roots)
        valid, message = _parse_yaml(path)
        records.append(result("CICD-YAML-SYNTAX", "NOT_VERIFIED" if valid is None else "PASSED" if valid else "FAILED",
                              message or ("YAML parsed successfully." if valid else "YAML syntax is invalid."),
                              severity="warning" if valid is None else "info" if valid else "high", file=ref, verification="syntax-only"))
        is_github = ".github" in path.parts
        if is_github:
            if re.search(r"(?m)^\s*permissions\s*:\s*(?:write-all|\*\s*:\s*write)\s*$", text):
                records.append(result("CICD-MINIMUM-PERMISSIONS", "FAILED", "GitHub Actions workflow grants write-all permissions.", severity="high", file=ref,
                                      recommendation="Declare only the minimum required workflow/job permissions."))
            else:
                records.append(result("CICD-MINIMUM-PERMISSIONS", "PASSED", "No workflow-wide write-all permission declaration was found.", file=ref))
            actions = re.findall(r"(?m)^\s*uses:\s*([^\s#]+)", text)
            unpinned = [action for action in actions if not re.search(r"@[0-9a-f]{40}$", action)]
            records.append(result("CICD-ACTION-PINNING", "WARNING" if unpinned else "PASSED",
                                  f"{len(unpinned)} action reference(s) are not pinned to a full commit SHA." if unpinned else "All action references use full commit SHAs.",
                                  severity="medium" if unpinned else "info", file=ref,
                                  recommendation="Pin third-party actions to reviewed full commit SHAs and update them deliberately." if unpinned else None,
                                  evidence=unpinned or actions))
        has_commands = bool(re.search(r"(?m)^\s*(?:-\s*)?(?:run|script|pwsh|bash|powershell):\s*\S", text))
        placeholder = bool(re.search(
            r"(?i)(?:echo|printf|write-host)\s+[^\n]*(?:todo|placeholder|configure the approved|integration gate|not implemented)[^\n]*|"
            r"(?:echo|printf)\s+['\"]?(?:pipeline passed|success)['\"]?\s*(?:#.*)?$|exit\s+0\s*(?:#\s*(?:todo|placeholder|fake))", text))
        records.append(result("CICD-EXECUTABLE-COMMANDS", "FAILED" if placeholder else "PASSED" if has_commands else "FAILED",
                              "Pipeline contains a placeholder success step." if placeholder else "Executable script/run steps were found." if has_commands else "No executable pipeline command was detected.",
                              severity="high" if placeholder or not has_commands else "info", file=ref,
                              recommendation="Run real validators/tests and propagate their exit status." if placeholder or not has_commands else None))
        has_trigger = bool(re.search(r"(?m)^\s*(?:on|trigger|pr)\s*:", text))
        records.append(result("CICD-TRIGGER-CONFIG", "PASSED" if has_trigger else "WARNING",
                              "A push/PR/manual trigger declaration was found." if has_trigger else "No workflow trigger declaration was detected.",
                              severity="info" if has_trigger else "medium", file=ref,
                              recommendation="Declare intentional push, pull request or manual triggers." if not has_trigger else None))
        has_deployment = bool(re.search(r"(?im)^\s*(?:-\s*)?stage:\s*[^\n]*deploy|^\s*(?:-\s*)?deployment:\s|\b(?:terraform apply|kubectl apply|helm upgrade)\b", text))
        if has_deployment:
            rollback_present = bool(re.search(r"(?i)\b(?:rollback|roll-back|recovery)\b", text))
            records.append(result("CICD-DEPLOYMENT-RECOVERY", "WARNING" if not rollback_present else "PASSED",
                                  "Deployment pipeline does not declare a rollback/recovery action." if not rollback_present else "A rollback/recovery action is referenced.",
                                  severity="medium" if not rollback_present else "info", file=ref,
                                  recommendation="Document or automate recovery for deployment changes." if not rollback_present else None))
            if re.search(r"(?i)\bproduction\b|\bprod\b", text):
                records.append(result("CICD-PRODUCTION-APPROVAL", "NOT_VERIFIED", "Production approval and protection are configured in the remote CI service, which was not queried.",
                                      file=ref, verification="remote-environment-policy-required"))
        if is_github and "id-token: write" in lower:
            records.append(result("CICD-OIDC-STATIC", "PASSED", "GitHub workflow requests an OIDC token; provider trust and authentication remain external checks.",
                                  file=ref, verification="static-only"))
            records.append(result("CICD-REMOTE-EXECUTION", "NOT_VERIFIED", "A workflow file does not prove a GitHub Actions run succeeded.", file=ref,
                                  verification="remote-run-required"))
        elif not is_github:
            records.append(result("CICD-REMOTE-EXECUTION", "NOT_VERIFIED", "Static Azure DevOps YAML does not prove a pipeline run or service-connection federation.",
                                  file=ref, verification="remote-run-required"))
    return records
