"""Regression checks for Azure deployment trust, configuration and operator gates."""

import base64
from contextlib import redirect_stdout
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

    def test_production_workflows_are_pinned_and_environment_gated(self):
        audited = list(WORKFLOWS.glob("azure-*.yml")) + [
            REPO / ".github/actions/azure-production/action.yml"
        ]
        self.assertEqual(len(audited), 6)
        for path in audited:
            for action in re.findall(r"(?m)^\s*(?:- )?uses:\s*([^\s#]+)", path.read_text()):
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
        self.assertLess(deploy.index("test-images.sh"), deploy.index("publish-images.sh push"))
        self.assertIn("inputs.migration_reviewed", deploy)
        self.assertIn("--severity HIGH,CRITICAL --exit-code 1", deploy)
        self.assertIn("api.cdx.json web.cdx.json", deploy)
        images = (REPO / "scripts/azure/publish-images.sh").read_text()
        self.assertLess(images.index("cosign sign"), images.index('verify_signature "$reference" "$GITHUB_SHA"'))
        self.assertLess(images.index('verify_signature "$reference" "$GITHUB_SHA"'), images.index('>> "$GITHUB_OUTPUT"'))
        self.assertLess(deploy.index("run-migration.sh"), deploy.index("release apply"))
        self.assertLess(deploy.index("smoke-release.sh"), deploy.index("publish-images.sh record"))


@unittest.skipUnless(shutil.which("jq"), "production gate requires jq")
class ProductionGate(unittest.TestCase):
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
                '  *branch-policies*) echo "$BRANCH_POLICY";;\n'
                '  */production) echo "$ENVIRONMENT_POLICY";;\n'
                '  *) exit 22;;\nesac\n'
            )
            mock.chmod(0o755)
            env = {
                "PATH": f"{directory}:{os.environ['PATH']}",
                "GITHUB_REPOSITORY": "Ravi-kumar532/engineering-products-platform",
                "GITHUB_REF": "refs/heads/main",
                "GITHUB_REF_PROTECTED": "true",
                "GITHUB_EVENT_NAME": "workflow_dispatch",
                "GITHUB_RUN_ID": "123",
                "GITHUB_RUN_ATTEMPT": "1",
                "GITHUB_ACTOR": "requester",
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

            cases = [
                ("protected run", {}, True),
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
            for conclusion, signature in (("success", "yes"), ("success", "no"), ("failure", "yes")):
                with self.subTest(conclusion=conclusion, signature=signature):
                    output = fixtures / f"{conclusion}-{signature}"
                    env = os.environ | {
                        "PATH": f"{directory}:{os.environ['PATH']}",
                        "GH_TOKEN": "fixture",
                        "GITHUB_API_URL": "https://api.github.com",
                        "GITHUB_REPOSITORY": "Ravi-kumar532/engineering-products-platform",
                        "TF_VAR_name_prefix": "fixture",
                        "TF_VAR_resource_group": "fixture",
                        "GITHUB_OUTPUT": str(output),
                        "SIGNATURE_VALID": signature,
                        "SOURCE_RUN": json.dumps({
                            "conclusion": conclusion,
                            "head_sha": sha,
                            "head_branch": "main",
                            "event": "workflow_dispatch",
                            "path": ".github/workflows/azure-production-deploy.yml",
                        }),
                    }
                    result = subprocess.run(
                        ["bash", "scripts/azure/publish-images.sh", "resolve", f"released-{sha}-123-1"],
                        cwd=REPO, env=env, capture_output=True, text=True,
                    )
                    if conclusion == "success" and signature == "yes":
                        self.assertEqual(result.returncode, 0, result.stderr)
                        self.assertEqual(output.read_text(), f"api={digest}\nweb={digest}\n")
                    else:
                        self.assertNotEqual(result.returncode, 0)
                        self.assertFalse(output.exists())


class OidcClaims(unittest.TestCase):
    def test_legacy_immutable_and_mismatched_claims(self):
        legacy = "repo:Ravi-kumar532/engineering-products-platform:environment:production"
        immutable = "repo:Ravi-kumar532@72733112/engineering-products-platform@1448161197:environment:production"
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
                    "repository_owner_id": "72733112",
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
