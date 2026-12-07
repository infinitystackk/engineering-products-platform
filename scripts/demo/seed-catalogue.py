"""Build and publish only the bundled, documentation-only products into a local demo DB."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

PRODUCTS = [
    ("pipeline-release-checklist", "Release Pipeline Checklist", "devops", 1900, "GitHub Actions and Azure Pipelines",
     "Publish immutable artifacts with traceable approvals and a tested rollback.",
     "Build once, record the digest, promote the same artifact, then verify the rollout.",
     "Stop promotion if a scan fails or the promoted digest differs from the tested digest."),
    ("terraform-review-kit", "Terraform Plan Review Kit", "infrastructure-as-code", 2900, "Terraform and AzureRM",
     "Review infrastructure changes with an explicit scope, budget and replacement checklist.",
     "Generate a saved plan, review each resource action, and record its state lineage and fingerprint.",
     "Block deletion or replacement of an existing resource until separately approved."),
    ("argocd-sync-runbook", "Argo CD Sync Runbook", "gitops", 2400, "Argo CD and Kubernetes",
     "Promote versioned Kubernetes manifests with a clear drift and rollback procedure.",
     "Compare desired and live resources, review pruning, then sync the reviewed revision.",
     "If health fails, preserve events and roll back the Git revision rather than editing live manifests."),
    ("helm-values-workbook", "Helm Values Workbook", "helm", 1900, "Helm and Kubernetes",
     "Organize environment overrides, digest pins and resource budgets for a reproducible release.",
     "Group values by deployment concern, lint the chart, render both environments and diff outputs.",
     "Reject inline credentials and check that startup, readiness and liveness probes have distinct roles."),
    ("slo-alert-playbook", "Service SLO Alert Playbook", "monitoring", 2200, "Prometheus and Grafana",
     "Choose request availability indicators and attach an actionable incident runbook.",
     "Measure successes over valid requests, define an error budget, and validate alerts against a synthetic incident.",
     "Page on sustained or fast budget burn and use a lower-severity alert for slow degradation."),
    ("data-freshness-workbook", "Data Freshness Workbook", "ai-data", 2700, "Python and SQL",
     "Design freshness and completeness checks for a small batch ingestion pipeline.",
     "Track event time and ingestion time separately, then alert when the latest complete partition is late.",
     "Reprocess a bounded partition after a failure and reconcile row counts before publishing."),
    ("model-evaluation-scorecard", "Model Evaluation Scorecard", "ai-data", 2500, "Python and Jupyter",
     "Compare model versions on a fixed evaluation set and document release decisions.",
     "Freeze the evaluation dataset, score each candidate and slice results by input class.",
     "Hold release on regressions in a critical slice even if the aggregate score improves."),
    ("kubernetes-incident-notes", "Kubernetes Incident Field Guide", "devops", 2100, "Kubernetes and kubectl",
     "Triage restarting workloads, readiness failures and image pull errors with reproducible steps.",
     "Inspect rollout conditions, pod events and recent logs before changing the workload.",
     "Record the failing digest, restore the last known good revision and check readiness after rollback."),
]


def main():
    # Deliberately accept only the connection shape produced by the local demo runner.
    connection = os.environ["ConnectionStrings__Postgres"].split(";")
    if (not connection or connection[0] != "Host=127.0.0.1" or "Database=marketplace_interactive_demo" not in connection
            or any(field.lower().startswith(("host=", "server=", "database=", "dbname="))
                   for field in connection if field not in (connection[0], "Database=marketplace_interactive_demo"))):
        raise SystemExit("Refusing to seed a database outside the isolated interactive demo")
    root = Path(os.environ["ProductRegistry__ArtifactsPath"]).resolve()
    if not root.is_dir() or not (root.parent / ".interactive-marketplace-demo").is_file():
        raise SystemExit("A dedicated demo artifact directory is required")
    worker = Path(sys.argv[1]).resolve(strict=True)
    with tempfile.TemporaryDirectory(prefix="epp-sample-source-") as scratch:
        scratch = Path(scratch)
        for slug, title, category, price, platforms, description, instructions, checks in PRODUCTS:
            source = scratch / slug
            source.mkdir()
            (source / "README.md").write_text(
                f"# {title}\n\nDEMO documentation package\n\n{description}\n\n"
                f"## Compatible platforms\n\n{platforms}\n\n## Quick start\n\n{instructions}\n\n"
                f"## Acceptance checks\n\n{checks}\n", encoding="utf-8")
            request = scratch / f"{slug}.json"
            request.write_text(json.dumps(dict(productSlug=slug, version="1.0.0", title=title,
                description=f"{description}\n\nCompatible platforms: {platforms}.\n\n{instructions} {checks} "
                            "The ZIP contains a documentation-only DEMO guide.",
                category=category, priceMinorUnits=price, currency="USD")), encoding="utf-8")
            subprocess.run(["dotnet", str(worker), "--seed-demo", str(source), str(request),
                            str(root / slug / "1.0.0")], check=True, stdout=subprocess.DEVNULL,
                           env=os.environ | {"ASPNETCORE_ENVIRONMENT": "Development"})
            print(f"Published demo listing {slug}", flush=True)


if __name__ == "__main__":
    main()
