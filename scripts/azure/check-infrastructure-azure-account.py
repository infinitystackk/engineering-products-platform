"""Verify effective deployment identity and inventory its subscription assignment."""
import base64
import binascii
import json
import os
import subprocess
import uuid

CONTRIBUTOR_ROLE = "b24988ac-6180-42a0-ab88-20f7382dd24c"


def azure_json(failure, *arguments):
    result = subprocess.run(
        ["az", *arguments, "--output", "json", "--only-show-errors"],
        capture_output=True, text=True, check=False,
    )
    if result.returncode:
        raise SystemExit(failure)
    try:
        return json.loads(result.stdout)
    except ValueError:
        raise SystemExit(failure) from None


def authenticated_account():
    subscription = str(uuid.UUID(os.environ["ARM_SUBSCRIPTION_ID"]))
    tenant = str(uuid.UUID(os.environ["ARM_TENANT_ID"]))
    client = str(uuid.UUID(os.environ["ARM_CLIENT_ID"]))
    account = azure_json("Could not read the selected Azure subscription.", "account", "show")
    if (account["id"].lower() != subscription or account["tenantId"].lower() != tenant
            or account["state"] != "Enabled" or account["user"]["type"] != "servicePrincipal"
            or account["user"]["name"].lower() != client):
        raise SystemExit("Azure account did not match the configured enabled service principal, tenant and subscription.")
    print("Verified configured service principal, tenant and enabled subscription.", flush=True)

    # Inspect the token returned directly by Azure CLI without exposing it or asking Graph to resolve the principal.
    token = azure_json("Could not inspect the authenticated ARM principal.", "account", "get-access-token",
                       "--resource", "https://management.azure.com/")["accessToken"]
    try:
        payload = token.split(".")[1]
        claims = json.loads(base64.urlsafe_b64decode(payload + "=" * (-len(payload) % 4)))
        principal = str(uuid.UUID(claims["oid"]))
        if claims["tid"].lower() != tenant or (claims.get("appid") or claims.get("azp", "")).lower() != client:
            raise ValueError
    except (IndexError, KeyError, TypeError, ValueError, binascii.Error):
        raise SystemExit("ARM token did not identify the configured Entra application and tenant.") from None

    configured_principal = os.environ.get("TF_VAR_deployment_principal_id")
    if configured_principal and configured_principal.lower() != principal:
        raise SystemExit("AZURE_DEPLOYMENT_PRINCIPAL_ID does not match the authenticated service principal.")

    return subscription, principal


def main():
    subscription, principal = authenticated_account()
    scope = f"/subscriptions/{subscription}"
    assignments = azure_json(
        "Could not list role assignments for the authenticated principal at subscription scope.",
        "role", "assignment", "list", "--assignee-object-id", principal, "--scope", scope,
        "--fill-principal-name", "false", "--fill-role-definition-name", "false",
    )
    if any(item["principalId"].lower() == principal and item["principalType"] == "ServicePrincipal"
           and item["scope"].lower() == scope and item["roleDefinitionId"].lower().endswith("/" + CONTRIBUTOR_ROLE)
           for item in assignments):
        print("Verified subscription Contributor is assigned to the authenticated Entra service principal.")
    else:
        print("No direct subscription Contributor assignment found for the authenticated Entra service principal.")


if __name__ == "__main__":
    main()
