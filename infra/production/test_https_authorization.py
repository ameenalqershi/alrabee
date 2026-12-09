"""Regression of the inventory and response assertions; no network access."""
import copy
import json
import runpy
from pathlib import Path
import unittest

smoke = runpy.run_path(str(Path(__file__).with_name("https-authorization-smoke.py")))


class Response:
    def __init__(self, status=401, headers=None, body=b""):
        self.status = status
        self.headers = dict(smoke["HEADERS"] if headers is None else headers)
        self.body = body

    def read(self, size):
        return self.body[:size]

    def getheader(self, name):
        return self.headers.get(name)


class HttpsAuthorizationTests(unittest.TestCase):
    def setUp(self):
        self.contract = json.loads(smoke["CONTRACT"].read_text())

    def test_inventory_and_unique_routes(self):
        rows = smoke["operations"](self.contract)
        self.assertEqual(176, len(rows))
        self.assertEqual(176, len({(method, route) for method, route, _ in rows}))
        self.assertTrue(all("{" not in route and "}" not in route for _, route, _ in rows))

    def test_contract_cannot_silently_remove_protection(self):
        for change in ([], [{}]):
            with self.subTest(change=change):
                contract = copy.deepcopy(self.contract)
                operation = next(o for path in contract["paths"].values() for o in path.values()
                                 if isinstance(o, dict) and o.get("security"))
                operation["security"] = change
                with self.assertRaises(ValueError):
                    smoke["operations"](contract)

    def test_response_fails_closed(self):
        smoke["check_response"](Response(), 401, "synthetic")
        for status in (200, 302, 403, 500):
            with self.subTest(status=status), self.assertRaises(AssertionError):
                smoke["check_response"](Response(status=status), 401, "synthetic")
        for header in smoke["HEADERS"]:
            headers = dict(smoke["HEADERS"])
            del headers[header]
            with self.subTest(header=header), self.assertRaises(AssertionError):
                smoke["check_response"](Response(headers=headers), 401, "synthetic")
        for header in ("Location", "Set-Cookie"):
            headers = dict(smoke["HEADERS"], **{header: "synthetic"})
            with self.subTest(header=header), self.assertRaises(AssertionError):
                smoke["check_response"](Response(headers=headers), 401, "synthetic")
        with self.assertRaises(AssertionError):
            smoke["check_response"](Response(body=b"x" * 65537), 401, "synthetic")
