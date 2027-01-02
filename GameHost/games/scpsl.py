"""SCP: Secret Laboratory through LocalAdmin's interactive terminal."""

from .base import require
from .steam import SteamProvider


class SecretLaboratory(SteamProvider):
    key = "scpsl"
    title = "SCP Secret Laboratory"
    app_id = "996560"
    executable = "LocalAdmin"
    terminal = True
    legacy_public = True

    def __init__(self, cfg, home):
        super().__init__(cfg, home)
        self.stop = cfg.get("stop_line", "quit")
        require(self.stop in ("quit", "exit", "shutdown"))

    def launch(self, release):
        return release, [str(release / self.executable), str(self.port)]
