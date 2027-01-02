"""Vanilla Rust. WebRCON is bound to loopback and never proxied to Discord."""

import asyncio
import json
import os
import secrets
from pathlib import Path

from .base import number, require, server_name
from .steam import SteamProvider


def websocket_client():
    """Load the optional dependency only for Rust. Newer releases can auto-detect proxies."""
    import websockets
    major = int(websockets.__version__.split(".")[0])
    require(major >= 10)
    if major >= 13:
        from websockets.asyncio.client import connect
    else:
        from websockets.legacy.client import connect
    return connect, ({"proxy": None} if major >= 15 else {})


def private_listener(port, proc=Path("/proc/net")):
    """Refuse to disclose the temporary credential to any other listening account."""
    matches = []
    for name in ("tcp", "tcp6"):
        try:
            with (proc / name).open() as rows:
                next(rows, None)
                for row in rows:
                    fields = row.split()
                    address, hex_port = fields[1].split(":")
                    if fields[3] == "0A" and int(hex_port, 16) == port:
                        matches.append((address, int(fields[7])))
        except FileNotFoundError:
            continue
    return matches == [("0100007F", os.getuid())]


class Rust(SteamProvider):
    key = "rust"
    title = "Rust"
    app_id = "258550"
    executable = "RustDedicated"
    stop = "quit"

    def __init__(self, cfg, home):
        super().__init__(cfg, home)
        self.rcon_port = self.reserve(cfg.get("rcon_port", self.port + 1))
        self.query_port = self.reserve(cfg.get("query_port", self.port + 2))
        self.name = server_name(cfg.get("server_name", "BaroBot"))
        self.players = number(cfg.get("max_players", 20), 1, 500)
        self.seed = number(cfg.get("seed", 12345), 1, 2147483647)
        self.world_size = number(cfg.get("world_size", 3500), 1000, 6000)
        self.secret = None

    def preflight(self):
        super().preflight()
        websocket_client()

    def prepare(self, stage, old):
        # Keep maps, player databases and cfg files out of both replaceable release trees.
        state = self.home / "rust-data"
        require(not state.is_symlink())
        state.mkdir(mode=0o700, exist_ok=True)
        target = stage / "server" / "barobot"
        require(not target.parent.is_symlink())
        target.parent.mkdir(exist_ok=True)
        target.symlink_to(state, target_is_directory=True)

    def launch(self, release):
        require((release / "server/barobot").resolve(strict=True) == self.home / "rust-data")
        websocket_client()
        self.secret = secrets.token_hex(32)
        return release, [str(release / self.executable), "-batchmode", "-nographics",
                         "+server.identity", "barobot", "+server.hostname", self.name,
                         "+server.port", str(self.port), "+server.queryport", str(self.query_port),
                         "+server.maxplayers", str(self.players), "+server.seed", str(self.seed),
                         "+server.worldsize", str(self.world_size), "+app.port", "1",
                         "+rcon.ip", "127.0.0.1", "+rcon.port", str(self.rcon_port),
                         "+rcon.web", "1", "+rcon.password", self.secret]

    async def send(self, line, send_stdin):
        require(self.secret and private_listener(self.rcon_port))
        connect, options = websocket_client()
        # Rust's WebRCON handshake embeds the password in the request path.
        url = f"ws://127.0.0.1:{self.rcon_port}/{self.secret}"
        payload = json.dumps(dict(Identifier=secrets.randbelow(2147483646) + 1,
                                  Message=line, Name="BaroBot"))
        async with asyncio.timeout(8):
            async with connect(url, open_timeout=4, close_timeout=1, compression=None,
                               max_size=65536, max_queue=4, **options) as client:
                await client.send(payload)
