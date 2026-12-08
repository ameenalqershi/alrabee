"""Local HTTP contract tests for the synthetic alert receiver."""
import copy
import http.client
import json
import tempfile
import threading
import unittest
from pathlib import Path

import receiver


class ReceiverTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        receiver.RECEIPTS = Path(self.temp.name) / "receipts.jsonl"
        self.server = receiver.HTTPServer(("127.0.0.1", 0), receiver.Handler)
        self.thread = threading.Thread(target=self.server.serve_forever)
        self.thread.start()
        self.addCleanup(self.stop)
        self.alert = {
            "labels": {"alertname": "AlRabeeWorkerFailure", "worker": "job-expiration", "severity": "warning"},
            "status": "firing",
            "startsAt": "2026-01-01T00:00:00Z"
        }

    def stop(self):
        self.server.shutdown()
        self.thread.join()
        self.server.server_close()

    def post(self, alerts, path="/webhook"):
        connection = http.client.HTTPConnection("127.0.0.1", self.server.server_port, timeout=3)
        try:
            connection.request("POST", path, json.dumps({"alerts": alerts}), {"Content-Type": "application/json"})
            response = connection.getresponse()
            response.read()
            return response.status
        finally:
            connection.close()

    def test_matching_firing_and_resolution(self):
        self.assertEqual(204, self.post([self.alert]))
        resolved = copy.deepcopy(self.alert)
        resolved["status"] = "resolved"
        self.assertEqual(204, self.post([resolved]))
        rows = [json.loads(line) for line in receiver.RECEIPTS.read_text().splitlines()]
        self.assertEqual(["firing", "resolved"], [r["status"] for r in rows])
        self.assertEqual(rows[0]["startsAt"], rows[1]["startsAt"])
        self.assertLessEqual(rows[0]["time"], rows[1]["time"])

    def test_unrelated_labels_rejected(self):
        for field in ("alertname", "worker", "severity"):
            wrong = copy.deepcopy(self.alert)
            wrong["labels"][field] = "unexpected"
            self.assertEqual(400, self.post([wrong]))
        self.assertFalse(receiver.RECEIPTS.exists())

    def test_invalid_batch_cannot_publish_partial_receipt(self):
        wrong = copy.deepcopy(self.alert)
        wrong["status"] = "unexpected"
        self.assertEqual(400, self.post([self.alert, wrong]))
        self.assertEqual(400, self.post([]))
        self.assertFalse(receiver.RECEIPTS.exists())

    def test_unknown_path(self):
        self.assertEqual(404, self.post([self.alert], "/wrong"))
        self.assertFalse(receiver.RECEIPTS.exists())


if __name__ == "__main__":
    unittest.main()
