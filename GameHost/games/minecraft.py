"""Vanilla Minecraft Java, with state outside the release tree."""

import asyncio
import hashlib
import json
import os
import re
import urllib.parse
import urllib.request
from pathlib import Path

from .base import GameProvider, require


def download(url, destination, limit, digest=None, expected=None):
    """Stream a bounded first-party download and verify the publisher's manifest."""
    allowed = {"piston-meta.mojang.com", "piston-data.mojang.com",
               "launchermeta.mojang.com", "launcher.mojang.com"}

    class DirectOnly(urllib.request.HTTPRedirectHandler):
        def redirect_request(self, *args):
            raise ValueError("Unexpected redirect")

    parsed = urllib.parse.urlsplit(url)
    require(parsed.scheme == "https" and parsed.netloc in allowed)
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), DirectOnly())
    check = hashlib.sha1()  # The Mojang manifest supplies SHA-1 as a file checksum.
    size = 0
    with opener.open(url, timeout=45) as response, destination.open("xb") as output:
        require(response.status == 200)
        while chunk := response.read(65536):
            size += len(chunk)
            require(size <= limit)
            check.update(chunk)
            output.write(chunk)
        output.flush()
        os.fsync(output.fileno())
    require(size > 0 and (expected is None or size == expected))
    require(digest is None or check.hexdigest() == digest)


class Minecraft(GameProvider):
    """Unmodified Java Edition server. Worlds, settings and lists live outside releases."""

    stop = "stop"
    key = "minecraft"
    title = "Minecraft Java"
    protocol = "tcp"

    def __init__(self, cfg, home):
        require(cfg.get("accept_eula") is True)
        super().__init__(cfg, home)
        self.version = cfg["version"]
        require(re.fullmatch(r"[0-9][0-9.]{0,30}|release", self.version))
        self.heap = cfg.get("heap_mib", 4096)
        require(type(self.heap) is int and 512 <= self.heap <= 131072)
        self.program = cfg.get("java", "/usr/bin/java")
        require(Path(self.program).is_absolute())

    async def install(self, stage, branch):
        """Stage only a release JAR, with the exact ID selected by the host operator."""
        require(not branch)
        await asyncio.to_thread(self.fetch, stage)

    def fetch(self, stage):
        manifest = stage / "manifest.json"
        detail = stage / "version.json"
        download("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json",
                 manifest, 8 << 20)
        index = json.loads(manifest.read_bytes())
        wanted = index["latest"]["release"] if self.version == "release" else self.version
        version = next(v for v in index["versions"] if v["id"] == wanted and v["type"] == "release")
        download(version["url"], detail, 8 << 20, version["sha1"])
        info = json.loads(detail.read_bytes())
        require(info["id"] == wanted and info["type"] == "release")
        jar = info["downloads"]["server"]
        download(jar["url"], stage / "server.jar", 512 << 20, jar["sha1"], jar["size"])
        (stage / "version").write_text(wanted)

    def launch(self, release):
        """Keep RCON closed and authenticate players. Default to a private allowlist."""
        data = self.home / "world-data"
        data.mkdir(exist_ok=True)
        for name, contents in {
            "eula.txt": "eula=true\n",
            "server.properties": (f"server-port={self.port}\nonline-mode=true\n"
                                  "enable-rcon=false\nwhite-list=true\nenforce-whitelist=true\n"),
        }.items():
            if not (data / name).exists():
                (data / name).write_text(contents)
        return data, [self.program, "-Xms512M", f"-Xmx{self.heap}M", "-jar",
                      str(release / "server.jar"), "--port", str(self.port), "nogui"]
