"""Tests for the constrained condition and the reviewed assignment inventory."""
from pathlib import Path
import runpy
import unittest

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

    def test_contributor_wildcard_excludes_role_assignment_writes(self):
        self.assertFalse(IAM["covers_write"]({"actions": ["*"], "notActions": ["Microsoft.Authorization/*/Write"]}))
        self.assertTrue(IAM["covers_write"]({"actions": ["Microsoft.Authorization/roleAssignments/*"]}))

    def test_inventory_has_nine_requests_in_five_scopes(self):
        records = IAM["targets"]("/fixture", "engprod")
        self.assertEqual(len(records), 9)
        self.assertEqual(len({scope for scope, _, _ in records}), 5)
        self.assertEqual({role for _, _, role in records}, IAM["ROLES"].keys())
