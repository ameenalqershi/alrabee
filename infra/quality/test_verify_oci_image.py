import hashlib
import io
import json
from pathlib import Path
import tarfile
import tempfile
import unittest

from verify_oci_image import verify, MANIFEST, CONFIG


class OciTests(unittest.TestCase):
    revision = "a" * 40

    def fixture(self, *, revision=None, user="app", corrupt=False, extra=False,
                duplicate=False, platform="amd64", multiple=False, wrong_size=False):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        files = {"oci-layout": b'{"imageLayoutVersion":"1.0.0"}'}

        def blob(value, kind):
            data = value if isinstance(value, bytes) else json.dumps(value).encode()
            digest = hashlib.sha256(data).hexdigest()
            files["blobs/sha256/" + digest] = data
            return {"mediaType": kind, "digest": "sha256:" + digest, "size": len(data)}

        layer = blob(b"synthetic layer", "application/vnd.oci.image.layer.v1.tar")
        cfg = blob({"os": "linux", "architecture": platform,
                    "rootfs": {"type": "layers", "diff_ids": [layer["digest"]]},
                    "config": {"User": user, "Entrypoint": ["dotnet", "AlRabee.Api.dll"],
                               "Labels": {"org.opencontainers.image.revision": revision or self.revision}}}, CONFIG)
        manifest = blob({"schemaVersion": 2, "mediaType": MANIFEST,
                         "config": cfg, "layers": [layer]}, MANIFEST)
        manifest["platform"] = {"os": "linux", "architecture": platform}
        if wrong_size:
            manifest["size"] += 1
        files["index.json"] = json.dumps({"schemaVersion": 2, "manifests": [manifest] * (2 if multiple else 1)}).encode()
        if corrupt:
            files["blobs/sha256/" + layer["digest"].split(":")[1]] = b"x" * layer["size"]
        if extra:
            files["secret.txt"] = b"synthetic"
        path = Path(directory.name) / "image.tar"
        with tarfile.open(path, "w") as tar:
            for name, data in files.items():
                info = tarfile.TarInfo(name)
                info.size = len(data)
                tar.addfile(info, io.BytesIO(data))
            if duplicate:
                data = files["index.json"]
                info = tarfile.TarInfo("index.json")
                info.size = len(data)
                tar.addfile(info, io.BytesIO(data))
        return path

    def test_valid(self):
        result = verify(self.fixture(), self.revision)
        self.assertEqual(3, result["verifiedBlobs"])
        self.assertFalse(result["productionApproval"])
        self.assertFalse(result["registryPublished"])

    def test_bad_digest(self):
        with self.assertRaisesRegex(ValueError, "digest"):
            verify(self.fixture(corrupt=True), self.revision)

    def test_wrong_revision(self):
        with self.assertRaisesRegex(ValueError, "revision"):
            verify(self.fixture(revision="b" * 40), self.revision)

    def test_root_user(self):
        with self.assertRaisesRegex(ValueError, "non-root"):
            verify(self.fixture(user="root"), self.revision)

    def test_wrong_platform(self):
        with self.assertRaisesRegex(ValueError, "platform"):
            verify(self.fixture(platform="arm64"), self.revision)

    def test_extra_entry(self):
        with self.assertRaisesRegex(ValueError, "entry"):
            verify(self.fixture(extra=True), self.revision)

    def test_duplicate_entry(self):
        with self.assertRaisesRegex(ValueError, "duplicate"):
            verify(self.fixture(duplicate=True), self.revision)

    def test_multiple_manifests(self):
        with self.assertRaisesRegex(ValueError, "one image"):
            verify(self.fixture(multiple=True), self.revision)

    def test_wrong_size(self):
        with self.assertRaisesRegex(ValueError, "size"):
            verify(self.fixture(wrong_size=True), self.revision)


if __name__ == "__main__":
    unittest.main()
