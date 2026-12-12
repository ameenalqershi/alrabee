"""Check an offline single-platform OCI export. Does not publish or approve an image."""
import hashlib
import json
import re
import sys
import tarfile

DIGEST = re.compile(r"sha256:[0-9a-f]{64}\Z")
REVISION = re.compile(r"[0-9a-f]{40}\Z")
BLOB = re.compile(r"blobs/sha256/[0-9a-f]{64}\Z")
MANIFEST = "application/vnd.oci.image.manifest.v1+json"
CONFIG = "application/vnd.oci.image.config.v1+json"
LAYERS = {
    "application/vnd.oci.image.layer.v1.tar",
    "application/vnd.oci.image.layer.v1.tar+gzip",
    "application/vnd.oci.image.layer.v1.tar+zstd",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify(path, revision):
    require(REVISION.fullmatch(revision), "full Git SHA required")
    with tarfile.open(path, "r:") as archive:
        files = {}
        for member in archive:
            name = member.name.removeprefix("./").rstrip("/")
            if member.isdir():
                require(name in ("", ".", "blobs", "blobs/sha256"), "unexpected directory")
                continue
            require(member.isfile() and name not in files, "nonregular or duplicate entry")
            require(name in ("index.json", "oci-layout") or BLOB.fullmatch(name), "unexpected archive entry")
            files[name] = member

        def read_json(name):
            member = files.get(name)
            require(member is not None and member.size <= 8 * 1024 * 1024, "missing or oversized metadata")
            with archive.extractfile(member) as stream:
                value = json.load(stream)
            require(isinstance(value, dict), "invalid metadata")
            return value

        seen = set()

        def check_blob(descriptor, types):
            require(isinstance(descriptor, dict), "invalid descriptor")
            digest = descriptor.get("digest", "")
            require(isinstance(digest, str) and DIGEST.fullmatch(digest), "invalid digest")
            require(descriptor.get("mediaType") in types, "unexpected descriptor media type")
            name = "blobs/sha256/" + digest.split(":")[1]
            member = files.get(name)
            require(member is not None and type(descriptor.get("size")) is int
                    and member.size == descriptor["size"], "blob size mismatch")
            if name not in seen:
                hash_value = hashlib.sha256()
                with archive.extractfile(member) as stream:
                    for block in iter(lambda: stream.read(1024 * 1024), b""):
                        hash_value.update(block)
                require(hash_value.hexdigest() == digest.split(":")[1], "blob digest mismatch")
                seen.add(name)
            return name

        require(read_json("oci-layout").get("imageLayoutVersion") == "1.0.0", "invalid OCI layout")
        index = read_json("index.json")
        descriptors = index.get("manifests", [])
        require(index.get("schemaVersion") == 2 and isinstance(descriptors, list)
                and len(descriptors) == 1, "exactly one image manifest required")
        descriptor = descriptors[0]
        name = check_blob(descriptor, {MANIFEST})
        platform = descriptor.get("platform", {})
        require(platform.get("os") == "linux" and platform.get("architecture") == "amd64",
                "unexpected platform")
        manifest = read_json(name)
        require(manifest.get("schemaVersion") == 2 and manifest.get("mediaType") == MANIFEST,
                "invalid image manifest")
        config = read_json(check_blob(manifest.get("config"), {CONFIG}))
        require(config.get("os") == "linux" and config.get("architecture") == "amd64",
                "unexpected config platform")
        layers = manifest.get("layers")
        require(isinstance(layers, list) and layers, "image layers required")
        for layer in layers:
            check_blob(layer, LAYERS)
        rootfs = config.get("rootfs", {})
        diff_ids = rootfs.get("diff_ids", [])
        require(rootfs.get("type") == "layers" and isinstance(diff_ids, list)
                and len(diff_ids) == len(layers)
                and all(isinstance(d, str) and DIGEST.fullmatch(d) for d in diff_ids),
                "invalid rootfs inventory")
        settings = config.get("config", {})
        require(settings.get("User") in ("app", "1654", "1654:1654"), "expected non-root runtime user")
        require(settings.get("Entrypoint") == ["dotnet", "AlRabee.Api.dll"], "unexpected entrypoint")
        require(settings.get("Labels", {}).get("org.opencontainers.image.revision") == revision,
                "revision label mismatch")
        require(set(files) == seen | {"oci-layout", "index.json"}, "unreferenced blob or extra entry")
        return {
            "candidate": revision,
            "manifestDigest": descriptor["digest"],
            "configDigest": manifest["config"]["digest"],
            "platform": "linux/amd64",
            "runtimeUser": settings["User"],
            "layers": len(layers),
            "verifiedBlobs": len(seen),
            "scope": "offline OCI integrity and configuration only",
            "registryPublished": False,
            "productionApproval": False,
        }


if __name__ == "__main__":
    try:
        print(json.dumps(verify(sys.argv[1], sys.argv[2]), indent=2))
    except (ValueError, KeyError, TypeError, AttributeError, OSError, tarfile.TarError) as exc:
        sys.exit("OCI verification failed: " + str(exc))
