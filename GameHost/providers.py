"""Static provider registry and game-independent, two-slot release publication."""

import asyncio
import shutil
from pathlib import Path

from games.barotrauma import Barotrauma
from games.base import GameProvider, require
from games.minecraft import Minecraft
from games.rust import Rust
from games.scpsl import SecretLaboratory

# Never turn a value from Discord or a TOML file into an import path.
BUILTINS = (Minecraft, SecretLaboratory, Barotrauma, Rust)
PROVIDERS = {game.key: game for game in BUILTINS}
require(len(PROVIDERS) == len(BUILTINS))


def active_release(provider, home):
    """Resolve only a managed release directory for this provider, including v1 slots."""
    current = home / "current"
    if not current.is_symlink():
        require(not current.exists())
        return None
    active = current.resolve(strict=True)
    require(active in (home / "releases/a", home / "releases/b"))
    require((active / "provider").read_text() in (provider.key, type(provider).__name__))
    return active


async def stage_release(provider: GameProvider, home: Path, branch: str):
    """Build the inactive release first. Download failures leave the active game alone."""
    provider.preflight()
    old = active_release(provider, home)
    releases = home / "releases"
    require(not releases.is_symlink())
    releases.mkdir(exist_ok=True)
    stage = releases / ("b" if old == releases / "a" else "a")
    require(not stage.is_symlink())
    if stage.exists():
        await asyncio.to_thread(shutil.rmtree, stage)
    stage.mkdir()
    await provider.install(stage, branch)
    (stage / "provider").write_text(provider.key)
    return stage, old


def publish(provider: GameProvider, home: Path, stage: Path, old: Path | None):
    """Check the selected slots and commit the release and branch together."""
    require(active_release(provider, home) == old and stage != old)
    require(stage in (home / "releases/a", home / "releases/b") and not stage.is_symlink())
    require((stage / "provider").read_text() == provider.key)
    link = home / "next"
    link.unlink(missing_ok=True)
    link.symlink_to(stage)
    link.replace(home / "current")
