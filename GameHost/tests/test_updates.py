"""Exercise the actual update worker and fake SteamCMD and game subprocesses offline."""

import asyncio
import json
import sys
import tempfile
import unittest
from datetime import datetime
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT), str(ROOT / "tests")]
from test_providers import FAKE_TERMINAL, config, frame
from games.builds import installed_build, published_build
from providers import PROVIDERS
from updates import UpdatePolicy
from worker import Worker, valid_line, validate

# This fake checks the exact invocation, selected app and branch. It serves distinct
# public and beta builds and can simulate a publication race during installation.
STEAM = '''#!/usr/bin/python3
from pathlib import Path
import json, sys

args = sys.argv[1:]
with Path("called").open("a") as log:
    print(json.dumps(args), file=log)
versions = json.loads(Path("versions").read_text())
if args[0] == "+login":
    app = args[5]
    assert args == ["+login","anonymous","+app_info_update","1","+app_info_print",app,"+quit"]
    if Path("outage").exists():
        sys.exit(4)
else:
    location, app = Path(args[1]), args[5]
    branch = args[7] if args[6] == "-beta" else "public"
    spec = ["-beta",branch,"validate","+app_info_print",app] if branch != "public" else ["validate"]
    assert args == ["+force_install_dir",str(location),"+login","anonymous","+app_update",app,*spec,"+quit"]
    version = versions[branch] + int(Path("racing").exists())
    binary = location / {"996560":"LocalAdmin","1026340":"DedicatedServer","258550":"RustDedicated"}[app]
    binary.write_text(Path("fixture").read_text())
    binary.chmod(0o700)
    (location/"steamapps").mkdir()
    (location/f"steamapps/appmanifest_{app}.acf").write_text(
        '"AppState" { "appid" "'+app+'" "buildid" "'+str(version)+'" "MountedConfig" { "BetaKey" "'+branch+'" } }')
    print("Success! App '" + app + "' fully installed.")
print('AppID : ' + app)
print('"'+app+'"')
print('{ "common" { "name" "test" } "depots" { "branches" {')
for name, build in versions.items():
    print('"'+name+'" { "buildid" "'+str(build)+'" }')
print('} } }')
'''


def stamp(iso):
    return int(datetime.fromisoformat(iso).timestamp())


class ScheduleRules(unittest.TestCase):
    def test_midnight_and_eastern_dst(self):
        policy = UpdatePolicy(config(auto_update=dict(
            enabled=True, window="23:45-02:00", timezone="America/New_York")), True, valid_line)
        self.assertTrue(policy.in_window(stamp("2026-07-01T03:45:00+00:00")))
        self.assertFalse(policy.in_window(stamp("2026-07-01T06:00:00+00:00")))
        self.assertTrue(policy.in_window(stamp("2026-12-01T06:00:00+00:00")))
        self.assertFalse(policy.in_window(stamp("2026-12-01T07:00:00+00:00")))
        self.assertTrue(policy.in_window(stamp("2026-11-01T05:30:00+00:00")))
        self.assertTrue(policy.in_window(stamp("2026-11-01T06:30:00+00:00")))

    def test_bad_policy_rejected_during_provisioning(self):
        for data in (dict(interval_minutes=0), dict(interval_minutes=True), dict(enabled="false"),
                     dict(window="08:00-08:00"), dict(window="00:00-24:00"), dict(widnow="always"),
                     dict(notice_seconds=2), dict(notice_command="quit\nstart", notice_seconds=10)):
            with self.subTest(data=data), self.assertRaises(ValueError):
                validate(config(auto_update=data))
        with self.assertRaises(ValueError):
            validate(config("minecraft", auto_update={"enabled": True}))

    def test_only_one_exact_branch_in_correct_app_is_accepted(self):
        source = (b'LOG\n"996560"\n{ "depots" { "branches" { "public" { "buildid" "987" } '
                  b'"preview-2.1" { "buildid" "125" } } } }\nquit')
        self.assertEqual(125, published_build(source, "996560", "preview-2.1"))
        for bad in (source.replace(b"996560", b"1026340"), source.replace(b"preview-2.1", b"preview-2x1"),
                    source.replace(b"125", b"0"), source.replace(b"125", b"-12"),
                    source.replace(b"public", b"preview-2.1"), source[:85], b""):
            with self.assertRaises(ValueError):
                published_build(bad, "996560", "preview-2.1")

    def test_steamcmd_formatting_and_nested_depots(self):
        payload = (b'AppID : 996560\n\x1b[0m"996560"\n{ "depots" {\n'
                   b' "996560" { "buildid" "999" }\n'
                   b' "branches" { "public" { "buildid" "23" } } } }\n')
        self.assertEqual(23, published_build(payload, "996560", "public"))
        with self.assertRaises(ValueError):
            published_build(payload + payload, "996560", "public")

    def test_local_beta_must_match(self):
        with tempfile.TemporaryDirectory() as folder:
            release = Path(folder)
            (release / "steamapps").mkdir()
            (release / "steamapps/appmanifest_996560.acf").write_text(
                '"AppState" { "appid" "996560" "buildid" "17" "UserConfig" { "BetaKey" "other" } }')
            with self.assertRaises(ValueError):
                installed_build(release, "996560", "public")


class AutoUpdates(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.home = Path(temp.name)
        self.steam = self.home / "steamcmd"
        self.steam.write_text(STEAM)
        self.steam.chmod(0o700)
        (self.home / "fixture").write_text(FAKE_TERMINAL)
        self.versions()
        self.enterContext(patch("worker.port_state", side_effect=lambda *_:
                                "bound" if self.host and self.host.running else "unbound"))
        self.host = None
        self.new_host()

    def new_host(self, game="scpsl", **settings):
        options = {"enabled": True, "interval_minutes": 10} | settings
        cfg = config(game, auto_update=options, steamcmd=str(self.steam))
        validate(cfg)
        self.host = Worker(cfg, self.home, PROVIDERS[game](cfg, self.home))
        self.auto = self.host.updater

    def versions(self, public=100, preview=50):
        (self.home / "versions").write_text(json.dumps({"public": public, "preview-2.1": preview}))

    async def asyncTearDown(self):
        await self.host.close()

    async def install(self, branch="public", start=False):
        provider = self.host.provider
        initial = self.home / "releases/a"
        initial.mkdir(parents=True)
        # Bypass Rust's live RCON preflight. Install a stopped fixture using the real adapter.
        await provider.install(initial, branch)
        (initial / "provider").write_text(provider.key)
        provider.prepare(initial, None)
        self.host.current.symlink_to(initial)
        (self.home / "called").write_text("")
        if start:
            await self.host.start()

    async def poll(self):
        self.auto.last_attempt = 0
        self.auto.tick()
        self.assertTrue(self.host.busy)
        await asyncio.wait_for(self.host.job, 8)
        return self.auto.state()["phase"]

    async def test_no_op_and_no_downgrade(self):
        await self.install(start=True)
        pid = self.host.process.pid
        self.assertEqual("current", await self.poll())
        self.auto.tick()
        self.assertFalse(self.host.busy)
        self.versions(public=91)
        self.assertEqual("older", await self.poll())
        self.assertEqual(pid, self.host.process.pid)
        calls = (self.home / "called").read_text()
        self.assertEqual(2, calls.count("+app_info_print"))
        self.assertNotIn("+app_update", calls)

    async def test_beta_upgrade_preserves_branch_and_running_state(self):
        await self.install("preview-2.1", start=True)
        old = self.host.process
        self.versions(public=999, preview=51)
        self.assertEqual("applied", await self.poll())
        self.assertIsNot(old, self.host.process)
        self.assertTrue(self.host.running)
        state = self.host.dispatch(frame("autoupdate"))["automation"]
        self.assertEqual("preview-2.1", state["branch"])
        self.assertEqual(51, state["local"])
        self.assertEqual("current", await self.poll())
        self.assertEqual(1, (self.home / "called").read_text().count("+app_update"))

    async def test_all_steam_games_update_while_stopped(self):
        for game in ("scpsl", "barotrauma", "rust"):
            await self.host.close()
            self.home = self.home / game
            self.home.mkdir()
            self.steam = self.home / "steamcmd"
            self.steam.write_text(STEAM)
            self.steam.chmod(0o700)
            (self.home / "fixture").write_text(FAKE_TERMINAL)
            self.versions()
            self.new_host(game)
            await self.install()
            self.versions(public=102)
            with patch("games.rust.websocket_client"):
                self.assertEqual("applied", await self.poll())
            self.assertEqual(102, self.auto.state()["local"])
            self.assertFalse(self.host.running)

    async def test_uninstalled_disabled_and_stopped_only_guards(self):
        self.auto.tick()
        self.assertFalse(self.host.busy)
        await self.host.close()
        self.new_host(enabled=False)
        await self.install(start=True)
        self.assertEqual("disabled", self.host.dispatch(frame("resumeupdates"))["automation"]["mode"])
        self.auto.tick()
        self.assertFalse(self.host.busy)
        self.auto.policy.enabled = True
        self.auto.policy.restart = False
        self.auto.tick()
        self.assertFalse(self.host.busy)
        self.auto.policy.restart = True
        with patch.object(self.auto.policy, "in_window", return_value=False):
            self.auto.tick()
            self.assertFalse(self.host.busy)

    async def test_unavailable_or_changed_build_keeps_live_game(self):
        await self.install(start=True)
        initial, old = self.host.current.resolve(), self.host.process
        self.versions(public=101)
        for marker in ("outage", "racing"):
            (self.home / marker).touch()
            with self.assertLogs(level="ERROR"):
                self.assertEqual("failed", await self.poll())
            (self.home / marker).unlink()
            self.assertIs(old, self.host.process)
            self.assertEqual(initial, self.host.current.resolve())
            self.assertEqual("enabled", self.auto.state()["mode"])
        (initial / "steamapps/appmanifest_996560.acf").unlink()
        with self.assertLogs(level="ERROR"):
            self.assertEqual("failed", await self.poll())
        self.assertIs(old, self.host.process)

    async def test_pause_during_staging_persists_and_cannot_be_replayed(self):
        await self.install()
        self.versions(public=103)
        install = self.host.provider.install

        async def pause(stage, branch):
            self.assertEqual("busy", self.host.dispatch(frame("start", 7))["code"])
            self.assertEqual("paused", self.host.dispatch(frame("pauseupdates", 8))["automation"]["mode"])
            await install(stage, branch)

        with patch.object(self.host.provider, "install", pause):
            self.assertEqual("deferred", await self.poll())
        self.assertEqual("a", self.host.current.resolve().name)
        await self.host.close()
        self.new_host()
        self.assertEqual("paused", self.auto.state()["mode"])
        self.assertEqual("denied", self.host.dispatch(frame("resumeupdates", 9, actor="42"))["code"])
        self.assertEqual("enabled", self.host.dispatch(frame("resumeupdates", 10))["automation"]["mode"])
        self.assertEqual("duplicate", self.host.dispatch(frame("pauseupdates", 8))["code"])
        self.assertEqual("enabled", self.auto.state()["mode"])

    async def test_closing_window_defers_switch(self):
        await self.install()
        self.versions(public=102)
        with patch.object(self.auto.policy, "in_window", side_effect=[True, True, False]):
            self.assertEqual("deferred", await self.poll())
        self.assertEqual("a", self.host.current.resolve().name)

    async def test_notice_before_graceful_stop(self):
        await self.host.close()
        self.new_host(notice_seconds=1, notice_command="broadcast 1 Updating")
        await self.install(start=True)
        old = self.host.current.resolve()
        self.versions(public=101)
        self.assertEqual("applied", await self.poll())
        self.assertEqual(["broadcast 1 Updating", "quit"], (old / "received").read_text().splitlines())

    async def test_failed_shutdown_or_crash_during_activation_pauses_automation(self):
        await self.install(start=True)
        self.versions(public=104)
        with patch.object(self.host, "stop", side_effect=TimeoutError()), self.assertLogs(level="ERROR"):
            self.assertEqual("failed", await self.poll())
        self.assertTrue(self.host.running)
        self.assertEqual("paused", self.auto.state()["mode"])
        self.assertEqual("a", self.host.current.resolve().name)
        self.host.dispatch(frame("resumeupdates", 51))
        self.auto.phase("applying")
        await self.host.close()
        self.new_host()
        self.assertEqual("paused", self.auto.state()["mode"])
        self.assertEqual("interrupted", self.auto.state()["phase"])

    async def test_failed_post_restart_check_pauses_without_downgrading(self):
        await self.install(start=True)
        self.versions(public=107)
        with patch.object(self.host, "wait_for_binding", side_effect=TimeoutError()), self.assertLogs(level="ERROR"):
            self.assertEqual("failed", await self.poll())
        self.assertEqual("paused", self.auto.state()["mode"])
        self.assertEqual("b", self.host.current.resolve().name)
        self.assertTrue((self.home / "releases/a/LocalAdmin").exists())

    async def test_busy_timer_cannot_start_a_second_job(self):
        await self.install()
        self.assertEqual("accepted", self.host.dispatch(frame("start", 12))["code"])
        active = self.host.job
        self.auto.tick()
        self.assertIs(active, self.host.job)
        await active
        self.assertTrue(self.host.running)
        self.assertEqual(0, self.auto.state()["checked"])

    async def test_scheduler_cancels_without_orphaning_jobs(self):
        await self.install()
        self.host.start_timer()
        original = self.host.timer
        self.host.start_timer()
        self.assertIs(original, self.host.timer)
        await asyncio.sleep(0)
        self.assertFalse(original.done())
        await self.host.close()
        self.assertTrue(original.done())
        self.new_host()
