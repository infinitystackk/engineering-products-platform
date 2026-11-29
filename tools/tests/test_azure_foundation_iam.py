"""Tests for the constrained condition and the reviewed assignment inventory."""
from contextlib import redirect_stdout
from io import StringIO
from pathlib import Path
import runpy
import subprocess
import unittest
from unittest.mock import patch

IAM = runpy.run_path(str(Path(__file__).resolve().parents[2] / "scripts/azure/check-foundation-iam.py"))
ROLE_IDS = ", ".join(reversed(tuple(IAM["ROLES"].values())))


def clause(verb, source, roles=ROLE_IDS):
    attribute = f"@{source}[Microsoft.Authorization/roleAssignments:"
    return (
        f"((!(ActionMatches{{'Microsoft.Authorization/roleAssignments/{verb}'}})) OR ("
        f"{attribute}PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {{'ServicePrincipal'}} "
        f"AND {attribute}RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {{{roles}}}))"
    )


class FoundationIamTests(unittest.TestCase):
    def test_accepts_portal_condition_and_explicit_delete_denial(self):
        write = clause("write", "Request")
        self.assertTrue(IAM["verify_condition"](f"{write} AND {clause('delete', 'Resource')}"))
        self.assertTrue(IAM["verify_condition"](
            f"{write} AND (!(ActionMatches{{'Microsoft.Authorization/roleAssignments/delete'}}))"
        ))

    def test_rejects_missing_roles_extra_roles_and_boolean_bypass(self):
        delete = clause("delete", "Resource")
        for write in (
            clause("write", "Request", ROLE_IDS.split(", ")[0]),
            clause("write", "Request", ROLE_IDS + ", 00000000-0000-0000-0000-000000000000"),
            clause("write", "Request").replace(" AND ", " OR "),
            clause("write", "Request").replace("'ServicePrincipal'", "'User'"),
        ):
            with self.subTest(write=write):
                self.assertFalse(IAM["verify_condition"](f"{write} AND {delete}"))
        self.assertFalse(IAM["verify_condition"](clause("write", "Request")))

    def test_direct_grant_reports_distinct_outcomes(self):
        group = "/subscriptions/fixture/resourceGroups/foundation"
        principal = IAM["EXPECTED_PRINCIPAL"]
        condition = f"{clause('write', 'Request')} AND {clause('delete', 'Resource')}"
        grant = {
            "scope": group,
            "principalId": principal,
            "roleDefinitionId": f"/providers/Microsoft.Authorization/roleDefinitions/{IAM['ADMIN']}",
            "principalType": "ServicePrincipal",
            "conditionVersion": "2.0",
            "condition": condition,
        }
        cases = (
            ([dict(grant, scope="/subscriptions/fixture")], 0, "Missing:"),
            ([grant, grant], 2, "Duplicate:"),
            ([dict(grant, principalType="User")], 1, "recipient as ServicePrincipal"),
            ([dict(grant, conditionVersion="1.0")], 1, "condition version"),
            ([dict(grant, condition=None)], 1, "has no condition"),
            ([dict(grant, condition=condition.replace("'ServicePrincipal'", "'User'"))], 1, "parsed version 2.0"),
            ([dict(grant, condition="opaque condition")], 1, "cannot evaluate"),
        )
        for grants, count, message in cases:
            with self.subTest(message=message), redirect_stdout(StringIO()) as output:
                with self.assertRaisesRegex(SystemExit, message):
                    IAM["require_group_delegation"](grants, group, principal)
                self.assertIn(f"assignment count: {count}", output.getvalue())

        with redirect_stdout(StringIO()) as output:
            IAM["require_group_delegation"]([grant], group, principal)
        self.assertIn("Condition version 2.0 matches", output.getvalue())

    def test_denied_assignment_read_is_not_reported_as_missing(self):
        failed = subprocess.CompletedProcess([], 1, "", "AuthorizationFailed: private response")
        with patch.object(subprocess, "run", return_value=failed):
            with self.assertRaisesRegex(SystemExit, r"access denied for Microsoft.Authorization/roleAssignments/read") as error:
                list(IAM["arm_pages"]("/subscriptions/fixture", "roleAssignments", "atScope()"))
        self.assertNotIn("private response", str(error.exception))
        self.assertNotIn("/subscriptions/fixture", str(error.exception))

    def test_contributor_wildcard_excludes_role_assignment_writes(self):
        self.assertFalse(IAM["covers_write"]({"actions": ["*"], "notActions": ["Microsoft.Authorization/*/Write"]}))
        self.assertTrue(IAM["covers_write"]({"actions": ["Microsoft.Authorization/roleAssignments/*"]}))

    def test_inventory_has_nine_requests_in_five_scopes(self):
        records = IAM["targets"]("/fixture", "engprod")
        self.assertEqual(len(records), 9)
        self.assertEqual(len({scope for scope, _, _ in records}), 5)
        self.assertEqual({role for _, _, role in records}, IAM["ROLES"].keys())
