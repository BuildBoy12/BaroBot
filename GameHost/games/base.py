"""Stable contract between the Linux supervisor and game-specific adapters."""

import os
import re
from abc import ABC, abstractmethod
from pathlib import Path


def require(condition):
    if not condition:
        raise ValueError("Invalid game configuration, operation or release")


def number(value, low, high):
    require(type(value) is int and low <= value <= high)
    return value


def server_name(value):
    require(isinstance(value, str) and re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9 ._-]{0,47}", value))
    return value


class GameProvider(ABC):
    """Providers own installation, persistent paths, launch settings and console transport."""

    key: str
    title: str
    program: str
    stop: str
    protocol = "udp"
    terminal = False
    branches = ()
    default_branch = ""
    supports_auto_update = False

    def __init__(self, cfg, home):
        self.home = home
        self.port = number(cfg["port"], 1024, 65535)
        self.ports = {self.port}
        if not self.branches:
            require("allowed_branches" not in cfg and "default_branch" not in cfg)

    def reserve(self, port):
        """Reserve additional ports conservatively across TCP and UDP."""
        number(port, 1024, 65535)
        require(port not in self.ports)
        self.ports.add(port)
        return port

    def preflight(self):
        """Check host prerequisites before provisioning a slot or stopping a live process."""
        require(Path(self.program).is_absolute() and Path(self.program).is_file()
                and os.access(self.program, os.X_OK))

    def installed_branch(self, current):
        return ""

    def selection(self, requested, current):
        """Non-Steam providers reject branch options."""
        require(not requested)
        return ""

    @abstractmethod
    async def install(self, stage: Path, branch: str) -> None:
        """Create and validate a fresh binary tree while the old game may still be live."""

    def prepare(self, stage: Path, old: Path | None) -> None:
        """Link or copy state after the old server has stopped and before publication."""

    @abstractmethod
    def launch(self, release: Path) -> tuple[Path, list[str]]:
        """Return the working directory and executable arguments, without using a shell."""

    async def send(self, line, send_stdin):
        """Send via standard input or a terminal unless the provider overrides this hook."""
        await send_stdin(line)
