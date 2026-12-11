"""Regression checks for Azure deployment trust, configuration and operator gates."""

import base64
from contextlib import redirect_stdout
from datetime import datetime, timedelta, timezone
import io
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch


REPO = Path(__file__).resolve().parents[2]
AZURE = REPO / "infrastructure/terraform/azure"
WORKFLOWS = REPO / ".github/workflows"
WEB = REPO / "apps/web"
API = REPO / "services/api/EngineeringProducts.Api"


class DeploymentContracts(unittest.TestCase):
    def test_publication_registry_credentials_use_step_context(self):
        workflow = (WORKFLOWS / "azure-production-deploy.yml").read_text()
        job = workflow.split("  production:\n", 1)[1]
        env, steps = job.split("    steps:\n", 1)
        self.assertNotIn("runner.temp", env)
        self.assertLess(steps.index("DOCKER_CONFIG=%s"), steps.index("uses: ./.github/actions/azure-production"))

    def test_aks_uses_current_successful_publication(self):
        workflow = (WORKFLOWS / "azure-aks-release.yml").read_text()
        self.assertIn("CANDIDATE_RUN: ${{ inputs.candidate_run }}", workflow)
        release = (REPO / "scripts/azure/aks-release.sh").read_text()
        self.assertLess(release.index("check-application-run.sh published"), release.index('publish-images.sh candidate "$run"'))
        self.assertNotIn("aks-launch-candidate.json", release)

    def test_acme_issuer_renders_with_and_without_contact(self):
        for email in ("", "ops@example.org"):
            with self.subTest(email=email):
                result = subprocess.check_output(
                    ["jq", "-n", "--arg", "name", "test-issuer", "--arg", "email", email,
                     "--arg", "class", "epp-public", "-f", "scripts/azure/acme-issuer.jq"], cwd=REPO)
                issuer = json.loads(result)
                self.assertEqual(issuer["metadata"]["name"], "test-issuer")
                acme = issuer["spec"]["acme"]
                self.assertEqual(acme["solvers"], [{"http01": {"ingress": {"ingressClassName": "epp-public"}}}])
                self.assertEqual(acme.get("email"), email or None)

    def test_public_build_and_external_smoke_use_github_hosted_runners(self):
        production = (WORKFLOWS / "azure-production-deploy.yml").read_text()
        build = production.split("  build:\n", 1)[1].split("\n  production:\n", 1)[0]
        private_production = production.split("  production:\n", 1)[1].split("\n  foundation-recovery:\n", 1)[0]
        self.assertIn("runs-on: ubuntu-24.04", build)
        self.assertIn("group: epp-azure-private", private_production)
        self.assertIn("labels: ubuntu-24.04-2core", private_production)
        self.assertNotIn("self-hosted", private_production)
        self.assertNotIn("/opt/homebrew/bin", private_production)
        self.assertIn("id: publish-images", private_production)
        self.assertIn("Runtime-test the exact digests pulled back from ACR", private_production)
        self.assertLess(private_production.index("publish-images.sh push"),
                        private_production.index("Runtime-test the exact digests pulled back from ACR"))

        aks = (WORKFLOWS / "azure-aks-release.yml").read_text()
        private_release = aks.split("  private-release:\n", 1)[1].split("\n  external-verification:\n", 1)[0]
        external_verification = aks.split("  external-verification:\n", 1)[1]
        self.assertIn("group: epp-azure-private", private_release)
        self.assertIn("labels: ubuntu-24.04-2core", private_release)
        self.assertNotIn("self-hosted", private_release)
        self.assertIn("runs-on: ubuntu-24.04", external_verification)

        recovery = production.split("  foundation-recovery:\n", 1)[1]
        self.assertIn("fromJSON('{\"group\":\"epp-azure-private\",\"labels\":\"ubuntu-24.04-2core\"}')", recovery)
        self.assertIn("inputs.operation == 'inspect-foundation-recovery'", recovery)
        self.assertIn('"$RUNNER_OS" == Linux && "$RUNNER_ARCH" == X64', recovery)

    def test_foundation_writing_operations_fail_before_terraform_without_fingerprints(self):
        scripts = REPO / "scripts/azure"
        for operation, script, message in (
            ("persist-foundation-imports", "plan-foundation-imports.sh", "reviewed import fingerprint"),
            ("apply-aks-foundation", "aks-foundation.sh", "approved foundation fingerprint"),
        ):
            with self.subTest(operation=operation), TemporaryDirectory() as directory:
                result = subprocess.run(
                    ["bash", str(scripts / script)], capture_output=True, text=True,
                    env={"PATH": os.environ["PATH"], "RUNNER_TEMP": directory,
                         "PUBLISH_OPERATION": operation, "REVIEWED_PLAN_SHA256": "a" * 64},
                )
                self.assertEqual(result.returncode, 1)
                self.assertIn(message, result.stdout)

    def test_import_verification_rejects_wrong_post_apply_ids(self):
        guard = runpy.run_path(str(REPO / "scripts/azure/check-foundation-import-plan.py"))
        state = {"lineage": "823bcc64-360c-83fd-a5ed-08788892e450", "serial": 5,
                 "resources": [{"mode": "managed", "type": "azurerm_role_assignment",
                                "name": "test", "instances": [
                                    {"index_key": "api", "attributes": {"id": "/expected"}}]}]}
        address = 'azurerm_role_assignment.test["api"]'
        guard["verify_state"](state, {address: "/expected"})
        with self.assertRaises(ValueError):
            guard["verify_state"](state, {address: "/imposter"})

    def test_aks_preserves_legacy_apps_nsg_without_associating_the_subnet(self):
        network = (AZURE / "foundation/network-security.tf").read_text()
        review = (AZURE / "foundation-import-review.tf.txt").read_text()
        self.assertIn('resource "azurerm_network_security_group" "legacy_apps"', network)
        self.assertIn('for_each            = { database = azurerm_subnet.workload["database"] }', network)
        self.assertIn('to = azurerm_network_security_group.legacy_apps', review)
        self.assertIn('to = module.subnet_security["database"].azurerm_subnet_network_security_group_association.subnet', review)

    def test_aks_launch_smoke_rejects_empty_catalogue_and_disabled_commerce(self):
        with TemporaryDirectory() as directory:
            curl = Path(directory) / "curl"
            curl.write_text("""#!/usr/bin/env bash
case "${@: -1}" in
  http://*)
    host="${@: -1}"
    host="${host#http://}"
    host="${host%/}"
    printf 'HTTP/1.1 308 Permanent Redirect\\r\\nLocation: https://%s/\\r\\n\\r\\n' "$host" ;;
  https://web.example.test/)
    if [[ "$*" == *--dump-header* ]]; then
      printf 'HTTP/1.1 200 OK\\r\\nx-content-type-options: nosniff\\r\\nx-frame-options: DENY\\r\\nreferrer-policy: strict-origin-when-cross-origin\\r\\ncross-origin-opener-policy: same-origin-allow-popups\\r\\nx-permitted-cross-domain-policies: none\\r\\nstrict-transport-security: max-age=31536000; includeSubDomains\\r\\n\\r\\n'
    else
      echo '<span class="demo-pill">DEMO</span>'
    fi ;;
  https://api.example.test/)
    printf 'HTTP/1.1 200 OK\\r\\nx-content-type-options: nosniff\\r\\nx-frame-options: DENY\\r\\nreferrer-policy: strict-origin-when-cross-origin\\r\\ncross-origin-opener-policy: same-origin-allow-popups\\r\\nx-permitted-cross-domain-policies: none\\r\\nstrict-transport-security: max-age=31536000; includeSubDomains\\r\\n\\r\\n' ;;
  */health/live|*/health/ready) printf 200 ;;
  */api/platform/status)
    echo '{"live":{"status":"available"},"ready":{"status":"available"},"catalogue":{"status":"available"},"publishedProductCount":1}' ;;
  */catalogue) echo '<main data-catalogue-state="ready">' ;;
  */) echo '<span class="demo-pill">DEMO</span>' ;;
  */api/catalogue/products/example)
    if [[ "$MOCK_PRODUCT" == missing ]]; then exit 22; fi
    echo '{"slug":"example","name":"Example","description":"Example package","summary":"Package","category":"tools","version":"1.0.0","priceMinorUnits":200,"currency":"USD","artifactSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}' ;;
  */products/example) echo '<article class="product-detail">' ;;
  */api/identity/me) printf 401 ;;
  */api/commerce/purchases|*/api/commerce/downloads/example) printf '%s' "$MOCK_COMMERCE" ;;
  *) exit 1 ;;
esac
""")
            curl.chmod(0o700)
            for product, commerce, expected in (("missing", "401", 22), ("present", "503", 1),
                                                ("present", "401", 0)):
                with self.subTest(product=product, commerce=commerce):
                    result = subprocess.run(
                        ["bash", str(REPO / "scripts/azure/smoke-aks.sh"),
                         "https://web.example.test", "https://api.example.test", "example"],
                        capture_output=True, text=True,
                        env=os.environ | {"PATH": f"{directory}:{os.environ['PATH']}",
                                          "MOCK_PRODUCT": product, "MOCK_COMMERCE": commerce},
                    )
                    self.assertEqual(result.returncode, expected, result.stdout + result.stderr)
                    if commerce == "503":
                        self.assertIn("Production capability unavailable", result.stderr)

            for commerce_status, expected in (("503", 0), ("200", 1)):
                result = subprocess.run(
                    ["bash", str(REPO / "scripts/azure/smoke-aks.sh"), "https://web.example.test",
                     "https://api.example.test", "example", "catalogue-preview"],
                    capture_output=True, text=True,
                    env=os.environ | {"PATH": f"{directory}:{os.environ['PATH']}",
                                      "MOCK_PRODUCT": "present", "MOCK_COMMERCE": commerce_status},
                )
                self.assertEqual(result.returncode, expected, result.stdout + result.stderr)

    def test_aks_capacity_rejects_missing_and_insufficient_quota(self):
        check = runpy.run_path(str(REPO / "scripts/azure/check-aks-network.py"))["verify_capacity"]
        sku = [{"name": "Standard_D4s_v5", "resourceType": "virtualMachines",
                "family": "standardDSv5Family", "capabilities": [
                    {"name": "vCPUs", "value": "4"}, {"name": "MemoryGB", "value": "16"}]}]
        regional = {"name": {"value": "cores"}, "limit": 30, "currentValue": 10}
        family = {"name": {"value": "standardDSv5Family"}, "limit": 30, "currentValue": 10}
        for quotas, message in (([regional], "no usable"),
                                ([regional, family | {"limit": 15}], "needs 16")):
            with patch.dict(check.__globals__, azure=lambda *args: sku if args[1] == "list-skus" else quotas):
                with self.assertRaisesRegex(ValueError, message):
                    check("centralindia", "Standard_D4s_v5")
        with patch.dict(check.__globals__, azure=lambda *args: sku if args[1] == "list-skus" else [regional, family]):
            with redirect_stdout(io.StringIO()):
                check("centralindia", "Standard_D4s_v5")

    def test_aks_network_guards_connected_and_local_ranges(self):
        check = runpy.run_path(str(REPO / "scripts/azure/check-aks-network.py"))["check"]
        inputs = dict(node="10.1.4.0/27", service="10.2.0.0/16", pod="10.3.0.0/22",
                      vnet=["10.1.0.0/16"], subnets=["10.1.0.0/24"], connected=["10.4.0.0/16"])
        check(**inputs)
        for change in (
            {"node": "10.1.0.0/27"}, {"node": "10.5.0.0/27"}, {"node": "10.1.4.0/28"},
            {"pod": "10.3.0.0/23"}, {"pod": "10.2.0.0/22"},
            {"service": "10.4.0.0/16"}, {"service": "10.1.0.0/16"},
        ):
            with self.subTest(change=change), self.assertRaises(ValueError):
                check(**(inputs | change))

    def test_aks_configuration_preserves_identity_and_migration_separation(self):
        foundation = AZURE / "foundation"
        aks = (foundation / "aks.tf").read_text()
        self.assertEqual(aks.count('resource "azurerm_kubernetes_cluster"'), 1)
        self.assertRegex(aks, r"private_cluster_enabled\s+= true")
        self.assertRegex(aks, r"workload_identity_enabled\s+= true")
        self.assertRegex(aks, r"local_account_disabled\s+= true")
        self.assertNotIn('resource "azurerm_container_app_environment"', (foundation / "main.tf").read_text())
        charts = REPO / "infrastructure/helm"
        workloads = (charts / "marketplace/templates/workloads.yaml").read_text()
        migration = (charts / "marketplace-migration/templates/migration.yaml").read_text()
        self.assertIn("secretKeyRef:", workloads)
        self.assertIn("kind: Job", migration)
        self.assertIn("--migrate-database", migration)
        self.assertNotIn("--migrate-database", workloads)
        self.assertNotIn("kind: Deployment", migration)

    @unittest.skipUnless(shutil.which("helm"), "Helm is required for deployment chart rendering")
    def test_aks_artifact_storage_bindings_render_and_fail_closed(self):
        chart = REPO / "infrastructure/helm/marketplace"
        settings = [
            "--set-string", f"digests.api=sha256:{'a' * 64}",
            "--set-string", f"digests.web=sha256:{'b' * 64}",
            "--set-string", "api.clientId=client,api.tenantId=tenant,api.vaultName=vault",
            "--set-string", "ingress.className=public,ingress.webHost=web.example.com,ingress.apiHost=api.example.com,ingress.tlsSecret=tls",
        ]

        def render(namespace, *arguments):
            return subprocess.run(
                ["helm", "template", "marketplace", str(chart), "-n", namespace, *settings, *arguments],
                capture_output=True, text=True, check=False,
            )

        production = render("marketplace", "--set-string", "api.artifactStorageAccount=productionstorage")
        self.assertEqual(production.returncode, 0, production.stderr)
        self.assertIn("name: ProductRegistry__StorageProvider\n              value: AzureBlob", production.stdout)
        self.assertIn('value: "productionstorage"', production.stdout)
        self.assertNotIn("Commerce__HostedPreview__Enabled", production.stdout)
        self.assertNotEqual(render("marketplace").returncode, 0)
        self.assertNotEqual(render(
            "marketplace", "--set-string", "api.artifactStorageAccount=https://invalid.example",
        ).returncode, 0)

        preview = render(
            "marketplace-preview-isolated", "--set", "preview.enabled=true", "--set-string",
            "preview.artifactStorageAccount=previewstorage,api.artifactStorageAccount=productionstorage",
        )
        self.assertEqual(preview.returncode, 0, preview.stderr)
        self.assertIn('value: "previewstorage"', preview.stdout)
        self.assertNotIn('value: "productionstorage"', preview.stdout)
        self.assertIn("Commerce__HostedPreview__Enabled", preview.stdout)
        self.assertNotEqual(render(
            "marketplace-preview-isolated", "--set", "preview.enabled=true", "--set-string",
            "api.artifactStorageAccount=productionstorage",
        ).returncode, 0)

    @unittest.skipUnless(shutil.which("helm"), "Helm is required for deployment chart rendering")
    def test_production_aks_ingress_keeps_services_private_and_adds_managed_tls(self):
        chart = REPO / "infrastructure/helm/marketplace"
        rendered = subprocess.run(
            ["helm", "template", "marketplace", str(chart), "-n", "marketplace",
             "--values", str(chart / "values-aks-production.yaml"),
             "--set-string", f"digests.api=sha256:{'a' * 64},digests.web=sha256:{'b' * 64}",
             "--set-string", "api.clientId=client,api.tenantId=tenant,api.vaultName=vault,api.artifactStorageAccount=productionstorage",
             "--set-string", "ingress.className=epp-public,ingress.webHost=engineering-products.duckdns.org,ingress.apiHost=api-engineering-products.duckdns.org,ingress.tlsSecret=marketplace-ingress,ingress.clusterIssuer=letsencrypt-production"],
            capture_output=True, text=True, check=False,
        )
        self.assertEqual(rendered.returncode, 0, rendered.stderr)
        self.assertEqual(rendered.stdout.count("type: ClusterIP"), 3)
        self.assertIn('ingressClassName: "epp-public"', rendered.stdout)
        self.assertIn('cert-manager.io/cluster-issuer: letsencrypt-production', rendered.stdout)
        self.assertIn('acme.cert-manager.io/http01-edit-in-place: "true"', rendered.stdout)
        self.assertIn('nginx.org/client-max-body-size: 110m', rendered.stdout)
        self.assertIn("engineering-products.duckdns.org", rendered.stdout)
        self.assertIn("api-engineering-products.duckdns.org", rendered.stdout)
        self.assertIn("nginx.org/ssl-redirect: \"true\"", rendered.stdout)
        self.assertIn("nginx.org/hsts: \"true\"", rendered.stdout)

    def test_aks_public_ingress_is_a_single_guarded_controller_on_a_private_cluster(self):
        aks = (AZURE / "foundation/aks.tf").read_text()
        values = (REPO / "infrastructure/helm/aks-ingress/values.yaml").read_text()
        release = (REPO / "scripts/azure/aks-release.sh").read_text()
        workflow = (WORKFLOWS / "azure-aks-release.yml").read_text()
        self.assertRegex(aks, r"private_cluster_enabled\s+= true")
        self.assertRegex(aks, r"load_balancer_sku\s+= \"standard\"")
        self.assertIn('resource "azurerm_public_ip" "aks_ingress"', aks)
        self.assertIn('sku                 = "Standard"', aks)
        self.assertIn('allocation_method   = "Static"', aks)
        self.assertIn("chart 2.9.1 / controller 5.8.1", values)
        self.assertIn("digest: sha256:30cbbd0ec95ce3f2e74b1069a1897cccdc4499f02a8c6d628d60c63491d2bb0a", values)
        self.assertIn("externalTrafficPolicy: Local", values)
        self.assertIn("azure-load-balancer-health-probe-request-path: /healthz", values)
        self.assertIn("azure-load-balancer-tcp-idle-timeout", values)
        self.assertIn("apiServerAccessProfile.enablePrivateCluster", release)
        self.assertIn("A different public LoadBalancer Service already exists", release)
        self.assertIn("install-aks-ingress", workflow)

    def test_import_diagnostics_report_attributes_without_values(self):
        guard = runpy.run_path(str(REPO / "scripts/azure/check-foundation-import-plan.py"))
        resource = {"address": "example", "mode": "managed", "change": {
            "actions": ["update"], "importing": {"id": "internal-id"},
            "before": {"tags": {"name": "secret-before"}},
            "after": {"tags": {"name": "secret-after"}},
        }}
        output = io.StringIO()
        with redirect_stdout(output), self.assertRaises(ValueError):
            guard["check"]({
                "resource_changes": [resource],
                "resource_drift": [resource],
                "output_changes": {"sensitive_output": {"actions": ["update"], "after": "secret-output"}},
                "deferred_changes": [{}],
            }, {"missing": "/private/expected-id"})
        lines = output.getvalue().splitlines()
        entries = [json.loads(line) for line in lines[:2]]
        self.assertEqual(json.loads(lines[2]), {
            "missing_imports": ["missing"], "unexpected_imports": ["example"], "mismatched_imports": [],
        })
        self.assertIn("Unreviewed output changes: 1", lines)
        self.assertIn("Terraform reported errors or deferred changes.", lines)
        self.assertNotIn("expected-id", output.getvalue())
        self.assertNotIn("sensitive_output", output.getvalue())
        self.assertEqual([entry["source"] for entry in entries], ["proposed_change", "refresh_drift"])
        self.assertTrue(all(entry["changed_attributes"] == ["tags"] for entry in entries))
        self.assertNotIn("secret-", output.getvalue())
        self.assertNotIn("internal-id", output.getvalue())

    def test_foundation_import_plan_rejects_mutations_and_wrong_ids(self):
        guard = runpy.run_path(str(REPO / "scripts/azure/check-foundation-import-plan.py"))
        expected = guard["mappings"](AZURE / "foundation-import-review.tf.txt", "/scope")
        changes = [
            {"address": address, "mode": "managed",
             "change": {"actions": ["no-op"], "importing": {"id": resource_id}}}
            for address, resource_id in expected.items()
        ]
        with redirect_stdout(io.StringIO()):
            guard["check"]({"resource_changes": changes, "complete": False}, expected)
            for actions in (["create"], ["update"], ["delete"], ["delete", "create"]):
                with self.assertRaises(ValueError):
                    guard["check"]({"resource_changes": changes + [{
                        "address": "unexpected", "mode": "managed", "change": {"actions": actions},
                    }]}, expected)
            bad = changes[0] | {"change": {"actions": ["no-op"], "importing": {"id": "/wrong"}}}
            with self.assertRaises(ValueError):
                guard["check"]({"resource_changes": [bad, *changes[1:]]}, expected)
            with self.assertRaises(ValueError):
                guard["check"]({"resource_changes": changes[:-1]}, expected)

    def test_foundation_import_plan_allows_only_reviewed_state_normalizations(self):
        guard = runpy.run_path(str(REPO / "scripts/azure/check-foundation-import-plan.py"))
        expected = guard["mappings"](AZURE / "foundation-import-review.tf.txt", "/scope")
        changes = [
            {"address": address, "mode": "managed",
             "change": {"actions": ["no-op"], "importing": {"id": resource_id}}}
            for address, resource_id in expected.items()
        ]
        empty_normalization = {"address": "azurerm_key_vault.marketplace", "change": {
            "actions": ["update"], "before": {"network_acls": [{"ip_rules": None}]},
            "after": {"network_acls": [{"ip_rules": []}]},
        }}
        database_output = {"actions": ["create"], "before": None, "after": "private-host"}
        plan = {"resource_changes": changes, "resource_drift": [empty_normalization],
                "output_changes": {"database_fqdn": database_output}}
        output = io.StringIO()
        with redirect_stdout(output):
            guard["check"](plan, expected)
        self.assertIn('"classification": "empty_collection_normalization"', output.getvalue())
        self.assertIn('"output": "database_fqdn"', output.getvalue())
        self.assertNotIn("private-host", output.getvalue())

        subnet_membership = {"address": "azurerm_virtual_network.marketplace", "change": {
            "actions": ["update"], "before": {"subnet": []},
            "after": {"subnet": [{"id": "private-subnet-id"}]},
        }}
        with redirect_stdout(io.StringIO()), self.assertRaises(ValueError):
            guard["check"](plan | {"resource_drift": [subnet_membership]}, expected)
        with redirect_stdout(io.StringIO()), self.assertRaises(ValueError):
            guard["check"](plan | {"output_changes": {
                "other_output": database_output,
            }}, expected)
        with redirect_stdout(io.StringIO()), self.assertRaises(ValueError):
            guard["check"](plan | {"output_changes": {
                "database_fqdn": database_output | {"after_unknown": True},
            }}, expected)

    def test_refresh_review_reports_drift_but_rejects_mutating_plans(self):
        guard = runpy.run_path(str(REPO / "scripts/azure/check-foundation-import-plan.py"))
        drift = {"address": "azurerm_subnet.workload", "change": {
            "actions": ["update"], "before": {"service_endpoints": ["old-private-value"]},
            "after": {"service_endpoints": []},
        }}
        plan = {"complete": True, "resource_drift": [drift], "output_changes": {
            "database_fqdn": {"actions": ["create"], "before": None, "after": "private-host"},
        }}
        output = io.StringIO()
        with redirect_stdout(output):
            guard["review_refresh"](plan)
        lines = output.getvalue().splitlines()
        self.assertEqual(json.loads(lines[0])["changed_attributes"], ["service_endpoints"])
        self.assertNotIn("old-private-value", output.getvalue())
        self.assertEqual(json.loads(lines[1]), {
            "output": "database_fqdn", "actions": ["create"], "before_set": False,
            "after_set": True, "after_unknown": False,
        })
        self.assertNotIn("private-host", output.getvalue())
        self.assertIn("State was not written", lines[2])
        for bad in ({"complete": False}, {"resource_changes": [drift]},
                    {"resource_changes": [{"change": {"actions": ["no-op"], "importing": {}}}]}):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                guard["review_refresh"](plan | bad)

    def test_refresh_reports_empty_normalization_without_hiding_populated_changes(self):
        guard = runpy.run_path(str(REPO / "scripts/azure/check-foundation-import-plan.py"))
        report = guard["refresh_diagnostic"]
        def change(before, after, **metadata):
            return report({"address": "azurerm_virtual_network.marketplace", "change": {
                "actions": ["update"], "before": before, "after": after, **metadata,
            }})
        acl_before = {"network_acls": [{"default_action": "Deny", "ip_rules": None}]}
        acl_after = {"network_acls": [{"default_action": "Deny", "ip_rules": []}]}
        self.assertEqual(change(acl_before, acl_after)["classification"], "empty_collection_normalization")
        weaker = {"network_acls": [{"default_action": "Allow", "ip_rules": []}]}
        self.assertEqual(change(acl_before, weaker)["classification"], "requires_review")
        self.assertEqual(change(acl_before, acl_after, after_unknown={"network_acls": True})[
            "classification"], "requires_review")
        membership = change({"subnet": []}, {"subnet": [{"id": "private-id"}]})
        self.assertEqual(membership["classification"], "requires_review")
        self.assertEqual((membership["subnet_count_before"], membership["subnet_count_after"]), (0, 1))
        self.assertNotIn("private-id", json.dumps(membership))

    def test_refresh_review_routes_only_to_the_isolated_recovery_job(self):
        workflow = (REPO / ".github/workflows/azure-production-deploy.yml").read_text()
        self.assertIn("inputs.operation != 'plan-foundation-refresh'", workflow)
        self.assertIn("inputs.operation == 'plan-foundation-refresh'", workflow)
        script = (REPO / "scripts/azure/plan-foundation-imports.sh").read_text()
        self.assertIn("plan_options=(-refresh-only)", script)
        refresh_branch = script.split('review-refresh "$work/plan.json"', 1)[1].split("  exit 0", 1)[0]
        self.assertIn("Read-only refresh evidence SHA-256", refresh_branch)
        self.assertIn('{etag,lineage,serial,sha256}', refresh_branch)
        self.assertNotIn(" apply ", refresh_branch)
        self.assertIn('[[ "$operation" == persist-foundation-imports ]] || exit 0', script)

    def test_snapshot_version_is_optional_but_must_agree_when_reported(self):
        verifier = runpy.run_path(str(REPO / "scripts/azure/verify-foundation-snapshot.py"))
        version = verifier["observed_version"]
        self.assertIsNone(version(None, None, None, None))
        self.assertEqual(version(None, "version-a", "version-a", None), "version-a")
        with self.assertRaises(verifier["VerificationError"]):
            version("version-a", "version-b", None, None)

    def test_snapshot_lease_accepts_only_completed_unlocked_states(self):
        verifier = runpy.run_path(str(REPO / "scripts/azure/verify-foundation-snapshot.py"))
        check = verifier["snapshot_lease"]
        for state in ("Available", "Broken"):
            self.assertEqual(check({"state": state, "status": "unlocked"}), state)
        for state, status in (
            ("available", "locked"), ("broken", "locked"), ("breaking", "unlocked"),
            ("leased", "locked"), ("expired", "unlocked"), ("unexpected-payload", "unlocked"),
        ):
            with self.subTest(state=state, status=status):
                with self.assertRaises(verifier["VerificationError"]) as error:
                    check({"state": state, "status": status})
                self.assertNotIn("unexpected-payload", str(error.exception))

    def test_recovery_login_timeout_and_diagnostics_are_isolated(self):
        workflow = (WORKFLOWS / "azure-production-deploy.yml").read_text()
        other, recovery = workflow.split("\n  foundation-recovery:\n")
        self.assertIn("inputs.operation == 'inspect-foundation-recovery'", recovery)
        self.assertIn("inputs.operation != 'inspect-foundation-recovery'", other)
        self.assertNotIn("id: recovery-login", other)
        self.assertRegex(recovery, r"id: recovery-login\n +timeout-minutes: 2\n +uses: azure/login@")
        self.assertIn("always() && steps.recovery-login-context.outcome == 'success'", recovery)
        self.assertIn("success() && steps.recovery-login.outcome == 'success'", recovery)
        self.assertNotIn("continue-on-error", recovery)

        def shell(name):
            step = recovery.split(f"- name: {name}\n", 1)[1].split("      - ", 1)[0]
            return "\n".join(line[10:] for line in step.split("        run: |\n")[1].splitlines())

        context = shell("Record recovery login context")
        outcome = shell("Report recovery login outcome")
        with TemporaryDirectory() as directory:
            temp = Path(directory)
            az = temp / "az"
            az.write_text("#!/bin/bash\nprintf '2.93.0\\n'\nprintf 'private-diagnostic\\n' >&2\n")
            az.chmod(0o700)
            env = dict(os.environ, PATH=f"{temp}:{os.environ['PATH']}",
                       GITHUB_OUTPUT=str(temp / "outputs"), RUNNER_OS="macOS", RUNNER_ARCH="ARM64",
                       ACTIONS_ID_TOKEN_REQUEST_URL="private-url")
            for token in ("", "private-token"):
                result = subprocess.run(["bash", "-e", "-c", context], text=True,
                                        capture_output=True,
                                        env=env | {"ACTIONS_ID_TOKEN_REQUEST_TOKEN": token})
                self.assertEqual(result.returncode, 0 if token else 1)
                self.assertIn(f"request available: {str(bool(token)).lower()}", result.stdout)
                self.assertNotIn("private-", result.stdout + result.stderr)
            self.assertIn("Azure CLI version: 2.93.0", result.stdout)
            self.assertIn("Recovery login start:", result.stdout)
            started = (temp / "outputs").read_text().strip().split("=", 1)[1]
            for status in ("success", "failure", "cancelled"):
                result = subprocess.run(
                    ["bash", "-e", "-c", outcome], check=True, text=True, capture_output=True,
                    env=env | {"LOGIN_OUTCOME": status, "LOGIN_START_EPOCH": started},
                )
                self.assertIn("Recovery login end:", result.stdout)
                self.assertRegex(result.stdout, r"Recovery login elapsed: \d+ seconds")
                expected = "failed" if status == "failure" else status
                self.assertIn(f"Recovery login status: {expected}", result.stdout)

    def test_federation_and_state_are_isolated(self):
        bootstrap = (AZURE / "bootstrap/main.tf").read_text()
        resources = re.findall(r'^resource "([^"]+)"', bootstrap, re.MULTILINE)
        self.assertEqual(resources, ["azurerm_storage_container", *["azurerm_role_assignment"] * 3])
        self.assertIn('data "azurerm_resource_group" "deployment"', bootstrap)
        self.assertIn('data "azuread_service_principal" "deployment"', bootstrap)
        self.assertIn('"engineerings-product-platform-rg"', bootstrap)
        self.assertIn("/storageAccounts/tfstaterk", bootstrap)
        self.assertIn('data "azurerm_storage_container" "production"', bootstrap)
        self.assertRegex(bootstrap, r'name\s*=\s*"tfstate"')
        self.assertIn("scope                            = local.state_scope", bootstrap)
        self.assertIn("prevent_destroy = true", bootstrap)
        self.assertIn("resource_provider_registrations = \"none\"", bootstrap)
        self.assertIn("Role Based Access Control Administrator", bootstrap)
        self.assertIn("roleAssignments/write", bootstrap)
        self.assertIn("roleAssignments/delete", bootstrap)
        self.assertNotRegex(bootstrap, r'role_definition_name\s*=\s*"Owner"')

        for stack in ("foundation", "migration", "release"):
            with self.subTest(stack=stack):
                source = (AZURE / stack / "terraform.tf").read_text()
                self.assertRegex(source, r'backend "azurerm"\s*\{')
                self.assertRegex(source, r"use_azuread_auth\s*=\s*true")
                self.assertGreaterEqual(len(re.findall(r"use_oidc\s*=\s*true", source)), 2)
                self.assertRegex(source, r"use_cli\s*=\s*false")

    def test_budget_is_scoped_and_uses_approved_inputs(self):
        budget = (AZURE / "foundation/budget.tf").read_text()
        self.assertIn("data.azurerm_resource_group.deployment.id", budget)
        self.assertIn("var.monthly_budget", budget)
        self.assertIn("var.budget_start_date", budget)
        for threshold in (50, 75, 90, 100):
            self.assertIn(f'threshold = {threshold}, type = "Actual"', budget)
        self.assertIn('threshold = 100, type = "Forecasted"', budget)

    def test_key_vault_references_and_environment_endpoint(self):
        foundation = (AZURE / "foundation/main.tf").read_text()
        variables = (AZURE / "foundation/variables.tf").read_text()
        release = (AZURE / "release/main.tf").read_text()
        migration = (AZURE / "migration/main.tf").read_text()
        self.assertRegex(variables, r'(?s)variable "database_admin_password"\s*\{[^}]+ephemeral\s*=\s*true')
        self.assertRegex(foundation, r"administrator_password_wo\s*=\s*var.database_admin_password")
        self.assertNotRegex(foundation, r"\badministrator_password\s*=")
        self.assertNotIn('resource "azurerm_key_vault_secret"', foundation)
        self.assertIn("Key Vault Secrets User", foundation)
        self.assertRegex(foundation, r'role_assignment_mode\s*=\s*"AbacRepositoryPermissions"')
        self.assertIn("Container Registry Repository Reader", foundation)
        self.assertIn("Container Registry Repository Writer", foundation)
        self.assertIn("@Request[Microsoft.ContainerRegistry/registries/repositories:name]", foundation)
        self.assertNotIn('local.identity["worker"]', foundation)
        for assignment, container, role in (
            ("publisher_quarantine", "quarantine", "Storage Blob Data Reader"),
            ("publisher_published", "published", "Storage Blob Data Contributor"),
            ("api_published", "published", "Storage Blob Data Reader"),
        ):
            with self.subTest(assignment=assignment):
                block = re.search(rf'resource "azurerm_role_assignment" "{assignment}"\s*\{{([^}}]+)\}}', foundation)
                self.assertIsNotNone(block)
                self.assertIn(f'azurerm_storage_container.artifacts["{container}"].id', block[1])
                self.assertIn(f'"{role}"', block[1])
        self.assertRegex(foundation, r'for_each\s*=\s*toset\(\["api", "migration"\]\)')
        self.assertIn("key_vault_secret_id", release)
        self.assertIn("key_vault_secret_id", migration)
        self.assertRegex(release, r'external_enabled\s*=\s*false')
        self.assertIn('name  = "PLATFORM_API_URL"', release)
        self.assertIn('https://${azurerm_container_app.api.ingress[0].fqdn}', release)
        self.assertIn('args   = ["--migrate-database"]', migration)

    def test_no_baked_api_origins_or_runtime_credentials(self):
        code_files = [
            path
            for directory in ("app", "components", "lib")
            for path in (WEB / directory).rglob("*")
            if path.suffix in (".ts", ".tsx", ".js", ".mjs")
        ]
        code_files += [WEB / "next.config.ts", WEB / "Dockerfile", API / "Dockerfile"]
        code_files += list(API.glob("appsettings*.json"))

        for path in code_files:
            with self.subTest(path=path.relative_to(REPO)):
                source = path.read_text()
                self.assertNotRegex(source, r'(?:https?://|//)(?:localhost|127\.0\.0\.1|api:|[\w.-]+\.azurecontainerapps\.io)')
                self.assertNotRegex(source, r'NEXT_PUBLIC_[A-Z0-9_]*(?:API|BACKEND)[A-Z0-9_]*(?:URL|ORIGIN)')
                self.assertNotRegex(source, r"""fetch\s*\(\s*["'`]https?://""")
                self.assertNotRegex(source, r"""PLATFORM_API_URL\s*(?:\?\?|\|\|)\s*["'`]https?://""")
                self.assertNotRegex(
                    source, r'(?i)"(?:signingkey|password|clientsecret|accesskey|apikey|postgres)"\s*:\s*"[^"]+"'
                )
                self.assertNotRegex(source, r'(?i)(?:PLATFORM_API_URL|Authentication__Jwt__SigningKey|ConnectionStrings__Postgres)=\S')
                self.assertNotRegex(source, r'(?i)\b(?:Password|AccountKey|SharedAccessKey)=[^\s"`]+')

    def test_image_smoke_tolerates_startup_reset_and_requires_503(self):
        with TemporaryDirectory() as directory:
            fixtures = Path(directory)
            commands = {
                "docker": r"""#!/bin/bash
case "$1" in
  inspect) echo "$CONTAINER_RUNNING" ;;
  exec) [[ "$*" != *"-tAc"* ]] || echo "fixture-migration" ;;
esac
""",
                "curl": r"""#!/bin/bash
case "${!#}" in
  *:3100/api/platform/status)
    echo '{"live":{"status":"available"},"ready":{"status":"available"},"catalogue":{"status":"available"},"publishedProductCount":0}' ;;
  *:3100/catalogue) echo '<main data-catalogue-state="ready">Catalogue</main>' ;;
  *:3101/api/platform/status)
    if [[ ! -e "$PROBE_MARKER" ]]; then
      touch "$PROBE_MARKER"
      exit 56
    fi
    printf '%s' "$FINAL_HTTP_STATUS" ;;
  *) exit 2 ;;
esac
""",
                "sleep": "#!/bin/bash\nexit 0\n",
                "openssl": "#!/bin/bash\necho disposable-signing-key\n",
            }
            for name, contents in commands.items():
                path = fixtures / name
                path.write_text(contents)
                path.chmod(0o755)
            for code, running, expected in (("503", "true", 0), ("200", "true", 1), ("503", "false", 1)):
                with self.subTest(code=code, running=running):
                    marker = fixtures / "probe"
                    marker.unlink(missing_ok=True)
                    env = os.environ | {
                        "PATH": f"{directory}:{os.environ['PATH']}", "PROBE_MARKER": str(marker),
                        "FINAL_HTTP_STATUS": code, "CONTAINER_RUNNING": running,
                    }
                    result = subprocess.run(
                        ["bash", "scripts/azure/test-images.sh"], cwd=REPO, env=env,
                        capture_output=True, text=True,
                    )
                    self.assertEqual(result.returncode, expected, result.stderr)

    def test_web_runtime_copies_node_without_package_managers(self):
        dockerfile = (WEB / "Dockerfile").read_text()
        self.assertIn("ARG ALPINE_VERSION=3.24", dockerfile)
        self.assertIn("FROM node:22-alpine${ALPINE_VERSION} AS build", dockerfile)
        runtime = dockerfile.split("FROM alpine:${ALPINE_VERSION} AS runtime\n", 1)[1]
        self.assertIn("COPY --from=build /usr/local/bin/node /usr/local/bin/node", runtime)
        self.assertIn("! command -v npm && ! command -v yarn", runtime)
        self.assertNotIn("/usr/local/lib/node_modules", runtime)
        self.assertIn('CMD ["node", "server.js"]', runtime)

    def test_web_docker_build_includes_catalogue_manifest(self):
        manifest = "products/ai-data/engineering-ai-data/PRODUCT.json"
        dockerfile = (WEB / "Dockerfile").read_text()
        ignore = (WEB / "Dockerfile.dockerignore").read_text().splitlines()
        self.assertIn("**", ignore)
        self.assertIn(f"!{manifest}", ignore)
        self.assertIn("WORKDIR /workspace/apps/web", dockerfile)
        self.assertIn(f"COPY {manifest} /workspace/{manifest}", dockerfile)
        deploy = (WORKFLOWS / "azure-production-deploy.yml").read_text()
        self.assertIn("--tag marketplace/web:build --file apps/web/Dockerfile .", deploy)
        self.assertIn("context: .\n      dockerfile: apps/web/Dockerfile", (REPO / "docker-compose.demo.yml").read_text())
        self.assertTrue((REPO / manifest).is_file())

    def test_production_workflows_are_pinned_and_environment_gated(self):
        audited = list(WORKFLOWS.glob("azure-*.yml")) + [
            REPO / ".github/actions/azure-production/action.yml"
        ]
        for path in audited:
            for action in re.findall(r"(?m)^(?:#\| )? *?(?:- )?uses:\s*([^\s#]+)", path.read_text()):
                if not action.startswith("./"):
                    self.assertRegex(action, r"@[a-f0-9]{40}$")

        for name in ("terraform-plan", "terraform-apply", "production-deploy", "production-rollback"):
            workflow = (WORKFLOWS / f"azure-{name}.yml").read_text()
            self.assertIn("workflow_dispatch:", workflow)
            self.assertIn("environment: production", workflow)
            self.assertIn("id-token: write", workflow)
            self.assertIn("actions: read", workflow)
            for secret in ("CLIENT_ID", "TENANT_ID", "SUBSCRIPTION_ID"):
                self.assertIn(f"ARM_{secret}: ${{{{ secrets.{secret} }}}}", workflow)
                self.assertNotIn(f"vars.AZURE_{secret}", workflow)
            self.assertIn("AZURE_STATE_CONTAINER: tfstate", workflow)
            self.assertIn("refs/heads/main", workflow)
            self.assertIn("group: azure-production", workflow)
            self.assertIn("uses: ./.github/actions/azure-production", workflow)
        plan = (WORKFLOWS / "azure-terraform-plan.yml").read_text()
        self.assertNotRegex(plan, r"terraform-stack\.sh [a-z]+ apply")
        deploy = (WORKFLOWS / "azure-production-deploy.yml").read_text()
        triggers = deploy.split("\non:\n", 1)[1].split("\n\n", 1)[0]
        self.assertEqual(re.findall(r"(?m)^  (\w+):", triggers), ["workflow_dispatch"])
        self.assertIn("check-production.sh --verify-protection", deploy)
        self.assertIn(
            "EXPECTED_AZURE_OIDC_SUBJECT: repo:infinitystackk@359810055/"
            "engineering-products-platform@1448161197:environment:production", deploy,
        )
        self.assertNotIn("vars.AZURE_OIDC_SUBJECT", deploy)
        self.assertIn("check-application-run.sh unused-publish", deploy)
        self.assertIn("check-application-run.sh migrated", deploy)
        self.assertIn("publish-images.sh candidate", deploy)
        self.assertIn("terraform-stack.sh migration apply-reviewed", deploy)
        self.assertIn("terraform-stack.sh release apply-reviewed", deploy)
        self.assertIn("Review or apply the selected application stack\n        if: inputs.operation != 'publish'", deploy)
        self.assertNotRegex(deploy, r"terraform-stack\.sh (?:migration|release) apply(?:\s|$)")
        self.assertLess(deploy.index("test-images.sh"), deploy.index("publish-images.sh push"))
        self.assertGreater(deploy.rindex("test-images.sh"), deploy.index("publish-images.sh push"))
        self.assertIn("inputs.migration_reviewed", deploy)
        self.assertIn("--severity HIGH,CRITICAL --exit-code 1", deploy)
        self.assertIn("api.cdx.json web.cdx.json", deploy)
        images = (REPO / "scripts/azure/publish-images.sh").read_text()
        self.assertLess(images.index("cosign sign"), images.index('verify_signature "$reference" "$GITHUB_SHA"'))
        self.assertLess(images.index('verify_signature "$reference" "$GITHUB_SHA"'), images.index('>> "$GITHUB_OUTPUT"'))
        self.assertIn('printf \'%s_ref=%s\\n\' "$image" "$reference"', images)
        self.assertLess(deploy.index("run-migration.sh"), deploy.index("release apply-reviewed"))
        self.assertLess(deploy.index("smoke-release.sh"), deploy.index("publish-images.sh record"))


@unittest.skipUnless(shutil.which("jq"), "production gate requires jq")
class ProductionGate(unittest.TestCase):
    def test_publisher_rejects_an_acr_endpoint_unreachable_from_hosted_runner(self):
        with TemporaryDirectory() as directory:
            root = Path(directory)
            artifacts = root / "images"
            artifacts.mkdir()
            (artifacts / "source-sha").write_text("a" * 40 + "\n")
            (artifacts / "images.tar").write_bytes(b"fixture image archive")
            for image in ("api", "web"):
                (artifacts / f"{image}.cdx.json").write_text(
                    '{"bomFormat":"CycloneDX","components":[]}'
                )
            subprocess.run(
                ["shasum", "-a", "256", "images.tar", "source-sha", "api.cdx.json", "web.cdx.json"],
                cwd=artifacts, check=True, capture_output=True, text=True,
            )
            (artifacts / "images.sha256").write_text(
                subprocess.run(
                    ["shasum", "-a", "256", "images.tar", "source-sha", "api.cdx.json", "web.cdx.json"],
                    cwd=artifacts, check=True, capture_output=True, text=True,
                ).stdout
            )
            fake_az = root / "az"
            fake_az.write_text('''#!/bin/bash
if [[ "$*" == *"--query loginServer"* ]]; then
  echo example.azurecr.io
else
  printf '{"publicNetworkAccess":"Disabled","defaultAction":"Allow"}'
fi
''')
            fake_az.chmod(0o700)
            archive_sha = subprocess.run(
                ["shasum", "-a", "256", "images.tar"], cwd=artifacts,
                check=True, capture_output=True, text=True,
            ).stdout.split()[0]
            result = subprocess.run(
                ["bash", "scripts/azure/publish-images.sh", "push", str(artifacts)], cwd=REPO,
                env=os.environ | {
                    "PATH": f"{directory}:{os.environ['PATH']}", "GITHUB_SHA": "a" * 40,
                    "GITHUB_REPOSITORY": "infinitystackk/engineering-products-platform",
                    "GITHUB_OUTPUT": str(root / "output"), "GITHUB_STEP_SUMMARY": str(root / "summary"),
                    "EXPECTED_ARCHIVE_SHA256": archive_sha, "TF_VAR_name_prefix": "fixture",
                    "TF_VAR_resource_group": "fixture",
                }, capture_output=True, text=True,
            )
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("public endpoint to allow the runner", result.stderr)

    def test_registry_runtime_smoke_rejects_unverified_image_references(self):
        for variable, value in (("API_IMAGE_REF", "attacker.example/api:latest"),
                                ("WEB_IMAGE_REF", "example.azurecr.io/marketplace/api@sha256:" + "a" * 64)):
            with self.subTest(variable=variable):
                result = subprocess.run(
                    ["bash", "scripts/azure/test-images.sh"], cwd=REPO,
                    env=os.environ | {variable: value}, capture_output=True, text=True,
                )
                self.assertNotEqual(result.returncode, 0)

    def test_candidate_and_migration_run_provenance(self):
        sha = "1" * 40
        repo = "infinitystackk/engineering-products-platform"
        valid = {
            "conclusion": "success", "run_attempt": 1, "event": "workflow_dispatch",
            "head_branch": "main", "head_sha": sha, "head_repository": {"full_name": repo},
            "path": ".github/workflows/azure-production-deploy.yml", "display_title": "Azure app publish",
        }
        with TemporaryDirectory() as directory:
            mock = Path(directory) / "curl"
            mock.write_text(
                '#!/bin/bash\n[[ "$*" == *"Authorization: Bearer fixture"* ]] || exit 22\n'
                'case "${!#}" in */runs/123|*/runs/456|*/runs/46332699869|*head_sha=*) printf "%s" "$RESPONSE";; *) exit 22;; esac\n'
            )
            mock.chmod(0o755)
            env = os.environ | {
                "PATH": f"{directory}:{os.environ['PATH']}", "GH_TOKEN": "fixture",
                "GITHUB_API_URL": "https://api.github.com", "GITHUB_REPOSITORY": repo, "GITHUB_SHA": sha,
                "CANDIDATE_RUN": "123", "MIGRATION_RUN": "456",
            }
            cases = [
                ("published", valid, True),
                ("published", valid | {"head_sha": "2" * 40}, False),
                ("published", valid | {"run_attempt": 2}, False),
                ("published", valid | {"conclusion": "failure"}, False),
                ("migrated", valid | {"display_title": "Azure app apply-migration candidate 123"}, True),
                ("migrated", valid | {"display_title": "Azure app apply-migration candidate 124"}, False),
                ("migrated", valid | {"display_title": "Azure app plan-migration candidate 123"}, False),
                ("unused-publish", {"workflow_runs": [], "total_count": 0}, True),
                ("unused-publish", {"workflow_runs": [valid | {"id": 123}], "total_count": 1}, False),
                ("unused-publish", {"workflow_runs": [], "total_count": 101}, False),
            ]
            for operation, response, passes in cases:
                with self.subTest(operation=operation, response=response):
                    result = subprocess.run(
                        ["bash", "scripts/azure/check-application-run.sh", operation], cwd=REPO,
                        env=env | {"RESPONSE": json.dumps(response)}, capture_output=True, text=True,
                    )
                    self.assertEqual(result.returncode == 0, passes, result.stderr)

            pin = json.loads((REPO / "scripts/azure/migration-plan-candidate.json").read_text())
            pinned_env = env | {"PUBLISH_OPERATION": "plan-migration", "CANDIDATE_RUN": pin["run"]}
            for source, passes in ((pin["commit"], True), (sha, False)):
                response = valid | {"head_sha": source}
                result = subprocess.run(
                    ["bash", "scripts/azure/check-application-run.sh", "published-migration-plan"], cwd=REPO,
                    env=pinned_env | {"RESPONSE": json.dumps(response)}, capture_output=True, text=True,
                )
                self.assertEqual(result.returncode == 0, passes, result.stderr)

    def test_terraform_plan_errors_preserve_diagnostics_without_provider_values(self):
        def diagnostic(summary, detail, address=None, filename=None):
            return {"type": "diagnostic", "diagnostic": {
                "severity": "error", "summary": summary, "detail": detail,
                "address": address, "range": {"filename": filename, "start": {"line": 3}},
            }}

        records = [
            diagnostic("Resource lookup failed", "ResourceNotFound confidential-value",
                       "data.azurerm_container_app_environment.marketplace", "foundation.tf"),
            diagnostic("Read failed", "AuthorizationFailed confidential-value", "confidential-value", "/secret/path.tf"),
            diagnostic("Error acquiring the state lock", "confidential-lock-id"),
            diagnostic("confidential-summary", "confidential-value"),
        ]
        result = subprocess.run(
            ["jq", "-Rr", "-f", "scripts/azure/plan-errors.jq"], cwd=REPO,
            input="invalid JSON\n" + "\n".join(map(json.dumps, records)) + "\n",
            capture_output=True, text=True, check=True,
        )
        self.assertEqual(result.stdout.splitlines(), [
            "Terraform plan error: not found at data.azurerm_container_app_environment.marketplace (foundation.tf:3)",
            "Terraform plan error: access denied",
            "Terraform plan error: state lock",
            "Terraform plan error: unclassified diagnostic",
        ])

    def test_reviewed_application_apply_binds_plan_state_and_candidate(self):
        lineage = "823bcc64-360c-83fd-a5ed-08788892e450"
        with TemporaryDirectory() as directory:
            fixtures = Path(directory)
            calls = fixtures / "calls"
            summary = fixtures / "summary"
            terraform = fixtures / "terraform"
            terraform.write_text(
                '#!/bin/bash\nshift\nprintf "%s\\n" "$1" >> "$CALLS"\n'
                'case "$1" in state) printf "%s" "$STATE";; show) printf "%s" "$PLAN";; esac\n'
            )
            terraform.chmod(0o755)
            az = fixtures / "az"
            az.write_text('#!/bin/bash\nprintf "%s\\n" "$STATE_EXISTS"\n')
            az.chmod(0o755)
            app = {"address": "azurerm_container_app.api", "mode": "managed", "change": {"actions": ["create"]}}
            plan = {"complete": True, "errored": False, "resource_changes": [app]}
            env = os.environ | {
                "PATH": f"{directory}:{os.environ['PATH']}", "RUNNER_TEMP": directory,
                "CALLS": str(calls), "GITHUB_STEP_SUMMARY": str(summary), "GITHUB_SHA": "1" * 40,
                "AZURE_STATE_ACCOUNT": "tfstaterk", "AZURE_STATE_CONTAINER": "tfstate", "CANDIDATE_RUN": "123",
                "STATE_EXISTS": "true", "STATE": json.dumps({
                    "lineage": lineage, "serial": 1, "resources": [], "outputs": {},
                }),
                "EXPECTED_STATE_LINEAGE": "", "EXPECTED_STATE_SERIAL": "", "PLAN": json.dumps(plan),
            }

            def run(operation, **overrides):
                calls.write_text("")
                return subprocess.run(
                    ["bash", "scripts/azure/terraform-stack.sh", "release", operation], cwd=REPO,
                    env=env | overrides, capture_output=True, text=True,
                )

            review = run("review")
            self.assertEqual(review.returncode, 0, review.stderr)
            fingerprint = re.search(r"Plan fingerprint: `([a-f0-9]{64})`", review.stdout)[1]
            self.assertNotIn("apply", calls.read_text().splitlines())
            env |= {
                "REVIEWED_PLAN_SHA256": fingerprint, "EXPECTED_STATE_LINEAGE": lineage,
                "EXPECTED_STATE_SERIAL": "1",
            }
            rejects = [
                {"CANDIDATE_RUN": "456"}, {"EXPECTED_STATE_SERIAL": "2"}, {"STATE_EXISTS": "false"},
                {"PLAN": json.dumps(plan | {"complete": False})},
                {"PLAN": json.dumps(plan | {"resource_drift": [app]})},
                {"PLAN": json.dumps(plan | {"resource_changes": [
                    app | {"change": {"actions": ["delete", "create"]}},
                ]})},
            ]
            for overrides in rejects:
                with self.subTest(overrides=overrides):
                    self.assertNotEqual(run("apply-reviewed", **overrides).returncode, 0)
                    self.assertNotIn("apply", calls.read_text().splitlines())
            applied = run("apply-reviewed")
            self.assertEqual(applied.returncode, 0, applied.stderr)
            self.assertIn("apply", calls.read_text().splitlines())

    def test_solo_migration_plan_binds_sha_candidate_and_short_expiry(self):
        validate = runpy.run_path(str(REPO / "scripts/azure/check-solo-migration-plan.py"))["validate"]
        pin = json.loads((REPO / "scripts/azure/migration-plan-candidate.json").read_text())
        now = datetime(2026, 11, 30, 12, tzinfo=timezone.utc)
        sha = "a" * 40
        approval = {"sha": sha, "expires_utc": "2026-12-01T12:00:00Z"}
        self.assertTrue(validate(approval, sha, "46332699869", pin["run"], now))
        self.assertFalse(validate(approval, "b" * 40, pin["run"], pin["run"], now))
        self.assertFalse(validate(approval, sha, "123", pin["run"], now))
        for invalid in ("2026-12-01T12:00:01Z", "2026-11-30T12:00:00Z", "2026-11-30", "2026-11-31T12:00:00Z"):
            self.assertFalse(validate(approval | {"expires_utc": invalid}, sha, pin["run"], pin["run"], now))
        self.assertFalse(validate(approval | {"operation": "apply"}, sha, pin["run"], pin["run"], now))

    def test_gate_fails_closed_without_an_independent_approval(self):
        environment = {
            "name": "production",
            "deployment_branch_policy": {"custom_branch_policies": True},
            "protection_rules": [{
                "type": "required_reviewers",
                "prevent_self_review": True,
                "reviewers": [{"type": "User"}],
            }],
        }
        branch = {"total_count": 1, "branch_policies": [{"name": "main", "type": "branch"}]}
        approval = {"state": "approved", "user": {"login": "reviewer"}, "environments": [{"name": "production"}]}
        with TemporaryDirectory() as directory:
            mock = Path(directory) / "curl"
            mock.write_text(
                '#!/bin/bash\n[[ "$*" == *"Authorization: Bearer fixture"* ]] || exit 22\ncase "${!#}" in\n'
                '  */approvals) echo "$APPROVALS";;\n'
                '  */branches/main) echo "$MAIN_BRANCH";;\n'
                '  *branch-policies*) echo "$BRANCH_POLICY";;\n'
                '  */production) echo "$ENVIRONMENT_POLICY";;\n'
                '  *) exit 22;;\nesac\n'
            )
            mock.chmod(0o755)
            env = {
                "PATH": f"{directory}:{os.environ['PATH']}",
                "GITHUB_REPOSITORY": "infinitystackk/engineering-products-platform",
                "GITHUB_REF": "refs/heads/main",
                "GITHUB_REF_PROTECTED": "true",
                "GITHUB_EVENT_NAME": "workflow_dispatch",
                "GITHUB_RUN_ID": "123",
                "GITHUB_RUN_ATTEMPT": "1",
                "GITHUB_ACTOR": "requester",
                "GITHUB_ACTOR_ID": "72733112",
                "GITHUB_SHA": "a" * 40,
                "GITHUB_WORKFLOW_REF": "infinitystackk/engineering-products-platform/.github/workflows/azure-production-deploy.yml@refs/heads/main",
                "PUBLISH_OPERATION": "publish",
                "MAIN_BRANCH": json.dumps({"protected": True, "commit": {"sha": "a" * 40}}),
                "GITHUB_API_URL": "https://api.github.com",
                "ENVIRONMENT_POLICY": json.dumps(environment),
                "BRANCH_POLICY": json.dumps(branch),
                "APPROVALS": json.dumps([approval]),
            }
            for key in (
                "ACTIONS_ID_TOKEN_REQUEST_URL", "ACTIONS_ID_TOKEN_REQUEST_TOKEN",
                "ARM_CLIENT_ID", "ARM_TENANT_ID", "ARM_SUBSCRIPTION_ID",
                "AZURE_STATE_ACCOUNT", "AZURE_STATE_CONTAINER", "TF_VAR_resource_group",
                "TF_VAR_name_prefix", "GH_TOKEN",
            ):
                env[key] = "fixture"

            solo = {
                "ENVIRONMENT_POLICY": json.dumps(environment | {"protection_rules": []}),
                "APPROVALS": "[]",
                "AZURE_SOLO_PUBLISH_ENABLED": "true",
            }
            plan = solo | {
                "PUBLISH_OPERATION": "plan-migration",
                "CANDIDATE_RUN": "46332699869",
                "AZURE_SOLO_MIGRATION_PLAN": json.dumps({
                    "sha": "a" * 40,
                    "expires_utc": (datetime.now(timezone.utc) + timedelta(hours=1)).strftime("%Y-%m-%dT%H:%M:%SZ"),
                }),
            }
            cases = [
                ("protected run", {}, True),
                ("authorized solo publish", solo, True),
                ("authorized solo migration plan", plan, True),
                ("migration plan missing dedicated approval", plan | {"AZURE_SOLO_MIGRATION_PLAN": ""}, False),
                ("migration apply with plan approval", plan | {"PUBLISH_OPERATION": "apply-migration"}, False),
                ("release plan with migration plan approval", plan | {"PUBLISH_OPERATION": "plan-release"}, False),
                ("solo disabled", solo | {"AZURE_SOLO_PUBLISH_ENABLED": "false"}, False),
                ("solo wrong actor", solo | {"GITHUB_ACTOR_ID": "0"}, False),
                ("solo wrong workflow", solo | {"GITHUB_WORKFLOW_REF": "other-workflow"}, False),
                ("solo wrong commit", solo | {"GITHUB_SHA": "b" * 40}, False),
                ("solo wrong run attempt", solo | {"GITHUB_RUN_ATTEMPT": "2"}, False),
                ("solo wrong event", solo | {"GITHUB_EVENT_NAME": "push"}, False),
                ("solo wrong ref", solo | {"GITHUB_REF": "refs/heads/feature"}, False),
                ("solo wrong branch policy", solo | {"BRANCH_POLICY": '{"total_count":0}'}, False),
                ("solo missing oidc", solo | {"ACTIONS_ID_TOKEN_REQUEST_TOKEN": ""}, False),
                ("existing reviewer gate with solo enabled", {"AZURE_SOLO_PUBLISH_ENABLED": "true", "APPROVALS": "[]"}, False),
                *((operation, solo | {"PUBLISH_OPERATION": operation}, False) for operation in
                  ("plan-migration", "apply-migration", "plan-release", "apply-release", "rollback", "apply")),
                ("no approval", {"APPROVALS": "[]"}, False),
                ("only self-approval", {"GITHUB_ACTOR": "Reviewer"}, False),
                ("second attempt", {"GITHUB_RUN_ATTEMPT": "2"}, False),
                ("unprotected environment", {"ENVIRONMENT_POLICY": '{"name":"production"}'}, False),
                ("wrong branch policy", {"BRANCH_POLICY": '{"total_count":0}'}, False),
                ("wrong ref", {"GITHUB_REF": "refs/heads/feature"}, False),
                ("no token", {"GH_TOKEN": ""}, False),
                ("no OIDC", {"ACTIONS_ID_TOKEN_REQUEST_TOKEN": ""}, False),
            ]
            for label, overrides, passed in cases:
                with self.subTest(label=label):
                    result = subprocess.run(
                        ["bash", "scripts/azure/check-production.sh"],
                        cwd=REPO, env=env | overrides, capture_output=True, text=True,
                    )
                    self.assertEqual(result.returncode == 0, passed, result.stderr)

            for configured in (True, False):
                result = subprocess.run(
                    ["bash", "scripts/azure/check-production.sh", "--verify-protection"],
                    cwd=REPO, env=env | {
                        "APPROVALS": "[]", "ACTIONS_ID_TOKEN_REQUEST_TOKEN": "",
                        "ENVIRONMENT_POLICY": json.dumps(environment if configured else {"name": "production"}),
                    }, capture_output=True, text=True,
                )
                self.assertEqual(result.returncode == 0, configured, result.stderr)


    def test_signed_candidate_requires_both_images_from_the_selected_run(self):
        digest = "sha256:" + "a" * 64
        sha = "b" * 40
        with TemporaryDirectory() as directory:
            fixtures = Path(directory)
            commands = {
                "az": f"""#!/bin/bash
case "$1:$2" in
  acr:show) echo example.azurecr.io ;;
  acr:login)
    if [[ "$*" == *--expose-token* ]]; then
      printf '{{"loginServer":"example.azurecr.io","accessToken":"fixture-token"}}'
    else
      exit 0
    fi
    ;;
  acr:repository) [[ "$*" == *":build-{sha}-123-1 "* ]] && echo {digest} ;;
  *) exit 3 ;;
esac
""",
                "cosign": f"""#!/bin/bash
[[ "$1" == verify && "$*" == *"source_sha={sha}"* && "$*" == *"source_run=123"* ]] || exit 3
[[ "${{!#}}" == */api@{digest} || "$WEB_SIGNATURE" == yes ]]
""",
            }
            for name, contents in commands.items():
                executable = fixtures / name
                executable.write_text(contents)
                executable.chmod(0o755)
            for web_valid in ("yes", "no"):
                with self.subTest(web_valid=web_valid):
                    output = fixtures / web_valid
                    result = subprocess.run(
                        ["bash", "scripts/azure/publish-images.sh", "candidate", "123"], cwd=REPO,
                        env=os.environ | {
                            "PATH": f"{directory}:{os.environ['PATH']}", "GITHUB_SHA": sha,
                            "GITHUB_REPOSITORY": "infinitystackk/engineering-products-platform",
                            "TF_VAR_name_prefix": "fixture", "TF_VAR_resource_group": "fixture",
                            "GITHUB_OUTPUT": str(output), "DOCKER_CONFIG": str(fixtures / "docker"),
                            "WEB_SIGNATURE": web_valid,
                        },
                        capture_output=True, text=True,
                    )
                    self.assertEqual(result.returncode == 0, web_valid == "yes", result.stderr)
                    if web_valid == "yes":
                        self.assertEqual(output.read_text(), f"api={digest}\nweb={digest}\n")
                    else:
                        self.assertFalse(output.exists())

    def test_pinned_migration_candidate_verifies_digests_without_tag_lookup(self):
        pin = json.loads((REPO / "scripts/azure/migration-plan-candidate.json").read_text())
        repo = "infinitystackk/engineering-products-platform"
        with TemporaryDirectory() as directory:
            root = Path(directory)
            commands = {
                "az": '''#!/bin/bash
case "$1:$2" in
  acr:show) echo example.azurecr.io ;;
  acr:login)
    if [[ "$*" == *--expose-token* ]]; then
      printf '{"loginServer":"example.azurecr.io","accessToken":"fixture-token"}'
    else
      exit 0
    fi
    ;;
  *) exit 3 ;;
esac
''',
                "cosign": f"""#!/bin/bash
[[ "$1" == verify && "$*" == *"source_sha={pin['commit']}"* && "$*" == *"source_run={pin['run']}"* ]] || exit 3
case "${{!#}}" in
  */api@{pin['api']}) exit 0 ;;
  */web@{pin['web']}) [[ "$VERIFY_WEB" == yes ]] ;;
  *) exit 3 ;;
esac
""",
            }
            for name, content in commands.items():
                executable = root / name
                executable.write_text(content)
                executable.chmod(0o755)
            output = root / "outputs"
            env = os.environ | {
                "PATH": f"{directory}:{os.environ['PATH']}", "GITHUB_REPOSITORY": repo,
                "GITHUB_SHA": "9" * 40, "PUBLISH_OPERATION": "plan-migration", "VERIFY_WEB": "yes",
                "TF_VAR_name_prefix": "fixture", "TF_VAR_resource_group": "fixture", "GITHUB_OUTPUT": str(output),
                "DOCKER_CONFIG": str(root / "docker"),
            }
            args = ["bash", "scripts/azure/publish-images.sh", "migration-plan-candidate"]
            for run, overrides in ((pin["run"], {"VERIFY_WEB": "no"}),
                                   (pin["run"], {"PUBLISH_OPERATION": "apply-migration"}),
                                   ("123", {})):
                result = subprocess.run(args + [run], cwd=REPO, env=env | overrides, capture_output=True, text=True)
                self.assertNotEqual(result.returncode, 0, (run, overrides, result.stdout, result.stderr))
                self.assertFalse(output.exists())
            result = subprocess.run(args + [pin["run"]], cwd=REPO, env=env, capture_output=True, text=True)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertEqual(output.read_text(), f"api={pin['api']}\nweb={pin['web']}\n")

    def test_rollback_lookup_authenticates_and_requires_a_successful_source_run(self):
        digest = "sha256:" + "a" * 64
        sha = "b" * 40
        with TemporaryDirectory() as directory:
            fixtures = Path(directory)
            for name, content in {
                "az": f'#!/bin/bash\ncase "$1:$2" in acr:show) echo example.azurecr.io;; acr:login) exit 0;; acr:repository) echo {digest};; *) exit 3;; esac\n',
                "cosign": '#!/bin/bash\n[[ "$1" == verify && "$*" == *source_sha=* && "$SIGNATURE_VALID" == yes ]]\n',
                "curl": '#!/bin/bash\n[[ "$*" == *"Authorization: Bearer fixture"* && "${!#}" == */actions/runs/123 ]] || exit 22\nprintf "%s" "$SOURCE_RUN"\n',
            }.items():
                executable = fixtures / name
                executable.write_text(content)
                executable.chmod(0o755)
            cases = [
                ("success", "yes", "Legacy deployment", True),
                ("success", "yes", "Azure app apply-release candidate 111", True),
                ("success", "yes", "Azure app publish", False),
                ("success", "no", "Legacy deployment", False),
                ("failure", "yes", "Legacy deployment", False),
            ]
            for index, (conclusion, signature, title, allowed) in enumerate(cases):
                with self.subTest(conclusion=conclusion, signature=signature, title=title):
                    output = fixtures / f"rollback-{index}"
                    env = os.environ | {
                        "PATH": f"{directory}:{os.environ['PATH']}",
                        "GH_TOKEN": "fixture",
                        "GITHUB_API_URL": "https://api.github.com",
                        "GITHUB_REPOSITORY": "infinitystackk/engineering-products-platform",
                        "TF_VAR_name_prefix": "fixture",
                        "TF_VAR_resource_group": "fixture",
                        "GITHUB_OUTPUT": str(output),
                        "SIGNATURE_VALID": signature,
                        "SOURCE_RUN": json.dumps({
                            "conclusion": conclusion,
                            "head_sha": sha,
                            "head_branch": "main",
                            "event": "workflow_dispatch",
                            "display_title": title,
                            "path": ".github/workflows/azure-production-deploy.yml",
                        }),
                    }
                    result = subprocess.run(
                        ["bash", "scripts/azure/publish-images.sh", "resolve", f"released-{sha}-123-1"],
                        cwd=REPO, env=env, capture_output=True, text=True,
                    )
                    if allowed:
                        self.assertEqual(result.returncode, 0, result.stderr)
                        self.assertEqual(output.read_text(), f"api={digest}\nweb={digest}\n")
                    else:
                        self.assertNotEqual(result.returncode, 0)
                        self.assertFalse(output.exists())


class OidcClaims(unittest.TestCase):
    def test_legacy_immutable_and_mismatched_claims(self):
        legacy = "repo:infinitystackk/engineering-products-platform:environment:production"
        immutable = "repo:infinitystackk@359810055/engineering-products-platform@1448161197:environment:production"
        for actual, approved, env_claim, allowed in (
            (legacy, legacy, "production", True),
            (immutable, immutable, "production", True),
            (immutable, legacy, "production", False),
            (legacy, "", "production", False),
            (legacy, legacy, "staging", False),
        ):
            with self.subTest(actual=actual, approved=approved, environment=env_claim):
                payload = base64.urlsafe_b64encode(json.dumps({
                    "iss": "https://token.actions.githubusercontent.com",
                    "aud": "api://AzureADTokenExchange",
                    "repository_id": "1448161197",
                    "repository_owner_id": "359810055",
                    "environment": env_claim,
                    "ref": "refs/heads/main",
                    "sub": actual,
                }).encode()).decode().rstrip("=")
                token = f"header.{payload}.signature"
                env = {
                    "ACTIONS_ID_TOKEN_REQUEST_URL": "https://issuer.example.test/?fixture=true",
                    "ACTIONS_ID_TOKEN_REQUEST_TOKEN": "fixture",
                    "EXPECTED_AZURE_OIDC_SUBJECT": approved,
                }
                with patch.dict(os.environ, env), patch("urllib.request.urlopen") as get, redirect_stdout(io.StringIO()) as logs:
                    get.return_value.__enter__.return_value = io.StringIO(json.dumps({"value": token}))
                    if allowed:
                        runpy.run_path(str(REPO / "scripts/azure/check-oidc.py"))
                    else:
                        with self.assertRaises(SystemExit):
                            runpy.run_path(str(REPO / "scripts/azure/check-oidc.py"))
                    self.assertNotIn(token, logs.getvalue())
                    request = get.call_args.args[0]
                    self.assertEqual(request.get_header("Authorization"), "Bearer fixture")
                    self.assertIn("audience=api%3A%2F%2FAzureADTokenExchange", request.full_url)


if __name__ == "__main__":
    unittest.main()
