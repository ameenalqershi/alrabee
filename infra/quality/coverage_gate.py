"""Merge line coverage across test suites. CI tooling only, not application runtime."""
import argparse
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

MODULE = re.compile(r"(?:^|/)(AlRabee\.(?:Domain|Application|Infrastructure|Api))/(.+\.cs)$")
EXPECTED = {"AlRabee.Domain", "AlRabee.Application", "AlRabee.Infrastructure", "AlRabee.Api"}


def collect(reports):
    lines = {}
    excluded = set()
    for report in reports:
        for node in ET.parse(report).findall(".//class"):
            filename = node.attrib.get("filename", "").replace("\\", "/")
            match = MODULE.search(filename)
            if not match:
                continue
            module, relative = match.groups()
            file = module + "/" + relative
            if "/Migrations/" in file or "/obj/" in file or relative.endswith((".g.cs", ".g.i.cs", ".generated.cs", ".AssemblyInfo.cs")):
                excluded.add(file)
                continue
            for line in node.findall("./lines/line"):
                key = (file, int(line.attrib["number"]))
                lines[key] = lines.get(key, False) or int(line.attrib["hits"]) > 0
    if not lines:
        raise ValueError("No executable application source lines found")
    modules = {key[0].split("/", 1)[0] for key in lines}
    if modules != EXPECTED:
        raise ValueError("Missing coverage modules: " + ", ".join(sorted(EXPECTED - modules)))
    return lines, excluded


def summarize(lines):
    total = len(lines)
    covered = sum(lines.values())
    return {"covered": covered, "total": total, "percent": round(100 * covered / total, 2)}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--minimum", type=float, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if not 0 <= args.minimum <= 100:
        parser.error("minimum must be in [0, 100]")
    reports = sorted(args.directory.rglob("coverage.cobertura.xml"))
    if len(reports) < 4:
        raise ValueError("Expected at least four suite coverage reports (including PostgreSQL)")
    if not any("schema" in p.parts for p in reports):
        raise ValueError("Missing PostgreSQL schema coverage report")
    lines, excluded = collect(reports)
    report = summarize(lines)
    report["minimum"] = args.minimum
    report["reports"] = len(reports)
    report["excluded_files"] = sorted(excluded)
    report["modules"] = {m: summarize({k: v for k, v in lines.items() if k[0].startswith(m + "/")}) for m in sorted(EXPECTED)}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report, indent=2))
    return 0 if 100 * report["covered"] >= args.minimum * report["total"] else 1


if __name__ == "__main__":
    sys.exit(main())

