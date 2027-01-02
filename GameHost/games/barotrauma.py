"""Vanilla Barotrauma dedicated server with persistent per-slot administration files."""

import shutil

from .base import number, require, server_name
from .steam import SteamProvider


class Barotrauma(SteamProvider):
    key = "barotrauma"
    title = "Barotrauma"
    app_id = "1026340"
    executable = "DedicatedServer"
    terminal = True

    # Only operator settings are copied. The Data directory also contains shipped assets.
    settings = {"serversettings.xml", "clientspermissions.xml", "clientpermissions.xml",
                "permissionpresets.xml", "bannedplayers.xml", "bannedplayers.txt",
                "whitelist.xml", "whitelist.txt", "karmasettings.xml", "config_player.xml"}

    def __init__(self, cfg, home):
        super().__init__(cfg, home)
        self.query_port = self.reserve(cfg.get("query_port", self.port + 1))
        self.name = server_name(cfg.get("server_name", "BaroBot"))
        self.players = number(cfg.get("max_players", 12), 1, 16)
        self.stop = cfg.get("stop_line", "exit")
        require(self.stop in ("quit", "exit"))

    def prepare(self, stage, old):
        if old is None:
            return
        for subdir in (".", "Data"):
            source, destination = old / subdir, stage / subdir
            if not source.is_dir():
                continue
            require(not source.is_symlink() and not destination.is_symlink())
            destination.mkdir(exist_ok=True)
            for item in source.iterdir():
                if item.name.lower() in self.settings and item.is_file():
                    target = destination / item.name
                    require(not item.is_symlink() and not target.is_symlink())
                    shutil.copy2(item, target)
        for path in ("Save", "Saves", "Multiplayer"):
            if (old / path).is_dir():
                require(not (old / path).is_symlink() and not (stage / path).is_symlink())
                shutil.copytree(old / path, stage / path, dirs_exist_ok=True, symlinks=True)

    def launch(self, release):
        return release, [str(release / self.executable), "-name", self.name,
                         "-port", str(self.port), "-queryport", str(self.query_port),
                         "-maxplayers", str(self.players), "-public", "false", "-upnp", "false"]
