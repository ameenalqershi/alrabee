#!/usr/bin/env python3
"""Mobile qualification gate. No credentials, no production data, no deployment.
Run from any working directory. Python 3.10+; Flutter SDK on PATH.
"""
import argparse
import datetime as dt
import hashlib
import json
import pathlib
import re
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
import uuid

MOBILE = pathlib.Path(__file__).resolve().parents[2]
REPO = MOBILE.parents[1]
PACKAGE = MOBILE / "packages/alrabee_design"
CONTRACT = REPO / "contracts/openapi/v1.json"

def require(condition, message):
    if not condition:
        raise ValueError(message)

def read_contract():
    raw = CONTRACT.read_bytes()
    return json.loads(raw), hashlib.sha256(raw).hexdigest()

def native_operations(spec):
    out = {}
    for path, methods in spec["paths"].items():
        if "/web/" in path or path.endswith("/web"):
            continue
        for verb, op in methods.items():
            if verb not in {"get", "post", "put", "patch", "delete"}:
                continue
            security = op.get("security", spec.get("security", []))
            schemes = {key for option in security for key in option}
            if not schemes <= {"publicBearer", "staffBearer"}:
                continue
            oid = op["operationId"]
            require(oid not in out, "Duplicate native operation ID")
            out[oid] = (verb.upper(), path)
    return out

def check_registry(spec, digest):
    source = (PACKAGE / "lib/integration/operations.g.dart").read_text(encoding="utf-8")
    require(digest in source.splitlines()[0], "OpenAPI revision differs: regenerate the Dart registry")
    pattern = r'"([^"]+)":\s*Operation\("([A-Z]+)",\s*"([^"]+)"'
    matches = re.findall(pattern, source)
    actual = {key: (verb, path) for key, verb, path in matches}
    require(len(actual) == len(matches), "Duplicate generated operation ID")
    require(actual == native_operations(spec), "Generated operation IDs, verbs or paths do not match native contract")
    for name in ("contract_test.dart", "live_binding_test.dart", "workflow_test.dart"):
        require((PACKAGE / "test" / name).is_file(), "Missing integration suite: " + name)
    return len(actual)

def validate(value, schema, spec):
    """Check the subset of OpenAPI used by public read responses. Fail closed."""
    if value is None and schema.get("nullable"):
        return
    if "$ref" in schema:
        ref = schema["$ref"]
        require(ref.startswith("#/components/schemas/"), "Unsupported schema reference")
        return validate(value, spec["components"]["schemas"][ref.rsplit("/", 1)[1]], spec)
    for part in schema.get("allOf", []):
        validate(value, part, spec)
    if "enum" in schema:
        require(value in schema["enum"], "Enum value violates contract")
    kind = schema.get("type")
    if kind == "object":
        require(isinstance(value, dict), "Expected object")
        require(set(schema.get("required", [])) <= value.keys(), "Required response field missing")
        for key, child in schema.get("properties", {}).items():
            if key in value:
                validate(value[key], child, spec)
    elif kind == "array":
        require(isinstance(value, list), "Expected array")
        require(len(value) <= schema.get("maxItems", len(value)), "Array exceeds contract limit")
        for item in value:
            validate(item, schema["items"], spec)
    elif kind == "string":
        require(isinstance(value, str), "Expected string")
        require(len(value) <= schema.get("maxLength", len(value)), "String exceeds contract limit")
        if schema.get("format") == "uuid":
            uuid.UUID(value)
        elif schema.get("format") == "date-time":
            require(dt.datetime.fromisoformat(value.replace("Z", "+00:00")).tzinfo is not None,
                    "Missing timestamp offset")
    elif kind == "integer":
        require(type(value) is int, "Expected integer")
        require(schema.get("minimum", value) <= value <= schema.get("maximum", value), "Integer out of range")
    elif kind == "boolean":
        require(type(value) is bool, "Expected boolean")
    elif kind is not None:
        raise ValueError("Unsupported schema type")

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None

def public_smoke(origin, spec):
    parsed = urllib.parse.urlsplit(origin)
    require(parsed.scheme == "https" and parsed.hostname and not parsed.username
            and not parsed.password and parsed.path in ("", "/")
            and not parsed.query and not parsed.fragment, "Supply an explicit HTTPS test origin")
    base = origin.rstrip("/")
    opener = urllib.request.build_opener(NoRedirect())
    routes = native_operations(spec)
    def get(oid, params=None, identifier=None):
        verb, path = routes[oid]
        require(verb == "GET", "Read-only smoke: non-GET operation refused")
        if identifier:
            path = path.replace("{id}", str(uuid.UUID(identifier)))
        url = base + path + ("?" + urllib.parse.urlencode(params, doseq=True) if params else "")
        req = urllib.request.Request(url, headers={"Accept": "application/json"})
        with opener.open(req, timeout=20) as response:
            require(response.status == 200, "Unexpected HTTP response")
            require(response.headers.get_content_type() == "application/json", "Expected JSON")
            payload = response.read(4 * 1024 * 1024 + 1)
            require(len(payload) <= 4 * 1024 * 1024, "Response exceeds smoke-test limit")
            return json.loads(payload)
    schemas = spec["components"]["schemas"]
    validate(get("GetServiceInfo"), schemas["ServiceResponse"], spec)
    page = get("SearchPublicJobs", {"limit": 1})
    validate(page, schemas["PublicJobPage"], spec)
    require(len(page["items"]) <= 1, "Search ignored limit")
    result = {"service": "pass", "public_search": "pass", "detail": "not_exercised_empty", "cursor": "not_exercised_no_next"}
    if page["items"]:
        job_id = page["items"][0]["id"]
        detail = get("ReadPublicJob", identifier=job_id)
        validate(detail, schemas["PublicJobDetailResponse"], spec)
        require(detail["id"] == job_id, "Detail ID mismatch")
        require(detail["structuredData"]["hiringOrganization"]["name"] == "Confidential",
                "Public employer identity must remain confidential")
        result["detail"] = "pass"
    if page["next"]:
        cursor = page["next"]
        next_page = get("SearchPublicJobs", {"limit": 1, "beforePublishedAt": cursor["publishedAt"], "beforeId": cursor["id"]})
        validate(next_page, schemas["PublicJobPage"], spec)
        require(len(next_page["items"]) <= 1, "Search ignored limit on next page")
        require(not ({j["id"] for j in page["items"]} & {j["id"] for j in next_page["items"]}),
                "Duplicate job across cursor pages")
        result["cursor"] = "pass"
    return result

def run_flutter(design_only, offline):
    targets = [MOBILE / role for role in ("candidate", "employer", "admin")]
    if not design_only:
        targets.insert(0, PACKAGE)
    results = {}
    for target in targets:
        name = target.name
        commands = [["flutter", "pub", "get", *(["--offline"] if offline else [])],
                    ["flutter", "analyze", "--no-pub"],
                    ["flutter", "test", "--no-pub", "--concurrency=1", "--reporter", "expanded"]]
        for cmd in commands:
            subprocess.run(cmd, cwd=target, check=True)
        results[name] = "pass"
    return results

def self_test():
    spec = {"paths": {"/api/v1/jobs": {"get": {"operationId": "Jobs"}},
                      "/api/v1/staff/web/jobs": {"get": {"operationId": "Web"}},
                      "/api/v1/jobs/{id}": {"get": {"operationId": "Detail"}},
                      "/api/v1/private": {"get": {"operationId": "Cookie", "security": [{"webCookie": []}]}}}}
    require(native_operations(spec) == {"Jobs": ("GET", "/api/v1/jobs"), "Detail": ("GET", "/api/v1/jobs/{id}")}, "Registry test failed")
    schema = {"type": "object", "required": ["items"], "properties": {"items": {"type": "array", "items": {"type": "integer"}}}}
    validate({"items": [1]}, schema, spec)
    for bad in ({}, {"items": [True]}, {"items": "wrong"}):
        try:
            validate(bad, schema, spec)
        except ValueError:
            continue
        raise ValueError("Invalid response was accepted")
    validate(None, {"nullable": True, "allOf": []}, spec)
    print("Self-test passed")

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--self-test", action="store_true")
    parser.add_argument("--design-only", action="store_true", help="Does not qualify API integration")
    parser.add_argument("--check-only", action="store_true", help="Only compare contract registry; do not run Flutter")
    parser.add_argument("--offline", action="store_true")
    parser.add_argument("--api-origin", help="Explicit approved test origin; public GET smoke only")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return
    spec, digest = read_contract()
    report = {"contract_sha256": digest, "mode": "design-only" if args.design_only else "integration",
              "flutter": "not_run", "live_backend": "not_run", "native_builds": "not_run",
              "authenticated_workflows": "not_run", "visual_approval": "not_run"}
    if not args.design_only:
        report["native_operations"] = check_registry(spec, digest)
    if not args.check_only:
        report["flutter"] = run_flutter(args.design_only, args.offline)
    if args.api_origin:
        report["live_backend"] = public_smoke(args.api_origin, spec)
    print(json.dumps(report, indent=2, ensure_ascii=False))

if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError, subprocess.CalledProcessError, KeyError) as exc:
        # Avoid printing server bodies, identifiers, URLs or other response data.
        print("Qualification failed: " + type(exc).__name__, file=sys.stderr)
        sys.exit(1)
