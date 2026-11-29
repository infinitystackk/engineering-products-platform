"""Compare approved production claims without logging the bearer token."""
import base64
import json
import os
from urllib.parse import parse_qsl, urlencode, urlsplit, urlunsplit
from urllib.request import Request, urlopen

audience = "api://AzureADTokenExchange"
endpoint = urlsplit(os.environ["ACTIONS_ID_TOKEN_REQUEST_URL"])
query = [(key, value) for key, value in parse_qsl(endpoint.query) if key != "audience"]
query.append(("audience", audience))
request = Request(
    urlunsplit(endpoint._replace(query=urlencode(query))),
    headers={"Authorization": f"Bearer {os.environ['ACTIONS_ID_TOKEN_REQUEST_TOKEN']}"},
)
with urlopen(request, timeout=15) as response:
    payload = json.load(response)["value"].split(".")[1]
claims = json.loads(base64.urlsafe_b64decode(payload + "=" * (-len(payload) % 4)))
required = {
    "iss": "https://token.actions.githubusercontent.com",
    "aud": audience,
    "repository_id": "1448161197",
    "ref": "refs/heads/main",
}
if os.environ.get("OIDC_CONTEXT") == "main-infrastructure":
    required["repository_owner_id"] = "72733112"
    required["event_name"] = "workflow_dispatch"
    required["workflow_ref"] = (
        "Ravi-kumar532/engineering-products-platform/.github/workflows/"
        "azure-infrastructure.yml@refs/heads/main"
    )
    if "environment" in claims:
        raise SystemExit("Expected branch-bound OIDC without an environment.")
else:
    required["repository_owner_id"] = "359810055"
    required["environment"] = "production"
if any(claims.get(key) != value for key, value in required.items()):
    raise SystemExit("Unexpected issuer, audience, repository, environment or ref.")
# This comparison guards configuration drift. azure/login performs the signed exchange.
if os.environ.get("OIDC_QUIET") != "1":
    print(json.dumps({key: claims.get(key) for key in ("iss", "aud", "sub")}))
expected_subject = os.environ.get("EXPECTED_AZURE_OIDC_SUBJECT")
if not expected_subject or claims.get("sub") != expected_subject:
    raise SystemExit("OIDC subject does not match the approved Entra credential.")
