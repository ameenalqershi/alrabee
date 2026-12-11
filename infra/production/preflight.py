"""Read-only checks for the documented single-host Compose deployment profile."""
import ipaddress
import os
from pathlib import Path
import re
import stat
import sys
from urllib.parse import urlsplit

FLAGS = ("PUBLIC_SESSIONS", "SESSION_MAINTENANCE", "STAFF_AUTH", "WEB_SESSIONS",
         "STAFF_WEB", "EMAIL", "SCANNER", "NOTIFICATIONS", "EXPIRATION", "TELEMETRY")
MOUNTS = ("SECRETS", "TLS", "STORAGE", "KEYS")
SECRET_FILES = ("RuntimeDependencies__PostgresPassword",
                "Kestrel__Certificates__Default__Password",
                "WebSessions__KeyEncryptionCertificatePassword")
CERT_FILES = ("api.pfx", "postgres-ca.pem", "data-protection.pfx")


def validate(env, uid=1654):
    errors = []

    def require(key):
        value = env.get(key, "")
        if not value or value.strip() != value:
            errors.append(f"{key}: required nonblank value")
        return value

    image = require("ALRABEE_IMAGE")
    if not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9./:_-]*@sha256:[0-9a-f]{64}", image):
        errors.append("ALRABEE_IMAGE: immutable sha256 reference required")
    for key in ("ALRABEE_DB_HOST", "ALRABEE_DB_NAME", "ALRABEE_DB_USER", "ALRABEE_NETWORK"):
        require(key)
    hosts = require("ALRABEE_ALLOWED_HOSTS")
    if any(not re.fullmatch(r"[A-Za-z0-9](?:[A-Za-z0-9.-]*[A-Za-z0-9])?", h)
           for h in hosts.split(";")):
        errors.append("ALRABEE_ALLOWED_HOSTS: explicit hostnames required, no wildcard")
    if env.get("ALRABEE_DB_USER", "").lower() == "postgres":
        errors.append("ALRABEE_DB_USER: dedicated runtime LOGIN required")
    for key, default in (("ALRABEE_DB_PORT", "5432"), ("ALRABEE_HTTPS_PORT", "8443")):
        value = env.get(key, default)
        if not re.fullmatch(r"[0-9]{1,5}", value) or not 1 <= int(value) <= 65535:
            errors.append(f"{key}: invalid port")
    try:
        bind = ipaddress.ip_address(env.get("ALRABEE_BIND_ADDRESS", "127.0.0.1"))
        if bind.version != 4 or not bind.is_loopback:
            raise ValueError()
    except ValueError:
        errors.append("ALRABEE_BIND_ADDRESS: IPv4 loopback required for this profile")
    flags = {}
    for flag in FLAGS:
        key = "ALRABEE_" + flag
        value = env.get(key, "false")
        if value not in ("true", "false"):
            errors.append(f"{key}: expected true or false")
        flags[flag] = value == "true"
    if any(flags[x] for x in ("PUBLIC_SESSIONS", "STAFF_AUTH", "EMAIL")) and not flags["SESSION_MAINTENANCE"]:
        errors.append("ALRABEE_SESSION_MAINTENANCE: required for authentication or registration")
    for enabled, parent, origin in (("WEB_SESSIONS", "PUBLIC_SESSIONS", "ALRABEE_WEB_ORIGIN"),
                                     ("STAFF_WEB", "STAFF_AUTH", "ALRABEE_STAFF_ORIGIN")):
        if flags[enabled]:
            if not flags[parent]:
                errors.append(f"ALRABEE_{parent}: required by browser sessions")
            value = require(origin)
            try:
                parsed = urlsplit(value)
                if (parsed.scheme != "https" or not parsed.hostname or parsed.username is not None
                        or parsed.password is not None or parsed.path or parsed.query or parsed.fragment
                        or parsed.hostname not in hosts.lower().split(";") or parsed.port == 0):
                    raise ValueError()
                if value != f"https://{parsed.hostname}" + (f":{parsed.port}" if parsed.port is not None else ""):
                    raise ValueError()
            except ValueError:
                errors.append(f"{origin}: exact HTTPS origin on an allowed hostname required")
    if flags["EMAIL"]:
        for key in ("ALRABEE_SMTP_HOST", "ALRABEE_SMTP_USER", "ALRABEE_SMTP_FROM"):
            require(key)
    if flags["SCANNER"]:
        require("ALRABEE_SCANNER_HOST")

    def private_path(path, label, directory):
        try:
            info = path.lstat()
            if path.resolve(strict=True) != path:
                raise ValueError()
            if not (stat.S_ISDIR(info.st_mode) if directory else stat.S_ISREG(info.st_mode)):
                raise ValueError()
            if info.st_uid != uid or info.st_mode & 0o077:
                raise ValueError()
            if directory:
                if info.st_mode & 0o500 != 0o500:
                    raise ValueError()
            elif info.st_size == 0 or not info.st_mode & 0o400:
                raise ValueError()
            elif info.st_nlink != 1:
                errors.append(f"{label}: hard-linked file is not permitted")
                return False
            return True
        except (OSError, RuntimeError, ValueError):
            errors.append(f"{label}: missing, noncanonical, nonprivate or wrong owner/type")
            return False

    def trusted_ancestors(path, label):
        # A private leaf is insufficient if an untrusted account can rename
        # a parent and replace the path before Compose opens the bind mount.
        for parent in path.parents:
            try:
                info = parent.lstat()
                if (not stat.S_ISDIR(info.st_mode) or info.st_uid not in (0, uid)
                        or (info.st_mode & 0o022 and not info.st_mode & stat.S_ISVTX)):
                    raise ValueError()
            except (OSError, ValueError):
                errors.append(f"{label}: untrusted or writable nonsticky ancestor")
                return False
        return True

    mounts = {}
    for name in MOUNTS:
        key = f"ALRABEE_{name}_PATH"
        path = Path(require(key))
        if not path.is_absolute() or path == Path("/") or not private_path(path, key, True):
            errors.append(f"{key}: existing dedicated absolute directory required")
            continue
        if not trusted_ancestors(path, key):
            continue
        mounts[name] = path
        if name in ("STORAGE", "KEYS") and not path.stat().st_mode & 0o200:
            errors.append(f"{key}: owner write permission required")
    paths = list(mounts.items())
    for i, (name, path) in enumerate(paths):
        for other, other_path in paths[:i]:
            if path == other_path or path in other_path.parents or other_path in path.parents:
                errors.append(f"ALRABEE_{name}_PATH / ALRABEE_{other}_PATH: mounts must be distinct and nonnested")
    transition = env.get("ALRABEE_DP_DECRYPTION_CERTIFICATE_PATH", "")
    if transition not in ("", "/run/alrabee/tls/data-protection-transition.pfx"):
        errors.append("ALRABEE_DP_DECRYPTION_CERTIFICATE_PATH: expected empty or the dedicated transition certificate path")
    if "SECRETS" in mounts:
        expected = set(SECRET_FILES)
        if transition:
            expected.add("WebSessions__KeyDecryptionCertificatePassword")
        if flags["EMAIL"]:
            expected.add("VerificationEmail__Password")
        for name in expected:
            private_path(mounts["SECRETS"] / name, name, False)
        try:
            if {p.name for p in mounts["SECRETS"].iterdir()} != expected:
                errors.append("ALRABEE_SECRETS_PATH: unexpected configuration entries; review secret allowlist")
        except OSError:
            errors.append("ALRABEE_SECRETS_PATH: cannot inspect directory entries")
    if "TLS" in mounts:
        for name in CERT_FILES + (("data-protection-transition.pfx",) if transition else ()):
            private_path(mounts["TLS"] / name, name, False)
    return errors


if __name__ == "__main__":
    failures = validate(os.environ)
    if failures:
        for failure in failures:
            print("FAIL: " + failure, file=sys.stderr)
        sys.exit(1)
    print("REL01_PREFLIGHT passed: offline Compose profile checks only; no deployment or network verification.")
