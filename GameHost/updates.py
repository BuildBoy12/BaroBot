"""Per-slot automatic release checks. The systemd supervisor owns the schedule."""

import asyncio
import logging
import re
import time
from datetime import datetime, timezone
from zoneinfo import ZoneInfo

from games.base import number, require
from providers import active_release, stage_release

WINDOW = re.compile(r"(?:[01][0-9]|2[0-3]):[0-5][0-9]-(?:[01][0-9]|2[0-3]):[0-5][0-9]")


class UpdatePolicy:
    """Parse the administrator's policy without accepting arbitrary network or shell settings."""

    def __init__(self, cfg, supported, valid_line):
        data = cfg.get("auto_update", {})
        require(isinstance(data, dict) and (supported or not data))
        require(not set(data).difference({"enabled", "interval_minutes", "window", "timezone",
                                          "restart_running", "notice_seconds", "notice_command", "bind_timeout_seconds"}))
        self.enabled = data.get("enabled", False)
        self.restart = data.get("restart_running", True)
        require(type(self.enabled) is bool and type(self.restart) is bool)
        self.bind_timeout = number(data.get("bind_timeout_seconds", 300), 15, 1800)
        self.minutes = number(data.get("interval_minutes", 30), 5, 1440)
        self.window = data.get("window", "always")
        require(isinstance(self.window, str) and (self.window == "always" or
                (WINDOW.fullmatch(self.window) and self.window[:5] != self.window[6:])))
        name = data.get("timezone", "UTC")
        require(isinstance(name, str) and re.fullmatch(r"[A-Za-z][A-Za-z0-9_+/-]{0,63}", name))
        self.zone_name = name
        self.zone = timezone.utc if name == "UTC" else ZoneInfo(name)
        self.notice = data.get("notice_command", "")
        self.delay = number(data.get("notice_seconds", 0), 0, 900)
        require((not self.delay and self.notice == "") or
                (self.delay > 0 and self.restart and valid_line(self.notice)))

    def in_window(self, timestamp):
        """Use the local wall clock, including DST and intervals that span midnight."""
        if self.window == "always":
            return True
        start, end = self.window.split("-")
        now = datetime.fromtimestamp(timestamp, self.zone).strftime("%H:%M")
        return start <= now < end if start < end else now >= start or now < end


class AutoUpdater:
    """Own the poll timer and durable status. All mutations share the worker's single job slot."""

    def __init__(self, worker, policy):
        self.worker = worker
        self.policy = policy
        self.db = worker.db
        self.prevent_switch = False
        with self.db:
            self.db.execute("""CREATE TABLE IF NOT EXISTS auto_state (
                id INTEGER PRIMARY KEY CHECK(id=1), paused INTEGER NOT NULL DEFAULT 0,
                phase TEXT NOT NULL DEFAULT 'idle', checked INTEGER NOT NULL DEFAULT 0,
                local INTEGER NOT NULL DEFAULT 0, remote INTEGER NOT NULL DEFAULT 0,
                branch TEXT NOT NULL DEFAULT '')""")
            self.db.execute("INSERT OR IGNORE INTO auto_state(id) VALUES(1)")
            # No unattended retry after a crash that may have touched live state.
            self.db.execute("""UPDATE auto_state SET
                paused=CASE WHEN phase IN ('applying','verifying') THEN 1 ELSE paused END, phase='interrupted'
                WHERE phase IN ('checking','downloading','notice','applying','verifying')""")
        self.last_attempt = self.state()["checked"]

    def state(self):
        paused, phase, checked, local, remote, branch = self.db.execute(
            "SELECT paused,phase,checked,local,remote,branch FROM auto_state WHERE id=1").fetchone()
        mode = ("unsupported" if not self.worker.provider.supports_auto_update else
                "disabled" if not self.policy.enabled else "paused" if paused else "enabled")
        return dict(mode=mode, phase=phase, checked=checked, local=local, remote=remote, branch=branch,
                    interval=self.policy.minutes, window=self.policy.window,
                    timezone=self.policy.zone_name, restart=self.policy.restart)

    def describe(self):
        return dict(code="autoupdate", automation=self.state())

    def toggle(self, packet):
        """Persist desired state and duplicate protection together. Only the host can opt in."""
        state = self.state()
        if state["mode"] in ("disabled", "unsupported"):
            return self.describe()
        if state["phase"] == "applying":
            return {"code": "busy"}
        pause = packet["action"] == "pauseupdates"
        with self.db:
            self.worker.record(packet["request"], packet["action"], "completed")
            self.db.execute("UPDATE auto_state SET paused=? WHERE id=1", (pause,))
        if pause:
            self.prevent_switch = True
        logging.info("actor=%s request=%s action=%s", packet["actor"], packet["request"], packet["action"])
        return self.describe()

    def phase(self, phase, *, local=None, remote=None, pause=False):
        """Expose only numeric build IDs, branch names and fixed outcome codes."""
        with self.db:
            self.db.execute("""UPDATE auto_state SET phase=?, local=coalesce(?,local),
                            remote=coalesce(?,remote), paused=max(paused,?) WHERE id=1""",
                            (phase, local, remote, int(pause)))
        logging.info("automatic update state=%s", phase)

    def eligible(self, now):
        host = self.worker
        return (self.policy.enabled and not host.quitting and host.current.is_dir()
                and self.state()["mode"] == "enabled" and self.policy.in_window(now)
                and (self.policy.restart or not host.running))

    def tick(self):
        """Reserve the same job as a Discord request, with no await between checking and claiming."""
        now = int(time.time())
        if self.worker.busy or not self.eligible(now):
            return
        if self.last_attempt and 0 <= now - self.last_attempt < self.policy.minutes * 60:
            return
        self.last_attempt = now
        self.prevent_switch = False
        self.worker.job = asyncio.create_task(self.check(now))

    async def run(self):
        """Stagger slots at startup. Avoid polling rapidly after service restarts or errors."""
        await asyncio.sleep(10 + self.worker.provider.port % 31)
        while not self.worker.quitting:
            try:
                self.tick()
            except Exception as exc:
                logging.error("automatic update timer failure=%s", type(exc).__name__)
            await asyncio.sleep(30)

    def may_switch(self, original_process):
        """Never start a previously stopped server or revive a process lost during staging."""
        return (not self.prevent_switch and self.eligible(time.time()) and
                self.worker.process is original_process and
                (original_process is None or self.worker.running))

    async def check(self, now):
        """Keep a running game online until the advertised build is fully staged and checked."""
        host = self.worker
        provider = host.provider
        applying = False
        try:
            with self.db:
                self.db.execute("""UPDATE auto_state SET checked=?, phase='checking',
                                local=0, remote=0, branch='' WHERE id=1""", (now,))
            current = active_release(provider, host.home)
            require(current is not None)
            branch = provider.selection("", current)
            original = host.process
            with self.db:
                self.db.execute("UPDATE auto_state SET branch=? WHERE id=1", (branch,))
            local = provider.local_build(current, branch)
            self.phase("checking", local=local)
            remote = await provider.remote_build(branch)
            if remote <= local:
                self.phase("current" if remote == local else "older", remote=remote)
                return
            if not self.may_switch(original):
                self.phase("deferred", remote=remote)
                return

            self.phase("downloading", remote=remote)
            stage, old = await stage_release(provider, host.home, branch)
            require(old == current and provider.local_build(stage, branch) == remote)
            if not self.may_switch(original):
                self.phase("deferred")
                return
            if original is not None and self.policy.delay:
                # Do not announce a restart that would fall outside the maintenance window.
                if not self.policy.in_window(time.time() + self.policy.delay):
                    self.phase("deferred")
                    return
                self.phase("notice")
                await host.send(self.policy.notice)
                await asyncio.sleep(self.policy.delay)

            # Revalidate immediately before downtime, including after any player warning.
            require(active_release(provider, host.home) == old and provider.local_build(old, branch) == local)
            require(provider.local_build(stage, branch) == remote)
            if not self.may_switch(original):
                self.phase("deferred")
                return
            self.phase("applying")
            applying = True
            await host.activate(stage, old, original is not None)
            if original is not None:
                self.phase("verifying", local=remote)
                await host.wait_for_binding(self.policy.bind_timeout)
            self.phase("applied", local=remote)
        except asyncio.CancelledError:
            self.phase("interrupted", pause=applying)
            raise
        except Exception as exc:
            previous = self.state()["phase"]
            self.phase("failed", pause=applying)
            logging.error("automatic update failed during %s (%s)", previous, type(exc).__name__)
        finally:
            # A long download or timeout should not immediately start another network job.
            self.last_attempt = int(time.time())
