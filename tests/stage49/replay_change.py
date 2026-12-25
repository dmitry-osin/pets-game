"""Launch one isolated play session from a day-15 world. Standalone for pythonw."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile


def copy_start(backup, root):
    if root.parent != Path(tempfile.gettempdir()).resolve() or not root.name.startswith('Pets-test-'):
        raise ValueError('Ожидалась временная папка игры.')
    world = root / 'world'
    shutil.copytree(backup, world)
    state = json.loads((world / 'world.json').read_text(encoding='utf-8-sig'))
    life = state['Life']
    if (state['Version'] != 23 or state['Pet']['Day'] != 15 or life['Phase'] != 4
            or life.get('Change') or state['Route']['Origin']['Place'] != 6
            or not life['Readiness']['Day']):
        raise ValueError('Нужна копия 15-го дня до выбора веточки.')
    key = life['FirstPage']
    if len(key) != 64 or any(c not in '0123456789ABCDEF' for c in key):
        raise ValueError('Не найдена первая страница истории.')
    page = world / 'stories' / (key + '.page')
    if hashlib.sha256(page.read_bytes()).hexdigest().upper() != key:
        raise ValueError('Повреждена первая страница истории.')
    (root / '.pets-test').touch()
    (root / '.pets-v23').touch()


def play(build, backup):
    if (build / 'override.cfg').exists() or not (build / 'Pets.pck').is_file():
        raise ValueError('Нужна обычная сборка Pets 0.3.')
    with tempfile.TemporaryDirectory(prefix='Pets-test-replay03-') as folder:
        root = Path(folder).resolve()
        copy_start(backup, root)
        subprocess.run([build / 'Pets.exe', '--', '--pets-test-root=' + str(root)],
                       cwd=build, check=True)


if __name__ == '__main__':
    try:
        play(*(Path(arg).resolve() for arg in sys.argv[1:]))
    except Exception as error:
        if sys.stderr is not None:
            raise
        import ctypes
        ctypes.windll.user32.MessageBoxW(None, str(error), 'Перед превращением 0.3', 16)
        sys.exit(1)
