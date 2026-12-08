import copy
from pathlib import Path
import tempfile
import unittest

from release_evidence import REPO, select_run, verify_jobs, verify_soak


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        self.sha = "a" * 40
        self.run = {"head_sha": self.sha, "head_branch": "main", "event": "push",
                    "head_repository": {"full_name": REPO}, "run_number": 1, "run_attempt": 1,
                    "status": "completed", "conclusion": "success"}

    def test_exact_success(self):
        self.assertEqual(self.run, select_run([self.run], self.sha))

    def test_wrong_revision_branch_event_or_repo(self):
        for k, v in [("head_sha", "b"*40), ("head_branch", "feature/test"), ("event", "pull_request"),
                     ("head_repository", {"full_name": "other/alrabee"})]:
            with self.subTest(k=k), self.assertRaises(ValueError):
                select_run([dict(self.run, **{k: v})], self.sha)

    def test_latest_failure_or_pending_overrides_old_success(self):
        for status, conclusion in [("completed", "failure"), ("in_progress", None), ("completed", "cancelled")]:
            newer = dict(self.run, run_number=2, status=status, conclusion=conclusion)
            with self.assertRaises(ValueError):
                select_run([self.run, newer], self.sha)
        with self.assertRaises(ValueError):
            select_run([self.run, dict(self.run, run_attempt=2, conclusion="failure")], self.sha)

    def test_jobs_must_all_succeed(self):
        jobs = [{"name": k, "status": "completed", "conclusion": "success"} for k in ("linux", "windows")]
        verify_jobs(jobs, {"linux", "windows"})
        for candidate in [jobs[:1], jobs + jobs[:1], [jobs[0], dict(jobs[1], conclusion="skipped")]]:
            with self.assertRaises(ValueError):
                verify_jobs(candidate, {"linux", "windows"})

    def test_hour_receipt(self):
        valid = "QA05_SOAK durationSeconds=3600.91 waves=3603 concurrency=16 requests=461184 unexpected=0 bookmarkRows=0 duplicateApplications=0"
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "persistence.trx"
            def write(receipt, passed="1"):
                path.write_text(f'<TestRun><ResultSummary><Counters total="1" passed="{passed}"/></ResultSummary><StdOut>{receipt}</StdOut></TestRun>')
            write(valid)
            self.assertEqual("461184", verify_soak(path)["requests"])
            for bad in (valid.replace("3600.91", "60.1"), valid.replace("3600.91", "inf"),
                        valid.replace("unexpected=0", "unexpected=1"), valid.replace("461184", "1"),
                        valid.replace("bookmarkRows=0", "bookmarkRows=1"), valid + " requests=461184",
                        valid.replace("duplicateApplications=0", "duplicateApplications=1"), ""):
                write(bad)
                with self.assertRaises(ValueError):
                    verify_soak(path)
            write(valid, "0")
            with self.assertRaises(ValueError):
                verify_soak(path)


if __name__ == "__main__":
    unittest.main()
