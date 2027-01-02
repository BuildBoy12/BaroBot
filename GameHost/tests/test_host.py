"""Offline, unprivileged host tests. Never contact Steam, Mojang or a real game."""

import asyncio
import io
import json
import os
import sys
import tempfile
import tomllib
import unittest
from unittest.mock import AsyncMock, Mock
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
import bridge
import providers
from games import minecraft
import worker

# Fixtures use real subprocesses, a real Linux PTY, stdin, and atomic filesystem publication.
FAKE_GAME = """#!/usr/bin/python3
import os, sys
from pathlib import Path
root = Path.cwd()
if sys.argv[1] == '7777':
    assert os.isatty(0)
else:
    assert '--port' in sys.argv and '25565' in sys.argv
with (root/'received').open('a', buffering=1) as stream:
    for line in sys.stdin:
        stream.write(line)
        if line.strip() in ['quit', 'stop']:
            break
"""


def packet(action, key=1, command=""):
    return dict(guild="11", actor="22", name="test", request=str(key), action=action, command=command)


def config(**values):
    return dict(dict(name="test", guild="11", operators=["22", "33"], console=["22"],
                     game="minecraft", port=25565, version="release", accept_eula=True), **values)


def fake_download(url, dest, limit, digest=None, expected=None):
    if dest.name == "manifest.json":
        data = {"latest": {"release": "1.0"}, "versions": [
            dict(id="1.0", type="release", url="metadata", sha1="1")]}
    elif dest.name == "version.json":
        assert digest == "1"
        data = dict(id="1.0", type="release", downloads={"server": dict(url="jar", sha1="2", size=7)})
    else:
        assert digest == "2" and expected == 7
        dest.write_bytes(b"fixture")
        return
    dest.write_text(json.dumps(data))


class Policies(unittest.TestCase):
    def test_guild_user_alias_and_console_boundaries(self):
        cfg = config()
        worker.validate(cfg)
        self.assertTrue(worker.authorize(cfg, packet("console", command="say hi")))
        for invalid in (dict(name="../x"), dict(guild="12"), dict(actor="33"),
                        dict(actor="44"), dict(action="exec"), dict(request="0"), dict(extra=1)):
            self.assertFalse(worker.authorize(cfg, packet("console", command="list") | invalid))
        for bad in ("", "list\rquit", "a\u0085b", "list\nquit", "\x1b", "é" * 257, "\x00"):
            self.assertFalse(worker.authorize(cfg, packet("console", command=bad)))
        self.assertFalse(worker.authorize(cfg, packet("start", command="list")))
        with self.assertRaises(ValueError):
            worker.validate(config(console=["77"]))
        with self.assertRaises(ValueError):
            providers.Minecraft(config(accept_eula=False), Path.cwd())

    def test_port_state_excludes_other_users_and_nonlisteners(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            self.assertEqual("unknown", worker.port_state("tcp", 25565, root))
            template = "header\n0: 00000000:63DD remote {} queues timers retry {} rest\n"
            (root / "tcp").write_text(template.format("0A", os.getuid() + 1))
            self.assertEqual("unbound", worker.port_state("tcp", 25565, root))
            (root / "tcp").write_text(template.format("01", os.getuid()))
            self.assertEqual("unbound", worker.port_state("tcp", 25565, root))
            (root / "tcp6").write_text(template.format("0A", os.getuid()))
            self.assertEqual("bound", worker.port_state("tcp", 25565, root))
            (root / "udp").write_text(template.format("07", os.getuid()))
            self.assertEqual("bound", worker.port_state("udp", 25565, root))

    def test_example_inventories_agree(self):
        for entry in json.loads((ROOT / "hosts.json.example").read_text()):
            cfg = tomllib.loads((ROOT / (entry["Name"] + ".example.toml")).read_text())
            worker.validate(cfg)
            self.assertEqual(entry["Name"], cfg["name"])
            self.assertEqual(entry["GuildId"], int(cfg["guild"]))
            self.assertEqual(entry["Operators"], list(map(int, cfg["operators"])))
            self.assertEqual(entry["ConsoleUsers"], list(map(int, cfg["console"])))

    def test_forced_bridge_forwards_only_one_frame_to_its_own_socket(self):
        with patch.dict(os.environ, {"SSH_ORIGINAL_COMMAND": ""}), patch.object(bridge.socket, "socket") as factory:
            connection = factory.return_value.__enter__.return_value
            connection.makefile.return_value = io.BytesIO(b'{"code":"status"}\n')
            result = bridge.forward("survival", io.BytesIO(b"first\nsecond\n"))
            self.assertEqual(b'{"code":"status"}\n', result)
            connection.connect.assert_called_once_with("/run/barohost/survival.sock")
            connection.sendall.assert_called_once_with(b"first\n")

    def test_bridge_rejects_commands_and_large_frames(self):
        with patch.dict(os.environ, SSH_ORIGINAL_COMMAND="uname"):
            with self.assertRaises(ValueError):
                bridge.forward("test", io.BytesIO(b"{}\n"))
        with self.assertRaises(ValueError):
            bridge.forward("../test", io.BytesIO(b"{}\n"))
        with self.assertRaises(ValueError):
            bridge.forward("test", io.BytesIO(b"x" * 4096 + b"\n"))

    def test_reject_foreign_download_and_mismatched_checksum(self):
        with tempfile.TemporaryDirectory() as root:
            dest = Path(root) / "file"
            with self.assertRaises(ValueError):
                minecraft.download("https://example.invalid", dest, 64)
            with patch("urllib.request.build_opener") as build:
                response = io.BytesIO(b"bad")
                response.status = 200
                build.return_value.open.return_value = response
                with self.assertRaises(ValueError):
                    minecraft.download("https://piston-data.mojang.com/server", dest, 64, "wrong")


class Operations(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.ports = patch.object(worker, "port_state", return_value="unbound")
        self.ports.start()
        self.temp = tempfile.TemporaryDirectory()
        self.home = Path(self.temp.name)
        self.java = self.home / "java"
        self.java.write_text(FAKE_GAME)
        self.java.chmod(0o700)
        self.cfg = config(java=str(self.java))
        self.provider = providers.Minecraft(self.cfg, self.home)
        self.host = worker.Worker(self.cfg, self.home, self.provider)
        self.mock = patch.object(minecraft, "download", fake_download)
        self.mock.start()
        self.sequence = 100

    async def asyncTearDown(self):
        await self.host.close()
        self.mock.stop()
        self.ports.stop()
        self.temp.cleanup()

    async def run_action(self, action, command="", expected="completed"):
        self.sequence += 1
        reply = self.host.dispatch(packet(action, self.sequence, command))
        self.assertEqual("accepted", reply["code"])
        await asyncio.wait_for(self.host.job, 6)
        self.assertEqual((action, expected), self.host.latest)

    async def test_minecraft_lifecycle_and_preservation(self):
        self.assertEqual("missing", self.host.dispatch(packet("start"))["code"])
        await self.run_action("create")
        self.assertEqual("exists", self.host.dispatch(packet("create"))["code"])
        folder = self.home / "world-data"
        self.assertIn("white-list=true", (folder / "server.properties").read_text())
        (folder / "sentinel").write_text("world")
        linked = self.host.current.resolve()
        with self.assertLogs(level="INFO") as logs:
            await self.run_action("console", "say $(touch untrusted)", "sent")
        self.assertNotIn("untrusted", "".join(logs.output))
        await self.run_action("update")
        self.assertNotEqual(linked, self.host.current.resolve())
        self.assertTrue(self.host.running)
        self.assertEqual("world", (folder / "sentinel").read_text())
        self.assertIn("say $(touch untrusted)\nstop\n", (folder / "received").read_text())
        self.assertFalse((folder / "untrusted").exists())
        await self.run_action("restart")
        await self.run_action("stop")
        await self.run_action("update")
        self.assertFalse(self.host.running)
        await self.run_action("start")
        self.assertTrue(self.host.running)

    async def test_real_unix_transport(self):
        path = str(self.home / "unit.sock")
        try:
            server = await asyncio.start_unix_server(self.host.handle, path, limit=4096)
        except PermissionError:
            self.skipTest("AF_UNIX sockets are disabled in this sandbox")
        async with server:
            reader, writer = await asyncio.open_unix_connection(path)
            writer.write(json.dumps(packet("status")).encode() + b"\n")
            await writer.drain()
            self.assertEqual("status", json.loads(await reader.readline())["code"])
            writer.close()
            await writer.wait_closed()

    async def test_offline_client_busy_replay_and_restart(self):
        reader = asyncio.StreamReader()
        reader.feed_data(json.dumps(packet("create")).encode() + b"\n")
        reader.feed_eof()
        writer = Mock()
        writer.drain = AsyncMock(side_effect=BrokenPipeError())
        with self.assertLogs(level="WARNING"):
            await self.host.handle(reader, writer)
        self.assertEqual("accepted", json.loads(writer.write.call_args.args[0])["code"])
        writer.close.assert_called_once()
        self.assertEqual("busy", self.host.dispatch(packet("stop", 2))["code"])
        self.assertEqual("pending", self.host.dispatch(packet("status"))["result"])
        self.assertEqual("duplicate", self.host.dispatch(packet("create"))["code"])
        await self.host.job
        self.assertTrue(self.host.running)
        await self.run_action("stop")
        self.host.db.execute("INSERT INTO receipt VALUES('50', 'console', 'pending')")
        self.host.db.commit()
        await self.host.close()
        self.host = worker.Worker(self.cfg, self.home, self.provider)
        self.assertEqual("interrupted", self.host.summary("status")["result"])
        self.assertEqual("duplicate", self.host.dispatch(packet("create"))["code"])

    async def test_deployment_failure_preserves_selected_build(self):
        await self.run_action("create")
        original = self.host.current.resolve()
        with patch.object(self.provider, "install", side_effect=OSError("hidden detail")):
            with self.assertLogs(level="ERROR") as logs:
                await self.run_action("update", expected="failed")
        self.assertEqual(original, self.host.current.resolve())
        self.assertTrue(self.host.running)
        self.assertNotIn("hidden detail", "".join(logs.output))

    async def test_stop_failure_never_publishes(self):
        await self.run_action("create")
        with patch.object(self.host, "stop", side_effect=TimeoutError()), patch.object(worker, "publish") as swap:
            with self.assertLogs(level="ERROR"):
                await self.run_action("update", expected="failed")
            swap.assert_not_called()
            self.assertTrue(self.host.running)

    async def test_secret_laboratory_uses_steamcmd_and_terminal(self):
        await self.host.close()
        steam = self.home / "steamcmd"
        steam.write_text("""#!/usr/bin/python3
import sys
from pathlib import Path
assert sys.argv[1] == '+force_install_dir'
assert sys.argv[3:] == ['+login','anonymous','+app_update','996560','validate','+quit']
admin = Path(sys.argv[2])/'LocalAdmin'
admin.write_text(%r)
admin.chmod(0o700)
print("Success! App '996560' fully installed.")
""" % FAKE_GAME)
        steam.chmod(0o700)
        cfg = config(game="scpsl", steamcmd=str(steam), port=7777)
        self.host = worker.Worker(cfg, self.home, providers.SecretLaboratory(cfg, self.home))
        await self.run_action("create")
        await self.run_action("console", "help", "sent")
        await self.run_action("stop")
        self.assertEqual("help\nquit\n", (self.host.current / "received").read_text())
        steam.write_text("#!/bin/sh\nexit 0\n")
        with self.assertLogs(level="ERROR"):
            await self.run_action("update", expected="failed")
        self.assertTrue((self.host.current / "LocalAdmin").exists())


if __name__ == "__main__":
    unittest.main()
