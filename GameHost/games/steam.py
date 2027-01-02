"""Shared SteamCMD installation, branch policy and release verification."""

import asyncio
import os
import re
import signal
from pathlib import Path

from .base import GameProvider, require
from .builds import installed_build, published_build

BRANCH = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,47}")


class SteamProvider(GameProvider):
    app_id: str
    executable: str
    legacy_public = False
    supports_auto_update = True

    def __init__(self, cfg, home):
        allowed = cfg.get("allowed_branches", ["public"])
        require(isinstance(allowed, list) and 1 <= len(allowed) <= 12)
        require(all(isinstance(b, str) and BRANCH.fullmatch(b) for b in allowed))
        require(len(set(allowed)) == len(allowed))
        self.branches = tuple(allowed)
        self.default_branch = cfg.get("default_branch", "public")
        require(self.default_branch in self.branches)
        self.program = cfg.get("steamcmd", "/usr/games/steamcmd")
        require(Path(self.program).is_absolute())
        super().__init__(cfg, home)

    def installed_branch(self, current):
        if not current.is_dir():
            return ""
        marker = current / "steam-branch"
        try:
            if not marker.exists() and self.legacy_public:
                if ((current / "provider").read_text() == type(self).__name__
                        and (current / "version").read_text() == "steam-" + self.app_id):
                    return "public"
            if marker.is_symlink() or not marker.is_file() or marker.stat().st_size > 48:
                return ""
            branch = marker.read_text()
            return branch if BRANCH.fullmatch(branch) else ""
        except (OSError, UnicodeError):
            return ""

    def selection(self, requested, current):
        # Never silently move a damaged installation to another branch.
        branch = requested or (self.installed_branch(current) if current.is_dir() else self.default_branch)
        require(branch in self.branches)
        return branch

    def arguments(self, stage, branch):
        require(branch in self.branches)
        args = [self.program, "+force_install_dir", str(stage), "+login", "anonymous",
                "+app_update", self.app_id]
        if branch != "public":
            args.extend(["-beta", branch])
        args.append("validate")
        if branch != "public":
            args.extend(["+app_info_print", self.app_id])
        return [*args, "+quit"]

    def verify_branch(self, stage, branch, output):
        """Reject silent fallback. Match a mounted beta or its published Steam build ID."""
        manifest = stage / "steamapps" / f"appmanifest_{self.app_id}.acf"
        if not manifest.is_file():
            require(branch == "public")
            return
        require(manifest.stat().st_size <= 4 << 20)
        text = manifest.read_text(errors="replace")
        ids = re.findall(r'"appid"\s+"(\d+)"', text, re.I)
        require(ids == [self.app_id])
        keys = re.findall(r'"betakey"\s+"([^"]*)"', text, re.I)
        require(all((key or "public") == branch for key in keys))
        if branch == "public":
            return
        mounted = re.search(r'"MountedConfig"\s*\{([^{}]*)\}', text, re.I)
        if mounted and re.search(r'"betakey"\s+"' + re.escape(branch) + '"', mounted[1], re.I):
            return
        # Some SteamCMD builds only record the installed build ID and user preference.
        found = re.search(r'"buildid"\s+"(\d+)"', text, re.I)
        info = output.decode("utf-8", "replace")
        blocks = re.findall(r'"branches"\s*\{((?:[^{}]|\{[^{}]*\})*)\}', info, re.I)
        require(found and any(re.search(r'"' + re.escape(branch) +
                r'"\s*\{[^{}]*"buildid"\s*"' + found[1] + '"', block, re.I) for block in blocks))

    def local_build(self, release, branch):
        """Read the exact build for an installed or staged branch."""
        require(branch in self.branches and self.installed_branch(release) == branch)
        return installed_build(release, self.app_id, branch)

    async def remote_build(self, branch):
        """Ask Steam for metadata only. Do not touch either release during a check."""
        require(branch in self.branches)
        output = await self._run([self.program, "+login", "anonymous", "+app_info_update", "1",
                                  "+app_info_print", self.app_id, "+quit"], installing=False)
        return published_build(output, self.app_id, branch)

    async def _run(self, argv, *, installing):
        """Run an isolated, bounded SteamCMD job. Reap its child processes on timeout or shutdown."""
        process = await asyncio.create_subprocess_exec(
            *argv, cwd=self.home, stdin=asyncio.subprocess.DEVNULL,
            stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.STDOUT,
            start_new_session=True)
        output = bytearray()
        try:
            async with asyncio.timeout(2700 if installing else 120):
                success = False
                marker = f"Success! App '{self.app_id}'".encode()
                while block := await process.stdout.read(65536):
                    output.extend(block)
                    success |= marker in output[-len(block)-len(marker):]
                    if len(output) > 16 << 20:
                        del output[:8 << 20]
                require(await process.wait() == 0 and (success or not installing))
        finally:
            if process.returncode is None:
                try:
                    os.killpg(process.pid, signal.SIGKILL)
                except ProcessLookupError:
                    pass
                await process.wait()
        return output

    async def install(self, stage, branch):
        output = await self._run(self.arguments(stage, branch), installing=True)
        binary = stage / self.executable
        require(binary.is_file() and not binary.is_symlink() and os.access(binary, os.X_OK))
        self.verify_branch(stage, branch, output)
        (stage / "version").write_text("steam-" + self.app_id)
        (stage / "steam-branch").write_text(branch)
