"""Install project MCP servers on Windows. Author Dmitry Osin.

Run from the project root or its scripts directory using uv run --no-project --python 3.11 setup-mcp.py
Use --check to verify local files and probe servers via the SDK without installing.
This does not test discovery by the clients. Use --opencode-major 1 or 2 if needed.
Use --client codex or --client opencode to restrict configuration.
"""
import argparse
import asyncio
from contextlib import ExitStack, contextmanager
import hashlib
from importlib.metadata import Distribution
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import tomllib

BLENDER = "2.6.7"
GODOT = "0.1.1"
ADDON_PROTOCOL = 22  # Bundled with mcp-for-blender 2.6.7.
SAFE = {"BLENDER_MCP_SAFE_MODE": "1", "DISABLE_TELEMETRY": "true",
        "BLENDER_HOST": "127.0.0.1", "BLENDER_PORT": "9876"}
FLAGS = getattr(subprocess, "CREATE_NO_WINDOW", 0)


def executable(name):
    result = shutil.which(name)
    if not result:
        raise RuntimeError(f"В PATH отсутствует {name}. Проверьте установку и откройте новый PowerShell.")
    return str(Path(result).absolute())


def run(args, cwd, *, capture=False, env=None, timeout=600):
    result = subprocess.run([str(x) for x in args], cwd=cwd,
                            capture_output=capture, encoding="utf-8-sig", errors="replace",
                            env=env, timeout=timeout, creationflags=FLAGS, check=True)
    return (result.stdout or "").strip()


def engine_path(value):
    path = value or os.getenv("GODOT_PATH") or shutil.which("godot.exe")
    if not path:
        path = input("Полный путь к Godot .NET (.exe, без суффикса _console): ")
    file = Path(path.strip().strip('"').strip("'")).resolve()
    if not file.is_file() or file.suffix.lower() != ".exe":
        raise RuntimeError("Укажите файл Godot .NET через --godot <путь к exe>.")
    version = run([file, "--version"], file.parent, capture=True, timeout=15)
    print("Godot:", version)
    probe_version("godot", version)
    return str(file)


def project_root(folder):
    folder = folder.resolve()
    markers = ("AGENTS.md", "project.godot", ".git", ".agents")
    if folder.name.casefold() == "scripts" and any((folder.parent / m).exists() for m in markers):
        return folder.parent
    return folder


def parse_major(output):
    plain = re.sub(r"\x1b\[[0-?]*[ -/]*[@-~]", "", output).replace("\ufeff", "")
    pattern = (r"(?im)^[ \t]*(?:@?opencode(?:[- /]?(?:ai|cli))?\b[\t :=/-]*)?"
               r"(?:version[\t :=]*)?v?(\d+)\.\d+(?:\.\d+)?"
               r"(?:[-+][\w.+-]+)?(?=[ \t\r\n]|$)")
    versions = set(re.findall(pattern, plain))
    if versions == {"1"} or versions == {"2"}:
        return int(versions.pop())
    return None


def read_major(app):
    try:
        version = subprocess.run([app, "--version"], cwd=ROOT, timeout=20,
                                 stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                 encoding="utf-8-sig", errors="replace", creationflags=FLAGS)
    except (OSError, subprocess.TimeoutExpired) as exc:
        print("Не удалось запустить OpenCode:", exc)
        return None
    if version.returncode == 0:
        detected = parse_major(version.stdout)
        if detected:
            return detected
    print(f"opencode --version вернул код {version.returncode}. "
          "Проверьте доступ к журналу OpenCode или укажите --opencode-major 1 либо 2.")
    return None


def select_major(client):
    print("Не удалось однозначно определить версию OpenCode.")
    hint = " или C для настройки только Codex" if client == "auto" else ""
    choice = input("Укажите 1 для OpenCode 1.x, 2 для 2.x" + hint + " (Enter — отмена): ").strip()
    if choice.lower() == "c" and client == "auto":
        return 0
    if choice in ("1", "2"):
        return int(choice)
    raise RuntimeError("Установка отменена до изменения файлов. Уточните версию OpenCode.")


def opencode_major(args):
    if args.client == "codex":
        return 0
    check_opencode_location()
    if args.opencode_major:
        return args.opencode_major
    app = shutil.which("opencode")
    if not app and args.client == "auto" and not (ROOT / "opencode.json").exists():
        print("OpenCode не найден в PATH. Настраиваю только Codex.")
        return 0
    detected = read_major(app) if app else None
    if not detected and args.check:
        raise RuntimeError("Не удалось определить версию OpenCode. Укажите --opencode-major 1 либо 2.")
    return detected or select_major(args.client)


ROOT = project_root(Path.cwd())


def clients(args):
    major = opencode_major(args)
    configs = {}
    if args.client != "opencode":
        configs[ROOT / ".codex" / "config.toml"] = 0
    if major:
        print(f"OpenCode {major}.x")
        configs[ROOT / "opencode.json"] = major
    return configs


def server_specs(base, godot):
    python = base / "venv" / "Scripts" / "python.exe"
    index = base / "node_modules" / "@coding-solo" / "godot-mcp" / "build" / "index.js"
    return {
        "blender": dict(command=str(python), args=["-I", "-m", "blender_mcp"], env=SAFE),
        "godot": dict(command=executable("node.exe"), args=[str(index)],
                      env={"GODOT_PATH": godot}),
    }


def codex_config(old, specs):
    data = tomllib.loads(old)
    current = data.get("mcp_servers", {})
    result = old
    for name, cfg in specs.items():
        expected = {**cfg, "startup_timeout_sec": 60}
        if name in current:
            if current[name] != expected:
                raise RuntimeError(f"Codex уже содержит другие настройки {name}. Файл сохранён без изменений.")
            continue
        result += f"\n[mcp_servers.{name}]\n"
        for field in ("command", "args", "startup_timeout_sec"):
            result += f"{field} = {json.dumps(expected[field], ensure_ascii=False)}\n"
        result += f"\n[mcp_servers.{name}.env]\n"
        for key, value in cfg["env"].items():
            result += f"{key} = {json.dumps(value, ensure_ascii=False)}\n"
    if tomllib.loads(result).get("mcp_servers") != {
            **current, **{k: {**v, "startup_timeout_sec": 60} for k, v in specs.items()}}:
        raise RuntimeError("Ошибка проверки TOML.")
    return result


def unique_keys(pairs):
    data = dict(pairs)
    if len(data) != len(pairs):
        raise ValueError("Повторяющийся ключ в opencode.json. Файл не изменён.")
    return data


def opencode_config(old, major, specs):
    data = json.loads(old or "{}", object_pairs_hook=unique_keys)
    mcp = data.setdefault("mcp", {})
    if major == 2 and any(isinstance(v, dict) and "type" in v for v in mcp.values()):
        raise RuntimeError("Обнаружена конфигурация MCP для OpenCode 1.x. Проверьте версию.")
    if major == 1 and "servers" in mcp:
        raise RuntimeError("Обнаружена конфигурация MCP для OpenCode 2.x. Проверьте версию.")
    entries = mcp.setdefault("servers", {}) if major == 2 else mcp
    for name, cfg in specs.items():
        spec = {"type": "local", "command": [cfg["command"], *cfg["args"]],
                "environment": cfg["env"]}
        if name in entries and entries[name] != spec:
            raise RuntimeError(f"OpenCode уже содержит другие настройки {name}.")
        entries[name] = spec
    return old if old and json.loads(old) == data else json.dumps(data, ensure_ascii=False, indent=2) + "\n"


def snapshot(path):
    if path.is_symlink() or path.resolve().parent != path.parent:
        raise RuntimeError(f"Проверьте перенаправление пути {path}.")
    try:
        return path.read_bytes()
    except FileNotFoundError:
        return None


def check_opencode_location():
    alternatives = ("opencode.jsonc", ".opencode/opencode.json", ".opencode/opencode.jsonc")
    if any((ROOT / path).exists() for path in alternatives):
        raise RuntimeError("Найдена другая конфигурация OpenCode. Можно использовать --client codex.")


def prepare(configs, specs):
    plans = []
    for path, major in configs.items():
        if major:
            check_opencode_location()
        before = snapshot(path)
        old = (before or b"").decode("utf-8-sig")
        new = opencode_config(old, major, specs) if major else codex_config(old, specs)
        if old != new:
            if "\r\n" in old:
                new = new.replace("\r\n", "\n").replace("\n", "\r\n")
            encoding = "utf-8-sig" if (before or b"").startswith(b"\xef\xbb\xbf") else "utf-8"
            plans.append((path, before, new.encode(encoding)))
    return plans


def write_config(path, payload):
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = tempfile.NamedTemporaryFile(dir=path.parent, delete=False)
    try:
        with tmp:
            tmp.write(payload)
        os.replace(tmp.name, path)
    finally:
        Path(tmp.name).unlink(missing_ok=True)


def rollback(done, error):
    for path, before, after in reversed(done):
        try:
            current = snapshot(path)
            if current == before:
                continue
            if current != after:
                raise RuntimeError("файл изменён извне")
            if before is None:
                path.unlink()
            else:
                write_config(path, before)
        except (OSError, RuntimeError) as exc:
            error.add_note(f"Не удалось восстановить {path}: {exc}")


def apply(plans, base):
    backup = None
    done = []
    try:
        for path, before, after in plans:
            if snapshot(path) != before:
                raise RuntimeError(f"Файл изменился во время установки: {path}")
            if before is not None:
                if backup is None:
                    backup = Path(tempfile.mkdtemp(prefix="config-", dir=base))
                    print("Копии прежних файлов:", backup)
                (backup / path.name).write_bytes(before)
            done.append((path, before, after))
            write_config(path, after)
            print("Записан", path)
    except (Exception, KeyboardInterrupt) as error:
        rollback(done, error)
        raise


def check_venv(base):
    venv = base / "venv"
    cfg = venv / "pyvenv.cfg"
    if not (venv / "Scripts/python.exe").is_file() or not cfg.is_file():
        raise RuntimeError(f"Отсутствует или повреждено окружение Python 3.11 в {venv}.")
    if not re.search(r"(?m)^(?:version_info|version)\s*=\s*3\.11(?:\.|$)", cfg.read_text("utf-8")):
        raise RuntimeError(f"Ожидается Python 3.11. Проверьте {cfg}.")


def blender_ready(site):
    info = site / f"mcp_for_blender-{BLENDER}.dist-info"
    if not (info / "METADATA").is_file():
        return False
    package = Distribution.at(info)
    if package.name != "mcp-for-blender" or package.version != BLENDER:
        return False
    files = ("mcp/__init__.py", "blender_mcp/__main__.py", "blender_mcp/server.py",
             "blender_mcp/bundled/addon.py")
    return all((site / file).is_file() and (site / file).stat().st_size for file in files)


def godot_ready(index):
    manifest = index.parent.parent / "package.json"
    if not manifest.is_file():
        return False
    package = json.loads(manifest.read_bytes())
    operations = index.parent / "scripts/godot_operations.gd"
    return (package.get("name") == "@coding-solo/godot-mcp" and package.get("version") == GODOT
            and index.is_file() and index.stat().st_size > 0
            and operations.is_file() and operations.stat().st_size > 0)


def addon_folders():
    override = os.getenv("BLENDER_USER_ADDONS") or os.getenv("BLENDERMCP_ADDONS_DIR")
    if override:
        return [Path(override).expanduser().absolute()]
    root = Path(os.environ["APPDATA"]).resolve() / "Blender Foundation/Blender"
    versions = [p for p in root.glob("*") if re.fullmatch(r"\d+\.\d+", p.name) and p.is_dir()]
    if not versions:
        raise RuntimeError("Не найден профиль Blender. Откройте Blender или задайте BLENDERMCP_ADDONS_DIR.")
    newest = max(versions, key=lambda p: tuple(map(int, p.name.split("."))))
    return [newest / "scripts/addons", newest / "extensions/user_default"]


def addon_path():
    folders = addon_folders()
    existing = []
    for folder in folders:
        for path in (*folder.glob("*.py"), *folder.glob("*/__init__.py")):
            if path.name.casefold() == "blender_mcp.py":
                existing.append(path)
                continue
            # Detect renamed legacy installs without importing user scripts.
            with path.open("rb") as stream:
                header = stream.read(8192)
            if re.search(rb"""['"]name['"]\s*:\s*['"](?:MCP for Blender|Blender MCP)['"]""", header):
                raise RuntimeError(f"Уже найден другой аддон MCP for Blender в {path}.")
    if len(existing) > 1:
        raise RuntimeError("Найдено несколько копий blender_mcp.py. Проверьте профиль Blender.")
    return existing[0] if existing else folders[0] / "blender_mcp.py"


def addon_changes(site):
    # Stage only the bundled file so addon and client configs share one rollback.
    target = addon_path()
    before = snapshot(target)
    bundled = (site / "blender_mcp/bundled/addon.py").read_bytes()
    if before == bundled:
        return []
    if before is not None:
        raise RuntimeError(f"Существующий аддон отличается от поставляемого. Проверьте {target}.")
    return [(target, None, bundled)]


@contextmanager
def package_backup(base, *names):
    # Keep the venv at its original path: Windows launchers embed absolute paths.
    paths = [base / name for name in names]
    base.mkdir(parents=True, exist_ok=True)
    backup = Path(tempfile.mkdtemp(prefix="packages-", dir=base))
    for path in paths:
        if path.is_symlink() or path.resolve() != path:
            raise RuntimeError(f"Проверьте перенаправление пути {path}.")
        if path.is_dir():
            shutil.copytree(path, backup / path.name, symlinks=True)
        elif path.exists():
            shutil.copy2(path, backup / path.name)
    print("Резервный каталог пакетов:", backup)
    try:
        yield
    except (Exception, KeyboardInterrupt) as error:
        for path in reversed(paths):
            try:
                saved = backup / path.name
                if path.exists():
                    path.rename(backup / ("failed-" + path.name))
                if saved.exists():
                    saved.rename(path)
            except OSError as exc:
                error.add_note(f"Проверьте восстановление {path} из {backup}: {exc}")
        raise


def install_packages(base, specs, backups):
    python = Path(specs["blender"]["command"])
    site = base / "venv/Lib/site-packages"
    index = Path(specs["godot"]["args"][0])
    if (base / "venv").exists():
        check_venv(base)
    if not blender_ready(site):
        uv = executable("uv.exe")
        backups.enter_context(package_backup(base, "venv"))
        if not python.is_file():
            run([uv, "venv", "--python", "3.11", base / "venv"], base)
            check_venv(base)
        run([uv, "pip", "install", "--python", python,
             "--reinstall-package", "mcp-for-blender", "mcp-for-blender==" + BLENDER], base)
        if not blender_ready(site):
            raise RuntimeError(f"Не удалось подтвердить установку mcp-for-blender {BLENDER}.")
    changes = addon_changes(site)
    if not godot_ready(index):
        npm = executable("npm.cmd")
        backups.enter_context(package_backup(base, "node_modules", "package.json", "package-lock.json"))
        run([npm, "install", "--prefix", ".", "--ignore-scripts", "--no-audit",
             "--no-fund", "--save-exact", "@coding-solo/godot-mcp@" + GODOT], base)
        if not godot_ready(index):
            raise RuntimeError(f"Не удалось подтвердить установку @coding-solo/godot-mcp {GODOT}.")
    return changes


def probe_version(name, text):
    text = text.strip()
    if name == "godot":
        if not re.fullmatch(r"4\.\d+(?:\.\d+)?\.[\w-]+\.mono(?:\.[\w-]+)*", text):
            raise RuntimeError("Ожидается полная версия Godot 4 .NET (mono). Проверьте GODOT_PATH.")
        return text

    # The server may append guidance after the JSON handshake.
    try:
        status, _ = json.JSONDecoder().raw_decode(text)
    except ValueError as exc:
        raise RuntimeError("Нет ответа аддона. Проверьте Blender и подключение на 127.0.0.1:9876.") from exc
    if not isinstance(status, dict) or status.get("source") != "native":
        raise RuntimeError("Аддон Blender не подтвердил подключение.")
    if (status.get("up_to_date") is not True
            or status.get("protocol_version") != ADDON_PROTOCOL
            or status.get("expected_protocol_version") != ADDON_PROTOCOL):
        raise RuntimeError(f"Не совпадает версия протокола Blender MCP. Ожидается {ADDON_PROTOCOL}.")
    version = status.get("blender_version")
    if not isinstance(version, str) or not re.fullmatch(r"\d+\.\d+\.\d+(?: [\w .-]+)?", version):
        raise RuntimeError("Аддон не вернул версию Blender.")
    return version


async def probe(name, cfg):
    from mcp import ClientSession, StdioServerParameters
    from mcp.client.stdio import stdio_client
    tool = "get_addon_status" if name == "blender" else "get_godot_version"
    server = StdioServerParameters(**cfg)
    async with asyncio.timeout(60):
        async with stdio_client(server) as (read, write):
            async with ClientSession(read, write) as session:
                await session.initialize()
                available = {x.name for x in (await session.list_tools()).tools}
                if tool not in available:
                    raise RuntimeError(f"Нет инструмента {tool}")
                result = await session.call_tool(tool, arguments={})
                text = " ".join(getattr(c, "text", "") for c in result.content)
                if result.isError:
                    raise RuntimeError(f"Нет ответа от приложения через {tool}")
                return probe_version(name, text)


def smoke(specs):
    failed = []
    for name in ("godot", "blender"):
        try:
            print(name, "MCP SDK OK, версия приложения:", asyncio.run(probe(name, specs[name])))
        except Exception as exc:
            while isinstance(exc, BaseExceptionGroup):
                exc = exc.exceptions[0]
            print(name, "MCP: проверка не пройдена.", type(exc).__name__, str(exc)[:240])
            failed.append(name)
    return int(bool(failed))


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", help="Path to Godot .NET executable")
    parser.add_argument("--client", choices=["auto", "both", "codex", "opencode"], default="auto")
    parser.add_argument("--opencode-major", type=int, choices=[1, 2])
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--probe", action="store_true", help=argparse.SUPPRESS)
    return parser.parse_args()


def install(args, base, marker):
    print("Проект:", ROOT)
    targets = clients(args)
    previous = snapshot(marker)
    godot = engine_path(args.godot or (previous or b"").decode("utf-8"))
    specs = server_specs(base, godot)
    plans = prepare(targets, specs)
    if previous != godot.encode("utf-8"):
        plans.append((marker, previous, godot.encode("utf-8")))
    print("Конфигурации:", *targets)
    print("Пакеты:", base)
    print("Отсутствующий аддон Blender будет установлен. Сохраните работу и закройте Blender.")
    if input("Продолжить? [y/N] ").strip().lower() not in ("y", "yes", "да"):
        return False
    with ExitStack() as backups:
        addon = install_packages(base, specs, backups)
        apply(addon + plans, base)
    if addon:
        print(f"Аддон установлен в {addon[0][0]}. В Blender откройте Edit > Preferences > Add-ons, "
              "включите MCP for Blender и при необходимости запустите сервер в боковой панели 3D Viewport.")
    print("Конфигурации готовы. Перезапустите клиент после проверки.")
    input("Откройте Blender, дождитесь запуска аддона и нажмите Enter для проверки MCP. ")
    return True


def installation_base():
    tag = hashlib.sha256(str(ROOT).casefold().encode()).hexdigest()[:16]
    relative = Path("GodotBlenderMCP") / tag
    base = Path(os.environ["LOCALAPPDATA"]).resolve() / relative
    usual = Path.home() / "AppData/Local" / relative
    if base.resolve() != usual.resolve() and (usual / "godot-path.txt").is_file():
        raise RuntimeError(f"LOCALAPPDATA указывает на другой каталог. Установка найдена в {usual}. "
                           "Запустите из пользовательского PowerShell.")
    return base


def check_installation(args, base, marker):
    previous = snapshot(marker)
    if not previous:
        raise RuntimeError(f"Установка не найдена в {base}. Проверьте LOCALAPPDATA.")
    godot = Path(previous.decode("utf-8"))
    if not godot.is_absolute() or godot.suffix.lower() != ".exe" or not godot.is_file():
        raise RuntimeError(f"Путь к Godot в {marker} недействителен.")
    targets = clients(args)
    specs = server_specs(base, str(godot))
    missing = prepare(targets, specs)
    if missing:
        raise RuntimeError(f"Отсутствуют настройки MCP в {missing[0][0]}.")
    print("Конфигурации проверены:", *targets)
    check_venv(base)
    site = base / "venv/Lib/site-packages"
    if not blender_ready(site):
        raise RuntimeError(f"Проверьте установку mcp-for-blender {BLENDER}.")
    if not godot_ready(Path(specs["godot"]["args"][0])):
        raise RuntimeError(f"Проверьте установку @coding-solo/godot-mcp {GODOT}.")
    changes = addon_changes(site)
    if changes:
        raise RuntimeError(f"Не найден аддон {changes[0][0]}.")
    print("Файлы пакетов и аддон проверены.")


def run_probe(python):
    print("Проверка через MCP SDK. Обнаружение серверов клиентами проверяется отдельно.")
    # Isolated Python ignores PYTHONUTF8. Hidden Windows children need explicit pipes.
    command = [str(python), "-I", "-X", "utf8", str(Path(__file__).resolve()), "--probe"]
    try:
        result = subprocess.run(command, capture_output=True, encoding="utf-8", errors="replace",
                                creationflags=FLAGS, timeout=150)
    except subprocess.TimeoutExpired as exc:
        raise RuntimeError("Истекло время проверки MCP SDK. Проверьте ограничения среды и запуск серверов. "
                           "Результат диагностики не отменяет установку.") from exc
    summary = (result.stdout or "").strip()
    if summary:
        print(summary)
    elif result.returncode == 0:
        raise RuntimeError("MCP SDK завершил проверку без результатов.")
    else:
        print(f"MCP SDK не вернул результаты. Код завершения {result.returncode}.", file=sys.stderr)
    return result.returncode


def main():
    args = arguments()
    if os.name != "nt":
        raise RuntimeError("Запускайте установщик на Windows.")
    if not any((ROOT / x).exists() for x in ("AGENTS.md", "project.godot", ".git", ".agents")):
        raise RuntimeError("Запустите из корня проекта с AGENTS.md.")
    base = installation_base()
    marker = base / "godot-path.txt"
    if args.probe:
        return smoke(server_specs(base, marker.read_text(encoding="utf-8")))
    if args.check:
        check_installation(args, base, marker)
    elif not install(args, base, marker):
        return 0
    return run_probe(base / "venv/Scripts/python.exe")


if __name__ == "__main__":
    for stream in (sys.stdout, sys.stderr):
        if stream and not stream.isatty():
            stream.reconfigure(encoding="utf-8")
    try:
        sys.exit(main())
    except (Exception, KeyboardInterrupt) as error:
        print("Остановлено:", error, file=sys.stderr)
        for note in getattr(error, "__notes__", []):
            print(note, file=sys.stderr)
        sys.exit(1)
