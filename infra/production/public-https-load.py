"""Bounded public HTTPS regression for the disposable loopback CI endpoint."""
import concurrent.futures
import http.client
import json
import math
import ssl
import sys
import time
import urllib.parse

VISIBLE = "85b0382f-3c8b-4e76-b2e2-8a56dceebcc3"
MISSING = "85b0382f-3c8b-4e76-b2e2-8a56dceebcc4"
REQUESTS = 240
CONCURRENCY = 8


def run(port, ca_file):
    context = ssl.create_default_context(cafile=ca_file)
    combined = [("q", "فريدبحثتجريبي"), ("city", "عَدَن"), ("city", "صنعاء"),
                ("workMode", "Remote"), ("workMode", "Hybrid"),
                ("employmentType", "FullTime"), ("employmentType", "PartTime"),
                ("category", "تقنية"), ("category", "تصميم"), ("experienceYears", 3), ("limit", 1)]
    routes = [
        ("/api/v1/jobs?" + urllib.parse.urlencode({"q": "فريدبحثتجريبي"}), 200, "rare"),
        ("/api/v1/jobs?" + urllib.parse.urlencode({"city": "عدن", "limit": 20}), 200, "broad"),
        ("/api/v1/jobs/" + VISIBLE, 200, "detail"),
        ("/api/v1/jobs/" + MISSING, 404, "missing"),
        ("/api/v1/jobs?" + urllib.parse.urlencode(combined), 200, "combined"),
        ("/api/v1/jobs?" + urllib.parse.urlencode([("city", "صنعاء"), ("workMode", "Remote")]), 200, "empty"),
        ("/api/v1/jobs?workMode=invalid", 400, "invalid"),
        ("/api/v1/jobs?workMode=Remote&beforeId=" + VISIBLE, 400, "invalid"),
    ]

    def request(index):
        path, expected, kind = routes[index % len(routes)]
        start = time.perf_counter()
        connection = http.client.HTTPSConnection("localhost", port, timeout=8, context=context)
        try:
            connection.request("GET", path, headers={"Accept": "application/json", "Connection": "close"})
            response = connection.getresponse()
            body = response.read(1_048_577)
            assert len(body) <= 1_048_576, "oversized synthetic response"
            assert response.status == expected, f"{kind}: expected {expected}, got {response.status}"
            assert "no-store" in response.getheader("Cache-Control", ""), f"{kind}: missing no-store"
            data = json.loads(body)
            if kind in ("rare", "combined"):
                assert [item["id"] for item in data["items"]] == [VISIBLE]
                item = data["items"][0]
                assert item["workMode"] == "Remote" and item["city"] == "عدن"
                assert data["next"] is None
                assert set(item) == {"id", "title", "city", "employmentType", "publishedAt",
                                     "expiresAt", "category", "minimumExperienceYears", "workMode"}
            elif kind == "empty":
                assert data["items"] == [] and data["next"] is None
            elif kind == "invalid":
                assert data["status"] == 400
            elif kind == "broad":
                assert len(data["items"]) == 20
                assert len({item["id"] for item in data["items"]}) == 20
                assert data["next"] is not None
            elif kind == "detail":
                assert data["id"] == VISIBLE and data["title"] == "فريدبحثتجريبي"
                assert data["structuredData"]["hiringOrganization"]["name"] == "Confidential"
                assert data["workMode"] == "Remote"
                assert data["structuredData"]["jobLocationType"] == "TELECOMMUTE"
                assert "jobLocation" not in data["structuredData"]
            else:
                assert data["status"] == 404
            return (time.perf_counter() - start) * 1000
        finally:
            connection.close()

    for index in range(len(routes)):
        request(index)
    start = time.perf_counter()
    with concurrent.futures.ThreadPoolExecutor(max_workers=CONCURRENCY) as pool:
        values = sorted(pool.map(request, range(REQUESTS)))
    duration = time.perf_counter() - start
    percentile = lambda p: values[math.ceil(p * len(values)) - 1]
    assert len(values) == REQUESTS
    assert percentile(.95) < 2000, "provisional HTTPS p95 regression threshold"
    print(f"QA05_HTTPS requests={len(values)} concurrency={CONCURRENCY} unexpected=0 "
          f"durationSeconds={duration:.3f} rps={len(values)/duration:.2f} "
          f"p50Ms={percentile(.5):.2f} p95Ms={percentile(.95):.2f} "
          f"p99Ms={percentile(.99):.2f} maxMs={values[-1]:.2f}")


if __name__ == "__main__":
    run(int(sys.argv[1]), sys.argv[2])
