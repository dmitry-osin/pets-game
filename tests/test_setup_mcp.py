"""Offline tests for the Windows MCP installer. Author Dmitry Osin."""
import contextlib
import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import tomllib
import unittest
from unittest.mock import patch

SCRIPT = Path(__file__).resolve().parents[1] / "setup-mcp.py"
spec = importlib.util.spec_from_file_location("setup_mcp", SCRIPT)
setup = importlib.util.module_from_spec(spec)
spec.loader.exec_module(setup)

GODOT_VERSION = "4.8.stable.mono.official.6b1d9928d"
STATUS = dict(protocol_version=22, expected_protocol_version=22, up_to_date=True,
              addon_version=[2, 9], blender_version="5.3.1", source="native")


class Workspace(unittest.TestCase):
    def setUp(self):
        folder = self.enterContext(tempfile.TemporaryDirectory(prefix="Проект Pets "))
        self.root = Path(folder).resolve()
        self.enterContext(patch.object(setup, "ROOT", self.root))
        self.output = self.enterContext(contextlib.redirect_stdout(io.StringIO()))
        self.enterContext(patch.dict(os.environ, LOCALAPPDATA=folder, APPDATA=folder, PATH=folder))
        (self.root / "node.exe").touch()
        (self.root / "npm.cmd").touch()
        (self.root / "AGENTS.md").touch()
        tag = hashlib.sha256(str(self.root).casefold().encode()).hexdigest()[:16]
        self.base = self.root / "GodotBlenderMCP" / tag
        self.base.mkdir(parents=True)
        self.marker = self.base / "godot-path.txt"
        self.codex = self.root / ".codex" / "config.toml"
        self.codex.parent.mkdir()
        self.oc = self.root / "opencode.json"
        self.targets = {self.codex: 0, self.oc: 2}
        self.engine = self.root / "Движок Godot.exe"
        self.engine.touch()
        self.specs = setup.server_specs(self.base, str(self.engine))


class ConfigTests(Workspace):
    def test_roundtrip_and_backup_preserve_user_settings(self):
        toml = b'\xef\xbb\xbf# local\r\n[other]\r\nvalue = true\r\n'
        original = b'{"theme":"custom","mcp":{"servers":{"other":{"type":"local"}}}}'
        self.codex.write_bytes(toml)
        self.oc.write_bytes(original)
        setup.apply(setup.prepare(self.targets, self.specs), self.base)
        backup, = self.base.glob("config-*")
        self.assertEqual((backup / "config.toml").read_bytes(), toml)
        self.assertEqual((backup / "opencode.json").read_bytes(), original)
        self.assertTrue(self.codex.read_bytes().startswith(toml))
        parsed = tomllib.loads(self.codex.read_text("utf-8-sig"))
        self.assertTrue(parsed["other"]["value"])
        self.assertEqual(parsed["mcp_servers"]["blender"]["env"]["BLENDER_MCP_SAFE_MODE"], "1")
        data = json.loads(self.oc.read_bytes())
        self.assertEqual(data["theme"], "custom")
        servers = data["mcp"]["servers"]
        self.assertEqual(servers["other"], {"type": "local"})
        self.assertEqual(servers["godot"]["environment"]["GODOT_PATH"], str(self.engine))
        self.assertEqual(setup.prepare(self.targets, self.specs), [])

    def test_opencode_legacy_layout_and_mismatch(self):
        data = setup.opencode_config("{}", 1, self.specs)
        self.assertEqual(json.loads(data)["mcp"]["blender"]["environment"]["DISABLE_TELEMETRY"], "true")
        with self.assertRaises(RuntimeError):
            setup.opencode_config(data, 2, self.specs)
        with self.assertRaises(RuntimeError):
            setup.opencode_config('{"mcp":{"servers":{}}}', 1, self.specs)

    def test_duplicate_keys_cannot_silently_drop_settings(self):
        self.oc.write_bytes(b'{"theme":"one","theme":"two"}')
        with self.assertRaises(ValueError):
            setup.prepare(self.targets, self.specs)

    def test_conflict_does_not_replace_user_command(self):
        self.codex.write_bytes(b'[mcp_servers.blender]\ncommand = "custom"')
        with self.assertRaises(RuntimeError):
            setup.prepare(self.targets, self.specs)
        self.assertFalse(self.oc.exists())

    def test_no_backup_directory_on_noop(self):
        setup.apply([], self.base)
        self.assertEqual(list(self.base.iterdir()), [])

    def test_rolls_back_creation_and_replacement_on_marker_failure(self):
        self.oc.write_bytes(b"{}")
        original = setup.write_config

        def fail_marker(path, payload):
            if path == self.marker:
                raise PermissionError("marker")
            original(path, payload)

        with patch.object(setup, "write_config", fail_marker), \
                patch.object(setup, "engine_path", return_value=str(self.engine)), \
                patch.object(setup, "install_packages", return_value=[]), \
                patch("builtins.input", return_value="y"), \
                patch.object(sys, "argv", ["setup-mcp.py", "--opencode-major", "2"]):
            with self.assertRaisesRegex(PermissionError, "marker"):
                setup.install(setup.arguments(), self.base, self.marker)
        self.assertFalse(self.codex.exists())
        self.assertEqual(self.oc.read_bytes(), b"{}")
        self.assertFalse(self.marker.exists())

    def test_concurrent_edit_kept_and_previous_file_restored(self):
        self.codex.write_bytes(b"# old")
        plans = setup.prepare(self.targets, self.specs)
        self.oc.write_bytes(b"concurrent")
        with self.assertRaises(RuntimeError):
            setup.apply(plans, self.base)
        self.assertEqual(self.codex.read_bytes(), b"# old")
        self.assertEqual(self.oc.read_bytes(), b"concurrent")

    def test_rollback_continues_after_external_deletion(self):
        plans = [(self.codex, None, b"a"), (self.oc, None, b"b"), (self.marker, None, b"c")]
        original = setup.write_config

        def interrupted(path, payload):
            if path == self.marker:
                self.oc.unlink()
                raise KeyboardInterrupt
            original(path, payload)

        with patch.object(setup, "write_config", interrupted), self.assertRaises(KeyboardInterrupt):
            setup.apply(plans, self.base)
        self.assertFalse(self.codex.exists())
        self.assertFalse(self.oc.exists())


class Versions(unittest.TestCase):
    @unittest.skipUnless(os.name == "nt", "Windows batch launcher")
    def test_cmd_launcher_in_unicode_path(self):
        with tempfile.TemporaryDirectory(prefix="Проект Pets ") as folder:
            launcher = Path(folder) / "npm.cmd"
            launcher.write_bytes(b"@echo off\r\necho %1 %2\r\n")
            result = setup.run([launcher, "install", "--ignore-scripts"], folder, capture=True)
            self.assertEqual(result, "install --ignore-scripts")

    def test_major(self):
        for output, major in [
            ("\ufeff\x1b[32mOpenCode v2.4.3\x1b[0m\r\n", 2),
            ("opencode-ai version: 1.8.0-beta.2", 1),
            ("warning\nv2.4.3", 2), ("1.7.0\n2.0.0", None),
            ("Bun 1.4.4", None), ("3.0.0", None), ("", None),
        ]:
            with self.subTest(output=output):
                self.assertEqual(setup.parse_major(output), major)

    def test_stderr_and_bom(self):
        response = subprocess.CompletedProcess([], 0, "\ufeffv2.4.3\n")
        with patch.object(subprocess, "run", return_value=response) as invoke:
            self.assertEqual(setup.read_major("opencode"), 2)
            self.assertIs(invoke.call_args.kwargs["stderr"], subprocess.STDOUT)
            self.assertEqual(invoke.call_args.kwargs["encoding"], "utf-8-sig")

    def test_version_failure_does_not_dump_untrusted_output(self):
        response = subprocess.CompletedProcess([], 1, "v2.4.3\nprivate diagnostic")
        with patch.object(subprocess, "run", return_value=response), \
                contextlib.redirect_stdout(io.StringIO()) as output:
            self.assertIsNone(setup.read_major("opencode"))
        self.assertNotIn("private diagnostic", output.getvalue())
        self.assertIn("--opencode-major", output.getvalue())

    def test_windows_unicode_arguments(self):
        with tempfile.TemporaryDirectory(prefix="Проект Pets ") as folder:
            output = setup.run([sys.executable, "-I", "-B", "-X", "utf8", "-c",
                                "import sys; print(sys.argv[1])", folder], folder, capture=True)
            self.assertEqual(output, folder)

    def test_godot_mono_full_version(self):
        self.assertEqual(setup.probe_version("godot", GODOT_VERSION), GODOT_VERSION)
        for text in ("4.8.stable.official.6b1d9928d", "4.8", "error: " + GODOT_VERSION,
                     "4.8.stable.mono.official.6b1d9928d\nFailed", "3.6.stable.mono"):
            with self.subTest(text=text), self.assertRaises(RuntimeError):
                setup.probe_version("godot", text)

    def test_blender_uses_handshake_not_other_version_numbers(self):
        payload = {"server": "2.6.7", **STATUS}
        text = json.dumps(payload) + "\n\nAdditional guidance"
        self.assertEqual(setup.probe_version("blender", text), "5.3.1")

    def test_invalid_handshakes(self):
        for change in [dict(protocol_version=21), dict(expected_protocol_version=21),
                       dict(protocol_version=9, expected_protocol_version=9),
                       dict(up_to_date=False), dict(blender_version=None),
                       dict(blender_version="Unknown 2.6.7"), dict(source="error")]:
            with self.subTest(change=change), self.assertRaises(RuntimeError):
                setup.probe_version("blender", json.dumps({**STATUS, **change}))
        with self.assertRaises(RuntimeError):
            setup.probe_version("blender", "Error checking addon status: version 2.6.7")


class LocalInstall(Workspace):
    def setUp(self):
        super().setUp()
        self.enterContext(patch.dict(os.environ, BLENDER_USER_ADDONS="", BLENDERMCP_ADDONS_DIR=""))
        self.run_child = subprocess.run
        self.enterContext(patch.object(subprocess, "run", side_effect=AssertionError("unexpected process")))
        self.python = self.base / "venv/Scripts/python.exe"
        site = self.base / "venv/Lib/site-packages"
        self.bundle = site / "blender_mcp/bundled/addon.py"
        self.gm = self.base / "node_modules/@coding-solo/godot-mcp"
        self.addon = self.root / "Blender Foundation/Blender/5.3/scripts/addons/blender_mcp.py"
        for file in (self.python, site / "blender_mcp/__main__.py", site / "blender_mcp/server.py",
                     site / "mcp/__init__.py", self.gm / "build/index.js",
                     self.gm / "build/scripts/godot_operations.gd", self.addon, self.bundle):
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(b"fixture")
        self.cfg = self.base / "venv/pyvenv.cfg"
        self.cfg.write_bytes(b"version_info = 3.11\n")
        self.metadata = site / "mcp_for_blender-2.6.7.dist-info/METADATA"
        self.metadata.parent.mkdir()
        self.metadata.write_bytes(b"Name: mcp-for-blender\nVersion: 2.6.7\n")
        self.manifest = self.gm / "package.json"
        self.manifest.write_bytes(b'{"name":"@coding-solo/godot-mcp","version":"0.1.1"}')
        self.marker.write_bytes(str(self.engine).encode())
        setup.apply(setup.prepare(self.targets, self.specs), self.base)
        self.output.seek(0)
        self.output.truncate()

    def install(self):
        with patch.object(setup, "engine_path", return_value=str(self.engine)), \
                patch("builtins.input", return_value="y"), \
                patch.object(sys, "argv", ["setup-mcp.py", "--opencode-major", "2"]):
            return setup.install(setup.arguments(), self.base, self.marker)

    def files(self):
        return {p: (p.stat().st_mtime_ns, p.read_bytes()) for p in self.root.rglob("*") if p.is_file()}

    def test_second_install_does_not_require_uv_or_npm_or_touch_files(self):
        before = self.files()
        with patch.object(setup, "write_config", side_effect=AssertionError("unexpected write")):
            self.assertTrue(self.install())
        self.assertEqual(self.files(), before)
        self.assertEqual(list(self.base.glob("config-*")), [])

    def test_missing_addon_only_and_rollback_on_config_failure(self):
        self.addon.unlink()
        self.oc.unlink()
        original = setup.write_config

        def fail_opencode(path, payload):
            if path == self.oc:
                raise PermissionError("opencode")
            original(path, payload)

        with patch.object(setup, "write_config", fail_opencode), self.assertRaises(PermissionError):
            self.install()
        self.assertFalse(self.addon.exists())
        self.install()
        self.assertEqual(self.addon.read_bytes(), b"fixture")
        self.assertIn("servers", json.loads(self.oc.read_bytes())["mcp"])

    def test_modified_addon_kept(self):
        self.addon.write_bytes(b"local edits")
        with self.assertRaisesRegex(RuntimeError, "blender_mcp.py"):
            self.install()
        self.assertEqual(self.addon.read_bytes(), b"local edits")

    def test_wrong_python_does_not_reuse_environment(self):
        self.cfg.write_bytes(b"version_info = 3.15.2\n")
        with self.assertRaisesRegex(RuntimeError, "3.11"):
            self.install()

    def test_only_missing_node_package_is_requested_and_verified(self):
        self.manifest.unlink()
        with patch.object(setup, "run", return_value="") as run:
            with self.assertRaisesRegex(RuntimeError, "godot-mcp"):
                self.install()
        command = run.call_args.args[0]
        self.assertEqual(command[-1], "@coding-solo/godot-mcp@0.1.1")
        self.assertIn("--ignore-scripts", command)
        self.assertEqual(run.call_count, 1)

    def test_only_wrong_python_package_is_requested_and_verified(self):
        self.metadata.write_bytes(b"Name: mcp-for-blender\nVersion: 2.6.6\n")
        (self.root / "uv.exe").touch()
        with patch.object(setup, "run", return_value="") as run:
            with self.assertRaisesRegex(RuntimeError, "mcp-for-blender"), contextlib.ExitStack() as backups:
                setup.install_packages(self.base, self.specs, backups)
        self.assertIn("mcp-for-blender==2.6.7", run.call_args.args[0])
        self.assertEqual(run.call_count, 1)

    def check(self, *args):
        with patch.object(sys, "argv", ["setup-mcp.py", "--check", *args]):
            return setup.main()

    def test_check_rejects_mismatched_environment_before_probe(self):
        self.oc.write_text(self.oc.read_text("utf-8").replace("127.0.0.1", "localhost"), "utf-8")
        before = self.files()
        with self.assertRaisesRegex(RuntimeError, "OpenCode"):
            self.check("--opencode-major", "2")
        self.assertEqual(self.files(), before)

    def test_check_catches_missing_codex_config_no_repair(self):
        self.codex.unlink()
        with self.assertRaisesRegex(RuntimeError, "config.toml"):
            self.check("--client", "codex")
        self.assertFalse(self.codex.exists())

    def test_check_does_not_skip_opencode_when_cli_missing(self):
        with patch.object(setup.shutil, "which", return_value=None), \
                self.assertRaisesRegex(RuntimeError, "opencode-major"):
            self.check()

    def test_check_does_not_prompt_on_failed_version_command(self):
        with patch.object(setup, "read_major", return_value=None), \
                patch("builtins.input", side_effect=AssertionError("interactive check")), \
                self.assertRaisesRegex(RuntimeError, "opencode-major"):
            self.check("--client", "both")

    def test_check_respects_client_and_propagates_sdk_exit_code(self):
        self.oc.write_bytes(b"broken")
        before = self.files()
        failed = subprocess.CompletedProcess([], 1, "blender MCP: ошибка", "")
        with patch.object(subprocess, "run", return_value=failed) as child:
            self.assertEqual(self.check("--client", "codex"), 1)
        self.assertIn("blender MCP: ошибка", self.output.getvalue())
        self.assertIn("config.toml", self.output.getvalue())
        self.assertNotIn("opencode.json", self.output.getvalue())
        self.assertEqual(child.call_args.args[0][0], str(self.python))
        self.assertEqual(self.files(), before)

    def test_check_shows_utf8_from_hidden_probe_without_server_logs(self):
        def offline_probe(command, **kwargs):
            options = command[1:-2]
            code = ("import sys\n"
                    "print('private server log', file=sys.stderr)\n"
                    "print('godot MCP SDK OK, версия приложения: 4.8.stable.mono')\n"
                    "print('blender MCP SDK OK, версия приложения: 5.3.1')")
            return self.run_child([sys.executable, *options, "-c", code], **kwargs)

        with patch.object(subprocess, "run", offline_probe):
            self.assertEqual(self.check("--client", "codex"), 0)
        output = self.output.getvalue()
        self.assertIn("версия приложения: 4.8.stable.mono", output)
        self.assertIn("версия приложения: 5.3.1", output)
        self.assertNotIn("private server log", output)

    def test_check_rejects_empty_successful_probe(self):
        with patch.object(subprocess, "run", return_value=subprocess.CompletedProcess([], 0, "", "")):
            with self.assertRaisesRegex(RuntimeError, "MCP SDK"):
                self.check("--client", "codex")

    def test_check_fails_if_marker_points_to_missing_engine(self):
        self.engine.unlink()
        with self.assertRaisesRegex(RuntimeError, "Godot"):
            self.check("--client", "codex")

    def test_check_fails_if_package_is_incomplete(self):
        (self.gm / "build/scripts/godot_operations.gd").unlink()
        with self.assertRaisesRegex(RuntimeError, "godot-mcp"):
            self.check("--client", "codex")

    def test_check_fails_if_addon_is_missing(self):
        self.addon.unlink()
        with self.assertRaisesRegex(RuntimeError, "blender_mcp.py"):
            self.check("--client", "codex")
        self.assertFalse(self.addon.exists())

    def test_shadowed_localappdata_never_installs_a_second_copy(self):
        shadow = self.root / "sandbox"
        with patch.dict(os.environ, LOCALAPPDATA=str(shadow)), \
                patch.object(Path, "home", return_value=self.root), \
                patch.object(sys, "argv", ["setup-mcp.py", "--client", "codex"]), \
                patch("builtins.input", side_effect=AssertionError("unexpected prompt")):
            real = self.root / "AppData/Local/GodotBlenderMCP" / self.base.name
            real.mkdir(parents=True)
            (real / "godot-path.txt").write_bytes(self.marker.read_bytes())
            with self.assertRaisesRegex(RuntimeError, "LOCALAPPDATA"):
                setup.main()
        self.assertFalse(shadow.exists())

    def test_auto_check_detects_alternate_config_even_without_cli(self):
        for relative in ("opencode.jsonc", ".opencode/opencode.json", ".opencode/opencode.jsonc"):
            with self.subTest(relative=relative):
                self.oc.unlink(missing_ok=True)
                path = self.root / relative
                path.parent.mkdir(exist_ok=True)
                path.write_bytes(b"{}")
                with patch.object(setup.shutil, "which", return_value=None), \
                        self.assertRaisesRegex(RuntimeError, "OpenCode"):
                    self.check()
                path.unlink()

    def test_check_verifies_distribution_name(self):
        self.metadata.write_bytes(b"Name: different-package\nVersion: 2.6.7\n")
        with self.assertRaisesRegex(RuntimeError, "mcp-for-blender"):
            self.check("--client", "codex")

    def test_empty_operations_script_is_not_usable(self):
        (self.gm / "build/scripts/godot_operations.gd").write_bytes(b"")
        with self.assertRaisesRegex(RuntimeError, "godot-mcp"):
            self.check("--client", "codex")

    def test_addon_install_explains_activation(self):
        self.addon.unlink()
        self.install()
        self.assertIn(str(self.addon), self.output.getvalue())
        self.assertIn("Add-ons", self.output.getvalue())

    def test_failed_upgrade_restores_packages_and_manifests(self):
        self.metadata.write_bytes(b"Name: mcp-for-blender\nVersion: 2.6.6\n")
        self.manifest.write_bytes(b'{"name":"@coding-solo/godot-mcp","version":"0.1.0"}')
        lock = self.base / "package-lock.json"
        lock.write_bytes(b"old lock")
        original = {p: p.read_bytes() for p in (self.metadata, self.manifest, lock, self.addon)}
        created = self.base / "package.json"

        def partial_update(command, cwd):
            if command[1] == "pip":
                self.metadata.write_bytes(b"Name: mcp-for-blender\nVersion: 2.6.7\n")
                return
            self.manifest.write_bytes(b"partial")
            lock.write_bytes(b"partial lock")
            created.write_bytes(b"new")
            raise OSError("npm failure")

        (self.root / "uv.exe").touch()
        with patch.object(setup, "run", partial_update), self.assertRaisesRegex(OSError, "npm failure"):
            self.install()
        self.assertEqual({p: p.read_bytes() for p in original}, original)
        self.assertFalse(created.exists())

    def test_cancel_keeps_all_files(self):
        self.addon.unlink()
        before = self.files()
        with patch.object(setup, "engine_path", return_value=str(self.engine)), \
                patch("builtins.input", return_value="n"), \
                patch.object(sys, "argv", ["setup-mcp.py", "--opencode-major", "2"]):
            self.assertFalse(setup.install(setup.arguments(), self.base, self.marker))
        self.assertEqual(self.files(), before)

    def test_sdk_timeout_is_distinct_from_failed_installation(self):
        before = self.files()
        with patch.object(subprocess, "run", side_effect=subprocess.TimeoutExpired("probe", 150)), \
                self.assertRaisesRegex(RuntimeError, "MCP SDK"):
            self.check("--client", "codex")
        self.assertEqual(self.files(), before)

    def test_missing_tool_does_not_replace_existing_environment(self):
        self.metadata.unlink()
        original = self.python.stat().st_ino
        with self.assertRaisesRegex(RuntimeError, "uv.exe"):
            self.install()
        self.assertEqual(self.python.stat().st_ino, original)
        self.assertEqual(list(self.base.glob("packages-*")), [])

    def test_unrelated_node_files_untouched_if_python_install_fails(self):
        self.metadata.unlink()
        self.manifest.write_bytes(b"{}")
        original = self.manifest.stat().st_ino
        (self.root / "uv.exe").touch()
        with patch.object(setup, "run", side_effect=OSError("pip error")), \
                self.assertRaisesRegex(OSError, "pip error"):
            self.install()
        self.assertEqual(self.manifest.stat().st_ino, original)

    def test_existing_legacy_addon_does_not_create_second_install(self):
        self.addon.unlink()
        alternate = self.addon.with_name("addon.py")
        alternate.write_bytes(b'bl_info = {"name": "MCP for Blender"}')
        with self.assertRaisesRegex(RuntimeError, "addon.py"):
            self.install()
        self.assertFalse(self.addon.exists())

    def test_empty_install_and_repeat_with_offline_package_fixtures(self):
        self.addon.unlink()
        self.marker.unlink()
        self.codex.unlink()
        self.oc.unlink()
        (self.root / "uv.exe").touch()
        venv = self.base / "venv"
        node = self.base / "node_modules"
        venv.rename(self.root / "python-fixture")
        node.rename(self.root / "node-fixture")
        calls = []

        def install_fixture(command, cwd):
            calls.append(command[1])
            self.assertEqual(cwd, self.base)
            if command[1] == "venv":
                self.assertEqual(command[2:], ["--python", "3.11", venv])
                (self.root / "python-fixture").rename(venv)
            elif command[1] == "pip":
                self.assertIn(self.python, command)
            elif command[1] == "install":
                (self.root / "node-fixture").rename(node)
            else:
                self.fail("Unexpected package command")

        with patch.object(setup, "run", install_fixture):
            self.install()
            before = self.files()
            self.install()
        self.assertEqual(self.files(), before)
        self.assertEqual(calls, ["venv", "pip", "install"])
        self.assertEqual(self.addon.read_bytes(), self.bundle.read_bytes())
        self.assertEqual(self.marker.read_text("utf-8"), str(self.engine))


if __name__ == "__main__":
    unittest.main()
