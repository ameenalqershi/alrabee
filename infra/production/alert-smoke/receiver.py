"""Disposable synthetic readiness target and webhook receiver. Never a production listener."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import json
import time

ROOT = Path("/tmp")
class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path != "/health/ready":
            self.send_error(404)
            return
        self.send_response(200 if (ROOT / "healthy").exists() else 503)
        self.end_headers()

    def do_POST(self):
        if self.path != "/webhook":
            self.send_error(404)
            return
        length = int(self.headers.get("Content-Length", "0"))
        if not 0 < length <= 65536:
            self.send_error(400)
            return
        data = json.loads(self.rfile.read(length))
        for alert in data.get("alerts", []):
            labels = alert.get("labels", {})
            if (labels.get("alertname") == "AlRabeeReadinessFailed"
                    and labels.get("job") == "alrabee-readiness"
                    and labels.get("severity") == "critical"
                    and labels.get("instance") == "http://receiver:8080/health/ready"):
                status = alert.get("status")
                if status in ("firing", "resolved"):
                    with (ROOT / "receipts.jsonl").open("a") as out:
                        out.write(json.dumps({"status": status, "received_at": time.time()}) + "\n")
        self.send_response(204)
        self.end_headers()

    def log_message(self, *_):
        pass

ThreadingHTTPServer(("0.0.0.0", 8080), Handler).serve_forever()
