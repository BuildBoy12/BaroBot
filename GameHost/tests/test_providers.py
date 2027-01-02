"""Offline provider and lifecycle tests. No contact with Steam or a real game."""

import asyncio
import json
import os
import sys
import tempfile
import unittest
from contextlib import asynccontextmanager
from pathlib import Path
from unittest.mock import AsyncMock, patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
import providers
import worker
from games import rust


def frame(action, key=1, **extra):
    return dict(guild="11", actor="22", name="test", request=str(key),
                action=action, command="") | extra


def config(game="scpsl", **extra):
    return dict(name="test", guild="11", operators=["22"], console=["22"], game=game,
                port=7777, allowed_branches=["public", "preview-2.1"]) | extra


# A real executable that observes SteamCMD arguments and simulates a staged build.
FAKE_STEAM = '''#!/usr/bin/python3
import sys
from pathlib import Path
target = Path(sys.argv[2])
assert sys.argv[1] == "+force_install_dir"
assert sys.argv[3:6] == ["+login", "anonymous", "+app_update"]
app = sys.argv[6]
branch = "public"
if sys.argv[7] == "-beta":
    branch = sys.argv[8]
    assert sys.argv[9:] == ["validate", "+app_info_print", app, "+quit"]
else:
    assert sys.argv[7:] == ["validate", "+quit"]
manifest = target / "steamapps"
manifest.mkdir()
if Path("mismatch").exists():
    branch = "public"
(manifest / f"appmanifest_{app}.acf").write_text(
    '"appid" "' + app + '" "MountedConfig" { "BetaKey" "' + branch + '" }')
exe = {"996560":"LocalAdmin","258550":"RustDedicated","1026340":"DedicatedServer"}[app]
program = target / exe
program.write_text(Path("test-program").read_text())
program.chmod(0o700)
print("Success! App '" + app + "' fully installed.")
'''

FAKE_TERMINAL = '''#!/usr/bin/python3
from pathlib import Path
import json, sys, os
assert os.isatty(0)
Path("args").write_text(json.dumps(sys.argv[1:]))
with Path("received").open("w", buffering=1) as out:
    for line in sys.stdin:
        out.write(line)
        if line.strip() in ("exit", "quit"):
            break
'''


class ProviderPolicy(unittest.TestCase):
    def test_unique_provider_metadata_and_port_collisions(self):
        self.assertEqual(set(providers.PROVIDERS), {"minecraft", "scpsl", "barotrauma", "rust"})
        cfg = config("rust", port=28015)
        self.assertEqual(providers.Rust(cfg, ROOT).ports, {28015, 28016, 28017})
        self.assertEqual(providers.Barotrauma(config("barotrauma"), ROOT).ports, {7777, 7778})
        with self.assertRaises(ValueError):
            providers.Rust(cfg | {"query_port": 28016}, ROOT)
        with self.assertRaises(ValueError):
            providers.Barotrauma(config("barotrauma", query_port=7777), ROOT)

    def test_only_installations_can_have_a_branch(self):
        for action in ("status", "start", "branches", "stop", "console", "restart"):
            self.assertFalse(worker.authorize(config(), frame(action, branch="public")))
        for action in ("update", "create"):
            self.assertTrue(worker.authorize(config(), frame(action, branch="public")))
        for invalid in ("", "+quit", "public\n", "-beta", "b;eta", "a" * 49, "../../etc", "spa ce"):
            with self.assertRaises(ValueError):
                providers.SecretLaboratory(config(allowed_branches=["public", invalid]), ROOT)
        with self.assertRaises(ValueError):
            providers.SecretLaboratory(config(default_branch="unknown"), ROOT)
        with self.assertRaises(ValueError):
            providers.Minecraft(config("minecraft", accept_eula=True, version="release"), ROOT)

    def test_old_scp_release_stays_public_and_honors_new_policy(self):
        with tempfile.TemporaryDirectory() as temp:
            home = Path(temp)
            slot = home / "releases/a"
            slot.mkdir(parents=True)
            (slot / "version").write_text("steam-996560")
            (slot / "provider").write_text("SecretLaboratory")
            (home / "current").symlink_to(slot)
            provider = providers.SecretLaboratory(config(default_branch="preview-2.1"), home)
            self.assertEqual(slot, providers.active_release(provider, home))
            self.assertEqual("public", provider.selection("", home / "current"))
            self.assertEqual("preview-2.1", provider.selection("", home / "new"))
            (slot / "steam-branch").write_text("retired")
            with self.assertRaises(ValueError):
                provider.selection("", home / "current")
            self.assertEqual("public", provider.selection("public", home / "current"))

    def test_missing_or_invalid_marker_cannot_silently_change_branch(self):
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp)
            (folder / "version").write_text("steam-996560")
            (folder / "provider").write_text("scpsl")
            provider = providers.SecretLaboratory(config(), folder)
            for content in (None, "malformed\nbranch"):
                if content is not None:
                    (folder / "steam-branch").write_text(content)
                self.assertEqual("", provider.installed_branch(folder))
                with self.assertRaises(ValueError):
                    provider.selection("", folder)
                self.assertEqual("public", provider.selection("public", folder))

    def test_verify_nonpublic_build_id_if_mounted_config_absent(self):
        with tempfile.TemporaryDirectory() as temp:
            stage = Path(temp)
            provider = providers.SecretLaboratory(config(), stage)
            (stage / "steamapps").mkdir()
            path = stage / "steamapps/appmanifest_996560.acf"
            path.write_text('"appid" "996560" "buildid" "123"')
            info = b'"branches" { "public" { "buildid" "321" } "preview-2.1" { "buildid" "123" } }'
            provider.verify_branch(stage, "preview-2.1", info)
            for bad in (b"", info.replace(b"123", b"456")):
                with self.assertRaises(ValueError):
                    provider.verify_branch(stage, "preview-2.1", bad)

    def test_webrcon_listener_must_be_loopback_and_owned_by_this_slot(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            for address, user, allowed in (("0100007F", os.getuid(), True),
                                           ("0100007F", os.getuid() + 1, False),
                                           ("00000000", os.getuid(), False)):
                (root / "tcp").write_text(f"head\n0: {address}:6D70 dst 0A a b c {user}\n")
                self.assertEqual(allowed, rust.private_listener(28016, root))


class Lifecycle(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.home = Path(temp.name)
        self.steam = self.home / "steamcmd"
        self.steam.write_text(FAKE_STEAM)
        self.steam.chmod(0o700)
        (self.home / "test-program").write_text(FAKE_TERMINAL)
        self.enterContext(patch.object(worker, "port_state", return_value="unbound"))

    def open_worker(self, game):
        cfg = config(game, steamcmd=str(self.steam))
        provider = providers.PROVIDERS[game](cfg, self.home)
        self.host = worker.Worker(cfg, self.home, provider)
        self.addAsyncCleanup(self.host.close)

    async def operate(self, action, request, expected="completed", **extra):
        result = self.host.dispatch(frame(action, request, **extra))
        self.assertEqual("accepted", result["code"])
        await asyncio.wait_for(self.host.job, 6)
        self.assertEqual((action, expected), self.host.latest)

    async def test_branch_selection_rejection_reuse_and_return_to_public(self):
        self.open_worker("scpsl")
        choices = self.host.dispatch(frame("branches"))
        self.assertEqual(["public", "preview-2.1"], list(choices["branches"]))
        self.assertEqual("denied", self.host.dispatch(frame("branches", actor="99"))["code"])
        await self.operate("create", 1, branch="preview-2.1")
        self.assertEqual("preview-2.1", self.host.dispatch(frame("status"))["branch"])
        old = self.host.process
        self.assertEqual("invalid_branch", self.host.dispatch(frame("update", 2, branch="private"))["code"])
        self.assertIs(old, self.host.process)
        (self.home / "mismatch").touch()
        with self.assertLogs(level="ERROR"):
            await self.operate("update", 3, expected="failed")
        self.assertTrue(self.host.running)
        self.assertIs(old, self.host.process)
        self.assertEqual("preview-2.1", self.host.dispatch(frame("status"))["branch"])
        (self.home / "mismatch").unlink()
        await self.operate("update", 4)
        self.assertEqual("preview-2.1", self.host.dispatch(frame("branches"))["branch"])
        await self.operate("update", 5, branch="public")
        self.assertEqual("public", self.host.dispatch(frame("status"))["branch"])
        self.assertTrue(self.host.running)

    async def test_barotrauma_terminal_settings_and_updates(self):
        self.open_worker("barotrauma")
        await self.operate("create", 1)
        old = self.host.current.resolve()
        args = json.loads((old / "args").read_text())
        for flag, value in {"-public":"false", "-upnp":"false", "-port":"7777", "-queryport":"7778"}.items():
            self.assertEqual(value, args[args.index(flag) + 1])
        (old / "serversettings.xml").write_text("example")
        (old / "Data").mkdir()
        (old / "Data/clientspermissions.xml").write_text("admins")
        (old / "Data/asset.xml").write_text("old asset")
        (old / "Save").mkdir()
        (old / "Save/campaign.save").write_text("save")
        await self.operate("console", 2, "sent", command="help")
        await self.operate("update", 3)
        self.assertEqual("help\nexit\n", (old / "received").read_text())
        new = self.host.current.resolve()
        self.assertEqual("example", (new / "serversettings.xml").read_text())
        self.assertEqual("admins", (new / "Data/clientspermissions.xml").read_text())
        self.assertEqual("save", (new / "Save/campaign.save").read_text())
        self.assertFalse((new / "Data/asset.xml").exists())

    async def test_rust_identity_survives_updates_and_webrcon_is_local(self):
        self.open_worker("rust")
        provider = self.host.provider
        (self.home / "test-program").write_text("""#!/usr/bin/python3
import time
from pathlib import Path
while not Path("stop").exists():
    time.sleep(0.025)
""")
        sent = []

        class Client:
            async def send(_, payload):
                data = json.loads(payload)
                sent.append(data["Message"])
                if data["Message"] == "quit":
                    (self.host.current / "stop").touch()

        @asynccontextmanager
        async def connect(url, **options):
            self.assertEqual(f"ws://127.0.0.1:7778/{provider.secret}", url)
            self.assertIsNone(options["proxy"])
            yield Client()

        self.enterContext(patch.object(rust, "websocket_client", return_value=(connect, {"proxy": None})))
        listener = self.enterContext(patch.object(rust, "private_listener", return_value=True))
        await self.operate("create", 1)
        initial = provider.secret
        self.assertNotIn(initial, json.dumps(self.host.dispatch(frame("status"))))
        (self.host.current / "server/barobot/example.sav").write_text("map")
        listener.return_value = False
        with self.assertLogs(level="ERROR"):
            await self.operate("console", 2, "failed", command="status")
        self.assertFalse(sent)
        listener.return_value = True
        await self.operate("console", 3, "sent", command="server.save")
        await self.operate("update", 4)
        self.assertEqual(["server.save", "quit"], sent)
        self.assertNotEqual(initial, provider.secret)
        self.assertEqual("map", (self.host.current / "server/barobot/example.sav").read_text())
        await self.operate("stop", 5)
        await self.operate("update", 6)
        self.assertFalse(self.host.running)
        self.assertEqual("map", (self.host.current / "server/barobot/example.sav").read_text())

    async def test_real_loopback_websocket_when_supported(self):
        try:
            from websockets import serve
        except ImportError:
            self.skipTest("Optional Rust dependency is unavailable")
        got = asyncio.Queue()

        async def receive(ws):
            await got.put(json.loads(await ws.recv()))

        try:
            server = await serve(receive, "127.0.0.1", 0)
        except PermissionError:
            self.skipTest("Loopback listeners disabled in this sandbox")
        async with server:
            port = server.sockets[0].getsockname()[1]
            provider = providers.Rust(config("rust", rcon_port=port), self.home)
            provider.secret = "test"
            await provider.send("status", AsyncMock())
            self.assertEqual("status", (await asyncio.wait_for(got.get(), 5))["Message"])


if __name__ == "__main__":
    unittest.main()
