"""Read-only exact-main backend CI evidence gate; never deploys or approves release."""
import argparse
import json
import math
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

REPO = "ameenalqershi/alrabee"
WORKFLOWS = {
    "repository-foundation.yml": {"foundation"},
    "backend-ci.yml": {"build-test (ubuntu-latest)", "build-test (windows-latest)"},
    "backend-quality.yml": {"security", "coverage"},
    "backend-contracts.yml": {"generate"},
    "backend-schema.yml": {"schema"},
    "backend-compose.yml": {"compose-smoke"},
    "backend-smtp.yml": {"smtp"},
    "backend-cv-scanner.yml": {"scanner"},
    "backend-alert-delivery.yml": {"alert-delivery"},
    "backend-worker-alerts.yml": {"worker-alert"},
    "backend-soak.yml": {"sustained"},
}


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def api(path):
    return json.loads(subprocess.run(["gh", "api", "--method", "GET", path],
                                    check=True, capture_output=True, text=True, timeout=60).stdout)


def select_run(runs, sha):
    candidates = [r for r in runs if r.get("head_sha") == sha and r.get("head_branch") == "main"
                  and r.get("event") in ("push", "workflow_dispatch")
                  and (r.get("head_repository") or {}).get("full_name", "").lower() == REPO.lower()]
    require(candidates, "no exact-main push/manual run")
    run = max(candidates, key=lambda r: (r["run_number"], r["run_attempt"]))
    require(run.get("status") == "completed" and run.get("conclusion") == "success",
            "latest exact-main run is not successful")
    return run


def verify_jobs(jobs, expected):
    require(len(jobs) == len(expected) and {j["name"] for j in jobs} == expected,
            "required job set differs")
    require(all(j.get("status") == "completed" and j.get("conclusion") == "success" for j in jobs),
            "required job not successful")


def verify_soak(path):
    require(path.is_file() and path.stat().st_size <= 32 * 1024 * 1024, "TRX missing or too large")
    root = ET.parse(path).getroot()
    counters = root.findall(".//{*}ResultSummary/{*}Counters")
    require(len(counters) == 1 and counters[0].get("total") == "1" and counters[0].get("passed") == "1",
            "real persistence suite did not pass")
    lines = [line.strip() for e in root.iter() if e.tag.endswith("StdOut") and e.text
             for line in e.text.splitlines() if line.strip().startswith("QA05_SOAK ")]
    require(len(lines) == 1, "exactly one sustained test receipt required")
    pairs = [x.split("=", 1) for x in lines[0].split()[1:]]
    require(all(len(x) == 2 for x in pairs), "malformed sustained receipt")
    values = dict(pairs)
    require(len(values) == len(pairs), "duplicate sustained fields")
    for key in ("durationSeconds", "requests", "waves", "concurrency", "unexpected", "bookmarkRows", "duplicateApplications"):
        require(key in values, "missing sustained field")
    duration = float(values["durationSeconds"])
    require(math.isfinite(duration) and 3600 <= duration <= 3660, "one-hour sustained result required")
    require(int(values["concurrency"]) == 16 and int(values["waves"]) > 0
            and int(values["requests"]) == int(values["waves"]) * 128, "unexpected sustained workload")
    require(all(int(values[k]) == 0 for k in ("unexpected", "bookmarkRows", "duplicateApplications")),
            "sustained invariants failed")
    return values


def current_main():
    return api(f"repos/{REPO}/git/ref/heads/main")["object"]["sha"]


def collect(sha):
    require(re.fullmatch(r"[0-9a-f]{40}", sha), "full lowercase commit SHA required")
    require(current_main() == sha, "candidate is not current main")
    report = {"repository": REPO, "candidate": sha, "scope": "automated backend evidence only", "workflows": {}}
    for name, expected in WORKFLOWS.items():
        result = {}
        try:
            prefix = f"repos/{REPO}/actions"
            runs = api(f"{prefix}/workflows/{name}/runs?head_sha={sha}&branch=main&per_page=100")
            require(runs["total_count"] <= 100, "run pagination requires operator review")
            run = select_run(runs["workflow_runs"], sha)
            run_id, attempt = int(run["id"]), int(run["run_attempt"])
            result.update(runId=run_id, attempt=attempt)
            jobs = api(f"{prefix}/runs/{run_id}/attempts/{attempt}/jobs?per_page=100")
            require(jobs["total_count"] <= 100, "job pagination requires operator review")
            verify_jobs(jobs["jobs"], expected)
            if name == "backend-soak.yml":
                # Artifacts are run-scoped, not attempt-scoped. Require an initial
                # successful run to avoid accidentally accepting an earlier attempt.
                require(attempt == 1, "dispatch a fresh one-hour run instead of rerunning an old run")
                with tempfile.TemporaryDirectory() as tmp:
                    subprocess.run(["gh", "run", "download", str(run_id), "-R", REPO,
                                    "-n", "sustained-load-evidence", "-D", tmp],
                                   check=True, capture_output=True, timeout=120)
                    result["soak"] = verify_soak(Path(tmp) / "persistence.trx")
            result["status"] = "pass"
        except (ValueError, KeyError, TypeError, OSError, subprocess.SubprocessError, ET.ParseError) as exc:
            result["status"] = "blocked"
            result["reason"] = str(exc) if type(exc) is ValueError else "evidence missing or unreadable"
        report["workflows"][name] = result
    report["mainUnchanged"] = current_main() == sha
    report["automatedEvidencePassed"] = report["mainUnchanged"] and all(
        x["status"] == "pass" for x in report["workflows"].values())
    report["productionApproval"] = False
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sha", required=True)
    args = parser.parse_args()
    try:
        report = collect(args.sha)
    except (ValueError, OSError, KeyError, subprocess.SubprocessError) as exc:
        print("Release evidence blocked: " + (str(exc) if type(exc) is ValueError else "GitHub evidence unavailable"), file=sys.stderr)
        return 1
    print(json.dumps(report, indent=2))
    return 0 if report["automatedEvidencePassed"] else 1


if __name__ == "__main__":
    sys.exit(main())
