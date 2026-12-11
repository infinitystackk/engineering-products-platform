import runpy
import unittest
from pathlib import Path
from unittest.mock import patch

SAFETY = runpy.run_path(str(Path(__file__).resolve().parents[2] / "scripts/azure/infrastructure-safety.py"))
check_plan = SAFETY["check_plan"]
job = SAFETY["TEMPORARY_ADDRESS"]


def change(address, actions, **values):
    return {
        "address": address,
        "type": address.split(".")[0],
        "change": {"actions": actions, **values},
    }


class InfrastructureSafetyTests(unittest.TestCase):
    def test_explicit_new_manual_job(self):
        plan = {"resource_changes": [change(job, ["create"], after={"manual_trigger_config": [{}]})]}
        check_plan(plan, [job], "apply", "migration")
        with self.assertRaises(SystemExit):
            check_plan({"resource_changes": []}, [job], "apply", "migration")

    def test_foundation_allows_intended_creation_only(self):
        database = change("azurerm_postgresql_flexible_server.marketplace", ["create"])
        check_plan({"resource_changes": [database]}, [], "plan", "foundation")
        for item, stack in (
            (database, "release"),
            (change("azurerm_storage_account.backend", ["create"]), "foundation"),
            (change(job, ["create"], after={"schedule_trigger_config": [{}]}), "migration"),
        ):
            with self.subTest(address=item["address"], stack=stack), self.assertRaises(SystemExit):
                check_plan({"resource_changes": [item]}, [], "apply", stack)

    def test_public_ingress_ip_is_only_allowed_in_the_approved_aks_foundation_scope(self):
        public_ip = change("azurerm_public_ip.aks_ingress", ["create"])
        assignment = change("azurerm_role_assignment.aks_ingress_ip", ["create"])
        plan = {"resource_changes": [public_ip, assignment]}
        with patch.dict("os.environ", {"AKS_FOUNDATION": "true"}):
            check_plan(plan, [], "plan", "foundation")
        with patch.dict("os.environ", {"AKS_FOUNDATION": "false"}):
            with self.assertRaises(SystemExit):
                check_plan(plan, [], "apply", "foundation")

    def test_safety_group_can_only_be_attached_to_a_new_subnet(self):
        subnet = change('azurerm_subnet.workload["database"]', ["create"])
        subnet["index"] = "database"
        association = change(
            'module.subnet_security["database"].azurerm_subnet_network_security_group_association.subnet',
            ["create"],
        )
        association["type"] = SAFETY["SUBNET_ASSOCIATION"]
        check_plan({"resource_changes": [subnet, association]}, [], "apply", "foundation")
        with self.assertRaises(SystemExit):
            check_plan({"resource_changes": [association]}, [], "apply", "foundation")

    def test_private_endpoint_nsg_can_only_be_attached_to_a_new_subnet(self):
        subnet = change("azurerm_subnet.private_endpoints", ["create"])
        association = change(
            "module.private_endpoint_security.azurerm_subnet_network_security_group_association.subnet",
            ["create"],
        )
        association["type"] = SAFETY["SUBNET_ASSOCIATION"]
        check_plan({"resource_changes": [subnet, association]}, [], "apply", "foundation")
        with self.assertRaises(SystemExit):
            check_plan({"resource_changes": [association]}, [], "apply", "foundation")

    def test_rejects_drift_and_changes_to_existing_objects(self):
        for plan in (
            {"resource_drift": [change(job, ["update"])]},
            {"resource_changes": [change(job, ["update"])]},
            {"resource_changes": [change(job, ["delete", "create"])]},
            {"resource_changes": [change(job, ["no-op"], importing={"id": "existing"})]},
        ):
            with self.subTest(plan=plan), self.assertRaises(SystemExit):
                check_plan(plan, [], "apply", "migration")

    def test_cleanup_deletes_exact_id_only(self):
        entry = {"address": job, "id": "existing"}
        deletion = change(job, ["delete"], before={"id": entry["id"]})
        check_plan({"resource_changes": [deletion]}, [entry], "cleanup", "migration")
        for items in ([deletion, change("azurerm_resource_group.shared", ["delete"])],
                      [change(job, ["delete"], before={"id": "different"})], []):
            with self.subTest(items=items), self.assertRaises(SystemExit):
                check_plan({"resource_changes": items}, [entry], "cleanup", "migration")


if __name__ == "__main__":
    unittest.main()
