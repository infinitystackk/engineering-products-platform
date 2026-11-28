import runpy
import unittest
from pathlib import Path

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
        check_plan(plan, [job], "apply")
        with self.assertRaises(SystemExit):
            check_plan({"resource_changes": []}, [job], "apply")

    def test_rejects_paid_or_automatic_resources(self):
        for item in (
            change("azurerm_postgresql_flexible_server.database", ["create"]),
            change(job, ["create"], after={"schedule_trigger_config": [{}]}),
            change("azurerm_subnet_network_security_group_association.shared", ["create"]),
        ):
            with self.subTest(address=item["address"]), self.assertRaises(SystemExit):
                check_plan({"resource_changes": [item]}, [], "apply")

    def test_rejects_drift_and_changes_to_existing_objects(self):
        for plan in (
            {"resource_drift": [change(job, ["update"])]},
            {"resource_changes": [change(job, ["update"])]},
            {"resource_changes": [change(job, ["delete", "create"])]},
            {"resource_changes": [change(job, ["no-op"], importing={"id": "existing"})]},
        ):
            with self.subTest(plan=plan), self.assertRaises(SystemExit):
                check_plan(plan, [], "apply")

    def test_cleanup_deletes_exact_id_only(self):
        entry = {"address": job, "id": "existing"}
        deletion = change(job, ["delete"], before={"id": entry["id"]})
        check_plan({"resource_changes": [deletion]}, [entry], "cleanup")
        for items in ([deletion, change("azurerm_resource_group.shared", ["delete"])],
                      [change(job, ["delete"], before={"id": "different"})], []):
            with self.subTest(items=items), self.assertRaises(SystemExit):
                check_plan({"resource_changes": items}, [entry], "cleanup")


if __name__ == "__main__":
    unittest.main()
