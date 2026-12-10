import os
from pathlib import Path
import tempfile
import unittest

from preflight import validate, SECRET_FILES, CERT_FILES


class PreflightTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.env = {
            "ALRABEE_IMAGE": "registry.example.invalid/alrabee@sha256:" + "a" * 64,
            "ALRABEE_ALLOWED_HOSTS": "staging.example.invalid",
            "ALRABEE_DB_HOST": "database.example.invalid",
            "ALRABEE_DB_NAME": "synthetic",
            "ALRABEE_DB_USER": "synthetic_runtime",
            "ALRABEE_NETWORK": "synthetic_network",
        }
        for name in ("SECRETS", "TLS", "STORAGE", "KEYS"):
            path = Path(self.temp.name).resolve() / name
            path.mkdir(mode=0o700)
            self.env[f"ALRABEE_{name}_PATH"] = str(path)
            for filename in (SECRET_FILES if name == "SECRETS" else CERT_FILES if name == "TLS" else ()):
                self.fixture_file(path / filename)

    def fixture_file(self, path):
        path.write_text("synthetic placeholder")
        path.chmod(0o600)

    def check(self):
        return validate(self.env, uid=os.getuid())

    def test_valid_offline_metadata(self):
        self.assertEqual([], self.check())

    def test_mutable_image_and_unsafe_exposure(self):
        self.env.update(ALRABEE_IMAGE="alrabee:latest", ALRABEE_ALLOWED_HOSTS="*", ALRABEE_BIND_ADDRESS="0.0.0.0")
        errors = self.check()
        for key in ("ALRABEE_IMAGE", "ALRABEE_ALLOWED_HOSTS", "ALRABEE_BIND_ADDRESS"):
            self.assertTrue(any(key in e for e in errors))

    def test_wrong_owner_and_open_permissions(self):
        path = Path(self.env["ALRABEE_SECRETS_PATH"]) / SECRET_FILES[0]
        path.chmod(0o644)
        self.assertTrue(any(SECRET_FILES[0] in e for e in self.check()))
        self.assertTrue(validate(self.env, uid=os.getuid()+1))

    def test_missing_and_unexpected_secret(self):
        folder = Path(self.env["ALRABEE_SECRETS_PATH"])
        (folder / SECRET_FILES[0]).unlink()
        self.fixture_file(folder / "RuntimeDependencies__VerifyPostgresTls")
        errors = self.check()
        self.assertTrue(any(SECRET_FILES[0] in e for e in errors))
        self.assertTrue(any("unexpected configuration" in e for e in errors))

    def test_symlink_and_overlapping_mount(self):
        target = Path(self.env["ALRABEE_STORAGE_PATH"])
        self.env["ALRABEE_KEYS_PATH"] = str(target)
        self.assertTrue(any("distinct and nonnested" in e for e in self.check()))
        link = target.parent / "link"
        link.symlink_to(target, target_is_directory=True)
        self.env["ALRABEE_KEYS_PATH"] = str(link)
        self.assertTrue(any("noncanonical" in e for e in self.check()))

    def test_hardlinked_secrets_and_certificates_are_rejected(self):
        for directory, filename in (("SECRETS", SECRET_FILES[0]), ("TLS", CERT_FILES[0])):
            with self.subTest(directory=directory):
                path = Path(self.env[f"ALRABEE_{directory}_PATH"]) / filename
                alias = Path(self.temp.name) / (directory + "-alias")
                os.link(path, alias)
                self.assertTrue(any(filename in e for e in self.check()))
                alias.unlink()
                self.assertEqual([], self.check())

    def test_writable_ancestor_is_rejected(self):
        parent = Path(self.temp.name)
        for mode in (0o770, 0o707):
            with self.subTest(mode=mode):
                parent.chmod(mode)
                self.assertTrue(any("ancestor" in e for e in self.check()))
        parent.chmod(0o700)
        self.assertEqual([], self.check())

    def test_trusted_sticky_ancestor_is_allowed(self):
        parent = Path(self.temp.name)
        parent.chmod(0o1777)
        self.assertEqual([], self.check())

    def test_untrusted_ancestor_owner_is_rejected(self):
        if os.getuid() != 0:
            self.skipTest("requires root to create a foreign-owned directory")
        parent = Path(self.temp.name)
        try:
            os.chown(parent, 65534, -1)
            self.assertTrue(any("ancestor" in e for e in self.check()))
        finally:
            os.chown(parent, 0, -1)

    def test_auth_dependencies_and_origin(self):
        self.env.update(ALRABEE_WEB_SESSIONS="true", ALRABEE_WEB_ORIGIN="http://staging.example.invalid")
        errors = self.check()
        self.assertTrue(any("ALRABEE_PUBLIC_SESSIONS" in e for e in errors))
        self.assertTrue(any("ALRABEE_WEB_ORIGIN" in e for e in errors))
        self.env.update(ALRABEE_PUBLIC_SESSIONS="true", ALRABEE_WEB_ORIGIN="https://staging.example.invalid")
        self.assertTrue(any("ALRABEE_SESSION_MAINTENANCE" in e for e in self.check()))
        self.env["ALRABEE_SESSION_MAINTENANCE"] = "true"
        self.assertEqual([], self.check())
        self.env["ALRABEE_WEB_ORIGIN"] += "/"
        self.assertTrue(any("ALRABEE_WEB_ORIGIN" in e for e in self.check()))

    def test_invalid_port_flag_and_database_admin(self):
        self.env.update(ALRABEE_DB_PORT="65536", ALRABEE_STAFF_AUTH="yes", ALRABEE_DB_USER="postgres")
        errors = self.check()
        for key in ("ALRABEE_DB_PORT", "ALRABEE_STAFF_AUTH", "ALRABEE_DB_USER"):
            self.assertTrue(any(key in e for e in errors))

    def test_certificate_transition_requires_private_pair(self):
        self.env["ALRABEE_DP_DECRYPTION_CERTIFICATE_PATH"] = "/run/alrabee/tls/data-protection-transition.pfx"
        errors = self.check()
        self.assertTrue(any("WebSessions__KeyDecryptionCertificatePassword" in e for e in errors))
        self.assertTrue(any("data-protection-transition.pfx" in e for e in errors))
        secret = Path(self.env["ALRABEE_SECRETS_PATH"]) / "WebSessions__KeyDecryptionCertificatePassword"
        cert = Path(self.env["ALRABEE_TLS_PATH"]) / "data-protection-transition.pfx"
        self.fixture_file(secret)
        self.fixture_file(cert)
        self.assertEqual([], self.check())
        cert.chmod(0o644)
        self.assertTrue(any("data-protection-transition.pfx" in e for e in self.check()))
        cert.chmod(0o600)
        self.env["ALRABEE_DP_DECRYPTION_CERTIFICATE_PATH"] = "/tmp/other.pfx"
        self.assertTrue(any("ALRABEE_DP_DECRYPTION_CERTIFICATE_PATH" in e for e in self.check()))
        self.env["ALRABEE_DP_DECRYPTION_CERTIFICATE_PATH"] = ""
        self.assertTrue(any("unexpected configuration" in e for e in self.check()))

    def test_email_requires_own_secret_and_settings(self):
        self.env.update(ALRABEE_EMAIL="true", ALRABEE_SESSION_MAINTENANCE="true")
        self.assertTrue(any("VerificationEmail__Password" in e for e in self.check()))
        self.assertTrue(any("ALRABEE_SMTP_HOST" in e for e in self.check()))
        self.fixture_file(Path(self.env["ALRABEE_SECRETS_PATH"]) / "VerificationEmail__Password")
        self.env.update(ALRABEE_SMTP_HOST="smtp.example.invalid", ALRABEE_SMTP_USER="synthetic", ALRABEE_SMTP_FROM="synthetic@example.invalid")
        self.assertEqual([], self.check())


if __name__ == "__main__":
    unittest.main()
