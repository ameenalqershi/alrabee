"""Synthetic local receiver for exact worker alert receipts, not a production endpoint."""
import json
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path

RECEIPTS = Path("/tmp/worker-receipts.jsonl")


class Handler(BaseHTTPRequestHandler):
    def do_POST(self):
        if self.path != "/webhook":
            self.send_error(404)
            return
        try:
            length = int(self.headers.get("Content-Length", "0"))
            if not 0 < length <= 65536:
                raise ValueError()
            data = json.loads(self.rfile.read(length))
            rows = []
            if not isinstance(data["alerts"], list) or not data["alerts"]:
                raise ValueError()
            for alert in data["alerts"]:
                labels = alert["labels"]
                if (labels.get("alertname") != "AlRabeeWorkerFailure"
                        or labels.get("worker") != "job-expiration"
                        or labels.get("severity") != "warning"
                        or alert["status"] not in ("firing", "resolved")):
                    raise ValueError()
                if not isinstance(alert["startsAt"], str) or not alert["startsAt"]:
                    raise ValueError()
                rows.append({"status": alert["status"], "time": time.time(), "startsAt": alert["startsAt"]})
            with RECEIPTS.open("a") as output:
                output.writelines(json.dumps(row) + "\n" for row in rows)
            self.send_response(204)
            self.end_headers()
        except (ValueError, KeyError, TypeError, AttributeError):
            self.send_error(400)

    def log_message(self, *_):
        pass


if __name__ == "__main__":
    HTTPServer(("0.0.0.0", 8080), Handler).serve_forever()
