"""Authenticate a closed, encrypted logical or physical backup set; never restore a live DB."""
import argparse
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import uuid

OBJECTS = ("database.gpg", "storage.gpg")
METADATA = ("manifest.json", "manifest.sig")
MAX_METADATA = 65536


def require(condition, message):
    if not condition:
        raise ValueError(message)


def private_dir(path):
    path = Path(path)
    require(path.is_absolute() and path.resolve(strict=True) == path, "Directory must be canonical and absolute")
    info = path.stat()
    require(stat.S_ISDIR(info.st_mode) and info.st_uid == os.getuid() and not info.st_mode & 0o077,
            "Directory must be private and owned by the operator")
    return path


def fingerprint(value):
    require(re.fullmatch(r"[0-9A-Fa-f]{40}", value), "Invalid primary fingerprint")
    return value.upper()


def identity(value):
    require(str(uuid.UUID(value)) == value, "Backup set ID must be a canonical UUID")
    return value


def schema_version(value):
    require(type(value) is int and 1 <= value <= 100000, "Invalid migration count")
    return value


def expected_context(value, physical):
    if physical:
        require(type(value) is int and 0 < value < 2**64, "Invalid PostgreSQL system identifier")
        return "systemIdentifier", str(value), "alrabee-physical-backup-v1"
    return "migrationCount", schema_version(value), "alrabee-logical-backup-v1"


def object_names(names, physical):
    names = set(names)
    if physical:
        require("base.tar.gpg" in names and 2 <= len(names) <= 257 and all(
            name == "base.tar.gpg" or re.fullmatch(r"[0-9A-F]{24}\.gpg", name) for name in names),
            "Invalid physical backup object names or count")
        timelines = {name[:8] for name in names if name != "base.tar.gpg"}
        require(len(timelines) == 1 and "00000000" not in timelines,
                "Physical backup requires one nonzero WAL timeline")
    else:
        require(names == set(OBJECTS), "Unexpected logical backup object names")
    return tuple(sorted(names))


def transfer(source, destination=None, cap=None):
    """Hash the exact bytes copied to a new private file, rejecting nonregular inputs."""
    fd = os.open(source, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, "rb") as incoming:
        before = os.fstat(incoming.fileno())
        require(stat.S_ISREG(before.st_mode) and before.st_uid == os.getuid()
                and not before.st_mode & 0o077 and before.st_size > 0, "Input must be a private nonempty regular file")
        require(cap is None or before.st_size <= cap, "Metadata exceeds limit")
        digest = hashlib.sha256()
        size = 0
        outgoing = destination.open("xb") if destination is not None else None
        try:
            while chunk := incoming.read(1024 * 1024):
                size += len(chunk)
                require(size <= before.st_size and (cap is None or size <= cap), "File grew during verification")
                digest.update(chunk)
                if outgoing is not None:
                    outgoing.write(chunk)
            after = os.fstat(incoming.fileno())
            require(size == before.st_size == after.st_size and before.st_mtime_ns == after.st_mtime_ns
                    and before.st_ctime_ns == after.st_ctime_ns, "File changed during verification")
        finally:
            if outgoing is not None:
                outgoing.close()
    return {"size": size, "sha256": digest.hexdigest()}


def gpg(home, *args):
    result = subprocess.run(["gpg", "--no-options", "--homedir", str(home), "--batch", "--no-tty",
                             "--no-auto-key-retrieve", *map(str, args)],
                            stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, check=False)
    require(result.returncode == 0, "GPG operation failed")
    return result.stdout.decode("utf-8")


def signed_manifest(source, signer_home, signer, set_id, migration_count, physical=False):
    source = private_dir(source)
    signer_home = private_dir(signer_home)
    signer = fingerprint(signer)
    set_id = identity(set_id)
    field, context, format_name = expected_context(migration_count, physical)
    names = object_names((p.name for p in source.iterdir()), physical)
    manifest = {
        "format": format_name,
        "setId": set_id,
        "createdAt": dt.datetime.now(dt.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        field: context,
        "objects": {name: transfer(source / name) for name in names},
    }
    # Both outputs are new files. An incomplete pair can never be accepted by verify.
    with tempfile.TemporaryDirectory(prefix=".manifest-", dir=source) as work:
        path = Path(work)
        (path / "manifest.json").write_text(json.dumps(manifest, sort_keys=True, separators=(",", ":")) + "\n")
        require((path / "manifest.json").stat().st_size <= MAX_METADATA, "Metadata exceeds limit")
        gpg(signer_home, "--local-user", signer + "!", "--output", path / "manifest.sig",
            "--digest-algo", "SHA256", "--detach-sign", path / "manifest.json")
        for name in METADATA:
            os.link(path / name, source / name)
    require(set(p.name for p in source.iterdir()) == set(names + METADATA), "Unexpected backup set contents")


def no_duplicates(pairs):
    obj = {}
    for key, value in pairs:
        require(key not in obj, "Duplicate manifest key")
        obj[key] = value
    return obj


def read_manifest(path, set_id, migration_count, physical=False):
    field, context, format_name = expected_context(migration_count, physical)
    manifest = json.loads(path.read_text(), object_pairs_hook=no_duplicates)
    require(type(manifest) is dict and set(manifest) == {"format", "setId", "createdAt", field, "objects"},
            "Unexpected manifest schema")
    require(manifest["format"] == format_name and identity(manifest["setId"]) == set_id,
            "Backup set identity mismatch")
    require(type(manifest[field]) is type(context) and manifest[field] == context,
            "System identifier mismatch" if physical else "Migration count mismatch")
    timestamp = manifest["createdAt"]
    require(type(timestamp) is str and re.fullmatch(r"[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z", timestamp),
            "Invalid manifest time")
    dt.datetime.strptime(timestamp, "%Y-%m-%dT%H:%M:%SZ")
    objects = manifest["objects"]
    require(type(objects) is dict, "Unexpected object names")
    object_names(objects, physical)
    for item in objects.values():
        require(type(item) is dict and set(item) == {"size", "sha256"}, "Unexpected object metadata")
        require(type(item["size"]) is int and item["size"] > 0 and type(item["sha256"]) is str
                and re.fullmatch(r"[0-9a-f]{64}", item["sha256"]), "Invalid object metadata")
    return objects


def verify_copy(source, parent, public_key, signer, set_id, migration_count, physical=False):
    source, parent = private_dir(source), private_dir(parent)
    signer, set_id = fingerprint(signer), identity(set_id)
    expected_context(migration_count, physical)
    require(source != parent and source not in parent.parents, "Verified staging must be outside source")
    entries = {p.name for p in source.iterdir()}
    require(set(METADATA) <= entries, "Incomplete backup set")
    names = object_names(entries - set(METADATA), physical)
    stage = Path(tempfile.mkdtemp(prefix="verified-", dir=parent))
    try:
        for name in METADATA:
            transfer(source / name, stage / name, MAX_METADATA)
        with tempfile.TemporaryDirectory(prefix="alrabee-verify-") as work:
            home = Path(work)
            try:
                gpg(home, "--import", "--", public_key)
                primary = []
                waiting = False
                for line in gpg(home, "--with-colons", "--list-keys").splitlines():
                    fields = line.split(":")
                    if fields[0] == "pub":
                        waiting = True
                    elif fields[0] == "fpr" and waiting:
                        primary.append(fields[9])
                        waiting = False
                require(primary == [signer], "Signing public key fingerprint mismatch or multiple keys")
                require(not any(line.startswith("sec:") for line in gpg(home, "--with-colons", "--list-secret-keys").splitlines()),
                        "Signing verification requires public key only")
                status = gpg(home, "--status-fd", "1", "--verify", stage / "manifest.sig", stage / "manifest.json")
                valid = [line.split() for line in status.splitlines() if line.startswith("[GNUPG:] VALIDSIG ")]
                require(len(valid) == 1 and valid[0][2] == signer and valid[0][-1] == signer,
                        "Expected exactly one signature from the pinned primary key")
                require(not any(line.split()[1] in {"BADSIG", "ERRSIG", "EXPSIG", "EXPKEYSIG", "REVKEYSIG", "KEYEXPIRED"}
                                for line in status.splitlines() if line.startswith("[GNUPG:] ")), "Invalid signer status")
            finally:
                subprocess.run(["gpgconf", "--homedir", str(home), "--kill", "all"],
                               stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)
        objects = read_manifest(stage / "manifest.json", set_id, migration_count, physical)
        require(set(objects) == set(names), "Manifest and archive inventory mismatch")
        for name in names:
            require(transfer(source / name, stage / name, objects[name]["size"]) == objects[name], "Ciphertext digest or size mismatch")
        # Only return the verified private copy, never the untrusted original paths.
        require({p.name for p in source.iterdir()} == set(names + METADATA), "Archive inventory changed")
        return stage
    except BaseException:
        shutil.rmtree(stage)
        raise


def main():
    os.umask(0o077)
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="action", required=True)
    for name in ("sign", "verify"):
        command = commands.add_parser(name)
        command.add_argument("source")
        command.add_argument("key")
        command.add_argument("fingerprint")
        command.add_argument("set_id")
        command.add_argument("migration_count", type=int, help="Expected migration count, or system identifier with --physical")
        command.add_argument("--physical", action="store_true", help="Closed physical base and WAL set")
        if name == "verify":
            command.add_argument("staging_parent")
    args = parser.parse_args()
    try:
        if args.action == "sign":
            signed_manifest(args.source, args.key, args.fingerprint, args.set_id, args.migration_count, args.physical)
        else:
            print(verify_copy(args.source, args.staging_parent, args.key, args.fingerprint, args.set_id, args.migration_count, args.physical))
    except (OSError, ValueError, TypeError, AttributeError, IndexError, KeyError) as error:
        # No sensitive content, command arguments, paths or GPG logs in failures.
        print("Backup set rejected: " + (str(error) if type(error) is ValueError and error.args and
              str(error) in {"Ciphertext digest or size mismatch", "Backup set identity mismatch", "Migration count mismatch", "System identifier mismatch"} else "validation failed"),
              file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
