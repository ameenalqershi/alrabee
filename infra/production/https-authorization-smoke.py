"""Bounded anonymous authorization regression for the disposable localhost HTTPS CI host."""
import http.client
import json
from pathlib import Path
import re
import ssl
import sys

CONTRACT = Path(__file__).resolve().parents[2] / "contracts/openapi/v1.json"
PUBLIC = frozenset({
    "GetServiceInfo", "RegisterAccount", "ConfirmEmail", "ResendVerification",
    "LoginPublicAccount", "RefreshPublicSession", "RequestPasswordRecovery",
    "CompletePasswordRecovery", "GetWebSessionCsrf", "LoginWebSession",
    "RefreshWebSession", "LogoutWebSession", "LoginStaff", "GetStaffWebCsrf",
    "LoginStaffWeb", "LogoutStaffWeb", "SearchPublicJobs", "ReadPublicJob",
    "ListPublicOrganizations", "ReadPublicOrganization",
})
METHODS = frozenset({"get", "post", "put", "patch", "delete"})
SYNTHETIC_ID = "11111111-1111-4111-8111-111111111111"
HEADERS = {"Cache-Control": "no-store", "Strict-Transport-Security": "max-age=31536000",
           "X-Content-Type-Options": "nosniff", "X-Frame-Options": "DENY", "Referrer-Policy": "no-referrer"}


def operations(contract):
    rows = []
    names = set()
    public = set()
    for path, verbs in contract["paths"].items():
        if not path.startswith("/api/v1/") or "?" in path or "#" in path:
            raise ValueError("Unexpected contract path")
        for verb, operation in verbs.items():
            if verb not in METHODS:
                continue
            name = operation["operationId"]
            if name in names:
                raise ValueError("Duplicate operation identifier")
            names.add(name)
            security = operation.get("security", [])
            if not security:
                public.add(name)
                continue
            if any(not requirement for requirement in security) or name in PUBLIC:
                raise ValueError("Unexpected anonymous contract alternative")
            route = re.sub(r"\{[^}]+\}", SYNTHETIC_ID, path)
            if "{" in route or "}" in route:
                raise ValueError("Unresolved synthetic route")
            rows.append((verb.upper(), route, name))
    if public != PUBLIC or len(names) != 202 or len(rows) != 182:
        raise ValueError("Contract inventory changed; review expected public/private operations")
    return sorted(rows)


def check_response(response, expected, name):
    body = response.read(65537)
    if len(body) > 65536 or response.status != expected:
        raise AssertionError(f"{name}: expected {expected}, got {response.status}")
    for header, value in HEADERS.items():
        if response.getheader(header) != value:
            raise AssertionError(f"{name}: missing or unexpected {header}")
    if response.getheader("Location") or response.getheader("Set-Cookie"):
        raise AssertionError(f"{name}: unexpected redirect or session cookie")


def run(port, ca_file):
    context = ssl.create_default_context(cafile=ca_file)
    rows = operations(json.loads(CONTRACT.read_text()))
    for method, route, name in rows:
        headers = {"Accept": "application/json", "Connection": "close"}
        body = None
        if (name.startswith("Upload") or name.startswith("Replace")) and name.endswith("CandidateCv"):
            body = b"%PDF-1.7 synthetic"
            headers["Content-Type"] = "application/pdf"
        elif method in {"POST", "PUT", "PATCH"}:
            body = b"{}"
            headers["Content-Type"] = "application/json"
        connection = http.client.HTTPSConnection("localhost", port, timeout=8, context=context)
        try:
            connection.request(method, route, body=body, headers=headers)
            check_response(connection.getresponse(), 401, name)
        finally:
            connection.close()
    print(f"QA04_HTTPS_AUTHORIZATION protected={len(rows)} public={len(PUBLIC)} unexpected=0 verifiedTls=true")


if __name__ == "__main__":
    run(int(sys.argv[1]), sys.argv[2])
