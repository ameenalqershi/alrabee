import tempfile
import unittest
from pathlib import Path
from coverage_gate import collect, summarize


def fixture(path, records):
    classes = "".join(
        f'<class filename="{file}"><lines><line number="{number}" hits="{hits}"/></lines></class>'
        for file, number, hits in records
    )
    path.write_text("<coverage><packages><package><classes>" + classes + "</classes></package></packages></coverage>")


class CoverageGateTests(unittest.TestCase):
    def test_union_does_not_double_count_and_excludes_migrations(self):
        with tempfile.TemporaryDirectory() as directory:
            a, b = (Path(directory) / name for name in ("a.xml", "b.xml"))
            fixture(a, [(f"AlRabee.{m}/File.cs", 1, 0) for m in ("Domain", "Application", "Infrastructure", "Api")])
            fixture(b, [("src/AlRabee.Domain/File.cs", 1, 1), ("src/AlRabee.Api/File.cs", 1, 1),
                        ("AlRabee.Infrastructure/Persistence/Migrations/Old.cs", 1, 0)])
            lines, excluded = collect([a, b])
            self.assertEqual({"covered": 2, "total": 4, "percent": 50.0}, summarize(lines))
            self.assertEqual(1, len(excluded))

    def test_missing_modules_fail_closed(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "a.xml"
            fixture(path, [("AlRabee.Domain/File.cs", 1, 1)])
            with self.assertRaisesRegex(ValueError, "Missing coverage modules"):
                collect([path])

    def test_empty_report_fails_closed(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "a.xml"
            fixture(path, [])
            with self.assertRaisesRegex(ValueError, "No executable"):
                collect([path])


if __name__ == "__main__":
    unittest.main()

