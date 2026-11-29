"""Read ARM authorization metadata and check the nine foundation RBAC requests."""
from fnmatch import fnmatchcase
import json
import os
from pathlib import Path
import re
import runpy
import subprocess
from urllib.parse import urlencode, urlsplit

AUTH = "Microsoft.Authorization"
ARM = "https://management.azure.com"
WRITE = f"{AUTH}/roleAssignments/write"
DELETE = f"{AUTH}/roleAssignments/delete"
ADMIN = "f58310d9-a9f6-439a-9e8d-f62e7b41a168"
EXPECTED_PRINCIPAL = "b9452187-592a-4277-ae0f-94bdc82023d9"
ROLES = {
    "registry_reader": "b93aa761-3e63-49ed-ac28-beffa264f7ac",
    "registry_writer": "2a1e307c-b015-4ebd-883e-5b7698a07328",
    "vault_reader": "4633458b-17de-408a-b874-0445c86b69e6",
    "blob_reader": "2a2b9908-6ea1-4ae2-8e65-a410df84e7d1",
    "blob_writer": "ba92f5b4-2d11-453d-a403-e96b0029c9fe",
}


def public_scope(scope):
    return re.sub(r"^/subscriptions/[^/]+", "/subscriptions/<subscription>", scope, flags=re.IGNORECASE)


def arm_pages(scope, collection, filter_query=None):
    query = {"api-version": "2022-04-01"}
    if filter_query:
        query["$filter"] = filter_query
    url = f"{ARM}{scope}/providers/{AUTH}/{collection}?{urlencode(query)}"
    seen = set()
    while url:
        if urlsplit(url).netloc != "management.azure.com" or not url.startswith(ARM + "/") or url in seen:
            raise SystemExit("Inconclusive: unexpected ARM pagination.")
        seen.add(url)
        result = subprocess.run(
            ["az", "rest", "--method", "get", "--url", url, "--only-show-errors", "-o", "json"],
            capture_output=True, text=True, check=False,
        )
        if result.returncode:
            reason = "ARM read failed"
            if re.search(r"AuthorizationFailed|Forbidden|HTTP 403", result.stderr, re.IGNORECASE):
                reason = f"access denied for {AUTH}/{collection}/read"
            raise SystemExit(f"Inconclusive: {reason} ({collection}, scope {public_scope(scope)}).")
        page = json.loads(result.stdout)
        yield from page["value"]
        url = page.get("nextLink")


def condition_tree(expression):
    """Parse only the Boolean grammar emitted by Azure's delegation template."""
    expression = expression.strip()
    if not expression or expression.count("(") != expression.count(")"):
        raise ValueError("unsupported condition")
    for operator in ("or", "and"):
        depth = 0
        start = 0
        parts = []
        for match in re.finditer(r"\(|\)|\b(?:and|or)\b", expression, re.IGNORECASE):
            token = match[0].lower()
            if token == "(":
                depth += 1
            elif token == ")":
                depth -= 1
                if depth < 0:
                    raise ValueError("unbalanced condition")
            elif depth == 0 and token == operator:
                parts.append(condition_tree(expression[start:match.start()]))
                start = match.end()
        if parts:
            parts.append(condition_tree(expression[start:]))
            return operator, frozenset(parts)
    if expression.startswith("(") and expression.endswith(")"):
        return condition_tree(expression[1:-1])
    atom = re.sub(r"\s+", "", expression).lower()
    negation = re.fullmatch(r"!\(?(actionmatches\{'[^']+'\})\)?", atom)
    if negation:
        return "not", negation[1]
    attribute = re.fullmatch(
        r"@(request|resource)\[microsoft\.authorization/roleassignments:(roledefinitionid|principaltype)\](.*)",
        atom,
    )
    if attribute:
        source, field, predicate = attribute.groups()
        if field == "roledefinitionid":
            values = re.fullmatch(r"foranyofanyvalues:guidequals\{([0-9a-f,-]+)\}", predicate)
            if values:
                return source, field, frozenset(values[1].split(","))
        elif predicate in ("stringequalsignorecase'serviceprincipal'",
                           "foranyofanyvalues:stringequalsignorecase{'serviceprincipal'}"):
            return source, field, "serviceprincipal"
    raise ValueError("unsupported condition")


def verify_condition(condition):
    roles = frozenset(ROLES.values())

    def gate(action, source):
        return "or", frozenset({
            ("not", f"actionmatches{{'{action.lower()}'}}"),
            ("and", frozenset({(source, "roledefinitionid", roles), (source, "principaltype", "serviceprincipal")})),
        })

    write = gate(WRITE, "request")
    delete = gate(DELETE, "resource")
    deny_delete = ("not", f"actionmatches{{'{DELETE.lower()}'}}")
    try:
        tree = condition_tree(condition or "")
    except ValueError:
        return False
    return tree in (("and", frozenset({write, delete})), ("and", frozenset({write, deny_delete})))


def covers_write(permission):
    def matches(pattern):
        return fnmatchcase(WRITE.lower(), pattern.lower())

    return any(map(matches, permission["actions"])) and not any(map(matches, permission.get("notActions", [])))


def targets(group, prefix):
    registry = f"{group}/providers/Microsoft.ContainerRegistry/registries/{prefix}acr"
    containers = f"{group}/providers/Microsoft.Storage/storageAccounts/{prefix}artifacts/blobServices/default/containers"
    results = [(registry, f"registry_pull[{name}]", "registry_reader") for name in ("api", "migration", "web")]
    results.append((registry, "registry_push", "registry_writer"))
    results.extend((f"{group}/providers/Microsoft.KeyVault/vaults/{prefix}-{name}-kv",
                    f"runtime_secrets[{name}]", "vault_reader") for name in ("api", "migration"))
    results.extend([
        (f"{containers}/quarantine", "publisher_quarantine", "blob_reader"),
        (f"{containers}/published", "publisher_published", "blob_writer"),
        (f"{containers}/published", "api_published", "blob_reader"),
    ])
    return results


def main():
    account_script = Path(__file__).with_name("check-infrastructure-azure-account.py")
    subscription, principal = runpy.run_path(str(account_script))["authenticated_account"]()
    if principal != EXPECTED_PRINCIPAL or os.environ.get("TF_VAR_deployment_principal_id", "").lower() != principal:
        raise SystemExit("The OIDC object ID does not match the expected principal and repository configuration.")
    group_name = os.environ["TF_VAR_resource_group"]
    prefix = os.environ["TF_VAR_name_prefix"]
    if group_name != "engineerings-product-platform-rg" or not re.fullmatch(r"[a-z][a-z0-9]{5,10}", prefix):
        raise SystemExit("Unexpected resource group or invalid foundation naming prefix.")
    group = f"/subscriptions/{subscription}/resourceGroups/{group_name}"

    requests = targets(group, prefix)
    for scope in dict.fromkeys([group, *(scope for scope, _, _ in requests)]):
        origin = f"atScope() and assignedTo('{principal}')"
        assignments = [row["properties"] for row in arm_pages(scope, "roleAssignments", origin)]
        admins = [item for item in assignments
                  if item["scope"].lower() == group.lower() and item["principalId"].lower() == principal
                  and item["principalType"].lower() == "serviceprincipal"
                  and item["roleDefinitionId"].lower().endswith(f"/{ADMIN}")]
        if len(admins) != 1 or admins[0].get("conditionVersion") != "2.0" or not verify_condition(admins[0].get("condition")):
            raise SystemExit(f"Inconclusive: expected a single exact five-role ServicePrincipal delegation at {public_scope(scope)}.")
        permissions = list(arm_pages(scope, "permissions"))
        if not any(map(covers_write, permissions)):
            raise SystemExit(f"ARM did not report {WRITE} at {public_scope(scope)}.")

        for row in arm_pages(scope, "denyAssignments", "atScope()"):
            info = row["properties"]
            if info.get("doNotApplyToChildScopes") and info["scope"].lower() != scope.lower():
                continue
            if any(covers_write(entry) for entry in info["permissions"]):
                raise SystemExit(f"Inconclusive: a potentially applicable role-assignment write deny exists at {public_scope(scope)}.")
        direct = sum(item["principalId"].lower() == principal for item in assignments)
        inherited = sum(item["scope"].lower() != scope.lower() for item in assignments)
        group_grants = sum(item["principalType"].lower() == "group" for item in assignments)
        print(f"{public_scope(scope)}: caller reports write; checked {direct} direct-principal grants, "
              f"{inherited} inherited grants and {group_grants} group-derived grants. No covering deny found.")
        for item in assignments:
            role_id = item["roleDefinitionId"].rsplit("/", 1)[-1]
            if re.fullmatch(r"[0-9a-fA-F-]{36}", role_id):
                relationship = "direct principal" if item["principalId"].lower() == principal else "group-derived"
                conditioned = bool(item.get("condition"))
                print(f"  {relationship} role {role_id} at {public_scope(item['scope'])}; conditioned={conditioned}")

    for scope, address, role in requests:
        print(f"Verified {address}: {ROLES[role]}, ServicePrincipal, {public_scope(scope)}")
    print("ARM read-only evidence covers all nine requests. No role assignment was attempted.")


if __name__ == "__main__":
    try:
        main()
    except (KeyError, TypeError, ValueError, subprocess.SubprocessError):
        raise SystemExit("Inconclusive: Azure returned unexpected authorization metadata.") from None
