"""One socket-activated supervisor per server. Python 3.11+ on Linux."""

import asyncio
import contextlib
import json
import logging
import os
import pty
import re
import signal
import socket
import sqlite3
import sys
import termios
import time
import tomllib
import unicodedata
from pathlib import Path

# The directory is root-owned. Do not import modules from a writable game directory.
sys.path.insert(0, str(Path(__file__).resolve().parent))
from providers import PROVIDERS, active_release, publish, require, stage_release
from updates import AutoUpdater, UpdatePolicy

ACTIONS = {"autoupdate", "pauseupdates", "resumeupdates", "status", "branches", "create", "start", "stop", "restart", "update", "console"}


def port_state(protocol, port, proc=Path("/proc/net")):
    """Report only the service UID's TCP listener or UDP binding, never addresses or players."""
    require(protocol in ("tcp", "udp"))
    scanned = False
    for table in (protocol, protocol + "6"):
        try:
            with (proc / table).open() as data:
                next(data, None)
                for line in data:
                    row = line.split()
                    if (int(row[7]) == os.getuid() and int(row[1].split(":")[-1], 16) == port
                            and (protocol == "udp" or row[3] == "0A")):
                        return "bound"
                scanned = True
        except (OSError, ValueError, IndexError):
            continue
    return "unbound" if scanned else "unknown"


def snowflake(value):
    return isinstance(value, str) and re.fullmatch("[1-9][0-9]{0,19}", value) and int(value) < 2**64


def valid_line(value):
    return (isinstance(value, str) and bool(value.strip()) and len(value.encode()) <= 512
            and all(unicodedata.category(ch) not in ("Cc", "Cf", "Cs", "Zl", "Zp") for ch in value))


def authorize(cfg, packet):
    """Verify policy again, even when the SSH key is valid for this slot."""
    required = {"guild", "actor", "name", "action", "command", "request"}
    if not isinstance(packet, dict) or set(packet) not in (required, required | {"branch"}):
        return False
    if any(not isinstance(value, str) for value in packet.values()):
        return False
    act = packet["action"]
    if "branch" in packet and (act not in ("create", "update") or not packet["branch"]):
        return False
    return (packet["guild"] == cfg["guild"] and packet["name"] == cfg["name"]
            and snowflake(packet["request"]) and packet["actor"] in cfg["operators"]
            and act in ACTIONS and (packet["actor"] in cfg["console"] and valid_line(packet["command"])
                                    if act == "console" else packet["command"] == ""))


def validate(cfg):
    """Validate the complete server policy before accepting requests."""
    require(re.fullmatch("[a-z][a-z0-9-]{0,19}", cfg["name"]) and snowflake(cfg["guild"]))
    require(type(cfg["port"]) is int and 1024 <= cfg["port"] <= 65535)
    require(isinstance(cfg["operators"], list) and cfg["operators"] and isinstance(cfg["console"], list))
    require(all(snowflake(x) for x in cfg["operators"]) and set(cfg["console"]) <= set(cfg["operators"]))
    require(cfg["game"] in PROVIDERS and type(cfg.get("resume_on_boot", False)) is bool)
    UpdatePolicy(cfg, PROVIDERS[cfg["game"]].supports_auto_update, valid_line)


class Worker:
    """Serialize lifecycle operations without holding an SSH connection during installs."""

    def __init__(self, cfg, home, provider):
        self.cfg, self.home, self.provider = cfg, home, provider
        self.current = home / "current"
        self.process = self.master = self.job = None
        self.started = 0
        self.previous_group = None
        self.quitting = False
        self.db = sqlite3.connect(home / "control.sqlite")
        self.db.executescript("""
            CREATE TABLE IF NOT EXISTS receipt (id TEXT PRIMARY KEY, action TEXT, result TEXT);
            UPDATE receipt SET result='interrupted' WHERE result='pending';
        """)
        self.latest = self.db.execute(
            "SELECT action,result FROM receipt WHERE action NOT IN ('pauseupdates','resumeupdates') "
            "ORDER BY rowid DESC LIMIT 1").fetchone()
        self.updater = AutoUpdater(self, UpdatePolicy(cfg, provider.supports_auto_update, valid_line))
        self.timer = None

    def start_timer(self):
        """Start one timer only on slots that have been opted in by the operator."""
        if self.updater.policy.enabled and self.timer is None:
            self.timer = asyncio.create_task(self.updater.run())

    def record(self, request, action, result):
        """Record an accepted mutation inside its caller's transaction."""
        self.db.execute("INSERT INTO receipt VALUES(?,?,?)", (request, action, result))
        self.db.execute("DELETE FROM receipt WHERE rowid <= (SELECT max(rowid) FROM receipt)-4096")

    @property
    def running(self):
        return self.process is not None and self.process.returncode is None

    @property
    def busy(self):
        return self.job is not None and not self.job.done()

    def summary(self, code):
        """Only send recognized operational data. Never echo an exception or console."""
        action, result = self.latest or ("none", "none")
        return dict(code=code, game=self.provider.key, title=self.provider.title,
                    branch=self.provider.installed_branch(self.current), installed=self.current.is_dir(),
                    running=self.running, seconds=int(time.monotonic() - self.started) if self.running else 0,
                    action=action, result=result, automation=self.updater.state(),
                    binding=port_state(self.provider.protocol, self.provider.port))

    def dispatch(self, packet):
        """Check and record interaction IDs before launching side effects, including console lines."""
        if not authorize(self.cfg, packet):
            return {"code": "denied"}
        act, request = packet["action"], packet["request"]
        if act == "branches":
            return dict(code="branches", branches=self.provider.branches,
                        default=self.provider.default_branch, installed=self.current.is_dir(),
                        branch=self.provider.installed_branch(self.current))
        if act == "status":
            return self.summary("status")
        if act == "autoupdate":
            return self.updater.describe()
        if self.db.execute("SELECT 1 FROM receipt WHERE id=?", (request,)).fetchone():
            return self.summary("duplicate")
        if not self.quitting and act in ("pauseupdates", "resumeupdates"):
            return self.updater.toggle(packet)
        if self.quitting or self.busy:
            return self.summary("busy")
        if act == "create" and self.current.exists():
            return self.summary("exists")
        if act != "create" and not self.current.is_dir():
            return self.summary("missing")
        if act in ("start", "create") and self.running:
            return self.summary("running")
        if act in ("stop", "restart", "console") and not self.running:
            return self.summary("stopped")
        branch = ""
        if act in ("create", "update"):
            try:
                branch = self.provider.selection(packet.get("branch", ""), self.current)
            except ValueError:
                return {"code": "invalid_branch"}
        with self.db:
            self.record(request, act, "pending")
        self.latest = act, "pending"
        logging.info("actor=%s request=%s action=%s accepted", packet["actor"], request, act)
        self.job = asyncio.create_task(self.execute(act, request, packet["command"], branch))
        return self.summary("accepted")

    async def execute(self, act, request, command, branch):
        result = "failed"
        try:
            if act == "console":
                await self.send(command)
                result = "sent"
            else:
                if act in ("create", "update"):
                    was_running = self.running
                    stage, old = await stage_release(self.provider, self.home, branch)
                    await self.activate(stage, old, act == "create" or was_running)
                else:
                    if act in ("stop", "restart"):
                        await self.stop()
                    if act in ("start", "restart"):
                        await self.start()
                result = "completed"
        except asyncio.CancelledError:
            result = "interrupted"
            raise
        except Exception as exc:
            # Installation metadata and arbitrary command content must stay private.
            logging.error("request=%s failure=%s", request, type(exc).__name__)
        finally:
            self.latest = act, result
            with self.db:
                self.db.execute("UPDATE receipt SET result=? WHERE id=?", (result, request))
            logging.info("request=%s action=%s result=%s", request, act, result)

    async def activate(self, stage, old, run_after):
        """Switch manual and scheduled builds through the same graceful shutdown and state transfer."""
        if old is not None and self.running != run_after:
            raise RuntimeError("Server state changed during staging")
        if self.running:
            await self.stop()
        self.check_stopped()
        await asyncio.to_thread(self.provider.prepare, stage, old)
        self.check_stopped()
        publish(self.provider, self.home, stage, old)
        if run_after:
            await self.start()

    def drain(self, fd):
        """Drain the interactive terminal without exporting or storing player chat."""
        try:
            if os.read(fd, 65536):
                return
        except BlockingIOError:
            return
        except OSError:
            pass
        asyncio.get_running_loop().remove_reader(fd)

    def check_stopped(self):
        """Block replacement if a former launcher still has child processes or a bound game port."""
        require(not self.running and not self.quitting)
        if self.previous_group is not None:
            try:
                os.killpg(self.previous_group, 0)
            except ProcessLookupError:
                self.previous_group = None
            else:
                raise RuntimeError("The old process group is still active")
        require(port_state(self.provider.protocol, self.provider.port) != "bound")

    async def start(self):
        """Start a fixed executable with argv. Neither transport nor console runs a shell."""
        self.check_stopped()
        release = active_release(self.provider, self.home)
        require(release is not None)
        cwd, argv = self.provider.launch(release)
        master = slave = None
        if self.provider.terminal:
            master, slave = pty.openpty()
            os.set_blocking(master, False)
            termios.tcsetwinsize(slave, (32, 120))
            attrs = termios.tcgetattr(slave)
            attrs[3] &= ~termios.ECHO
            termios.tcsetattr(slave, termios.TCSANOW, attrs)
        try:
            proc = await asyncio.create_subprocess_exec(
                *argv, cwd=cwd, start_new_session=True,
                stdin=slave if slave is not None else asyncio.subprocess.PIPE,
                stdout=slave if slave is not None else asyncio.subprocess.DEVNULL,
                stderr=asyncio.subprocess.STDOUT)
        except BaseException:
            if master is not None:
                os.close(master)
            raise
        finally:
            if slave is not None:
                os.close(slave)
        self.process, self.master, self.started = proc, master, time.monotonic()
        self.previous_group = proc.pid
        if master is not None:
            asyncio.get_running_loop().add_reader(master, self.drain, master)
        self.watcher = asyncio.create_task(self.reap(proc, master))
        await asyncio.sleep(1)
        require(self.running)
        (self.home / "wanted").touch()

    async def wait_for_binding(self, timeout):
        """Check for an owned game socket after an unattended restart, without forcing a rollback."""
        async with asyncio.timeout(timeout):
            while self.running:
                if port_state(self.provider.protocol, self.provider.port) == "bound":
                    return
                await asyncio.sleep(2)
        raise RuntimeError("Updated game exited before binding its port")

    async def reap(self, proc, master):
        code = await proc.wait()
        if master is not None:
            asyncio.get_running_loop().remove_reader(master)
            os.close(master)
        if self.process is proc:
            self.process = self.master = None
            if not self.quitting:
                (self.home / "wanted").unlink(missing_ok=True)
        logging.info("game process exited with code %d", code)

    async def send(self, line):
        """Submit a single game console line. A write is not proof the game accepted it."""
        require(self.running and valid_line(line))
        await self.provider.send(line, self.send_stdin)

    async def send_stdin(self, line):
        """Write a line to the game process without a shell."""
        if self.master is None:
            self.process.stdin.write(line.encode() + b"\n")
            await asyncio.wait_for(self.process.stdin.drain(), 3)
        else:
            payload = line.encode() + b"\r"
            require(os.write(self.master, payload) == len(payload))

    async def stop(self):
        """Fail closed on a graceful shutdown timeout. Never replace files under a live server."""
        await self.send(self.provider.stop)
        await asyncio.wait_for(asyncio.shield(self.watcher), 75)
        if not self.quitting:
            self.check_stopped()

    async def handle(self, reader, writer):
        try:
            data = await asyncio.wait_for(reader.readline(), 3)
            require(data.endswith(b"\n") and len(data) <= 4096)
            reply = self.dispatch(json.loads(data))
            writer.write(json.dumps(reply, separators=(",", ":")).encode() + b"\n")
            await asyncio.wait_for(writer.drain(), 3)
        except Exception as exc:
            logging.warning("rejected request or lost connection (%s)", type(exc).__name__)
        finally:
            writer.close()

    async def close(self):
        self.quitting = True
        if self.timer is not None:
            self.timer.cancel()
            with contextlib.suppress(asyncio.CancelledError):
                await self.timer
        if self.busy:
            self.job.cancel()
            with contextlib.suppress(asyncio.CancelledError):
                await self.job
        if self.running:
            try:
                await self.stop()
            except Exception:
                logging.warning("game did not exit gracefully during unit shutdown")
        self.db.close()


async def serve():
    require(os.environ.get("LISTEN_PID") == str(os.getpid()) and os.environ.get("LISTEN_FDS") == "1")
    sock = socket.socket(fileno=3)
    sock.set_inheritable(False)
    for key in ("LISTEN_FDS", "LISTEN_PID", "LISTEN_FDNAMES"):
        os.environ.pop(key, None)
    cfg = tomllib.loads(Path(sys.argv[1]).read_text())
    validate(cfg)
    require(sock.getsockname() == "/run/barohost/" + cfg["name"] + ".sock")
    home = Path.cwd()
    provider = PROVIDERS[cfg["game"]](cfg, home)
    worker = Worker(cfg, home, provider)
    done = asyncio.Event()
    loop = asyncio.get_running_loop()
    for sig in (signal.SIGINT, signal.SIGTERM):
        loop.add_signal_handler(sig, done.set)
    if cfg.get("resume_on_boot") and (home / "wanted").exists() and worker.current.is_dir():
        (home / "wanted").unlink()
        try:
            await worker.start()
        except Exception as exc:
            logging.error("resume failed (%s)", type(exc).__name__)
    server = await asyncio.start_unix_server(worker.handle, sock=sock, limit=4096)
    worker.start_timer()
    async with server:
        await done.wait()
    await worker.close()


if __name__ == "__main__":
    logging.basicConfig(level=logging.INFO, format="%(levelname)s %(message)s")
    asyncio.run(serve())
