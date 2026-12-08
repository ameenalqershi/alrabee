"""Regression guard for the repository's explicit, consistently indented CI event blocks."""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
NAMES = (
    "backend-alert-delivery", "backend-ci", "backend-compose", "backend-contracts",
    "backend-cv-scanner", "backend-quality", "backend-schema", "backend-smtp",
    "backend-worker-alerts",
)


def event_block(source, event):
    match = re.search(r"(?m)^  " + re.escape(event) + r":\s*\n((?:    [^\n]*\n)*)", source)
    if not match:
        raise AssertionError(f"Missing explicit event: {event}")
    return match.group(1)


class WorkflowTriggerTests(unittest.TestCase):
    def test_backend_push_main_only_preserves_matching_pr_paths(self):
        for name in NAMES:
            with self.subTest(workflow=name):
                source = (ROOT / ".github/workflows" / (name + ".yml")).read_text()
                push = event_block(source, "push")
                pr = event_block(source, "pull_request")
                self.assertEqual(push.splitlines()[0], "    branches: [main]")
                self.assertEqual("\n".join(push.splitlines()[1:]).strip(), pr.strip())
                self.assertRegex(pr, r"(?m)^    paths:")
                self.assertRegex(source, r"(?m)^  workflow_dispatch:\s*$")

    def test_long_soak_stays_opt_in(self):
        source = (ROOT / ".github/workflows/backend-soak.yml").read_text()
        self.assertNotRegex(source, r"(?m)^  push:")
        self.assertRegex(source, r"(?m)^  pull_request:")
        self.assertIn("options: ['60', '900', '3600']", source)
        self.assertIn("inputs.duration || '60'", source)


if __name__ == "__main__":
    unittest.main()
