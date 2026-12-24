from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

import prepare


class ManualRelease(unittest.TestCase):
    def test_isolated_profile_in_copy_only(self):
        source = prepare.ROOT / 'game/project.godot'
        original = source.read_bytes()
        with TemporaryDirectory() as temp:
            root = Path(temp)
            project = root / 'project.godot'
            project.write_bytes(original)
            profile = prepare.isolate(project, 'abc1234', root)
            self.assertEqual(profile.name, 'Pets-0.2-Review-abc1234')
            self.assertFalse(profile.exists())
            text = project.read_text(encoding='utf-8')
            self.assertIn('config/use_custom_user_dir=true', text)
            self.assertIn('config/custom_user_dir_name="Pets-0.2-Review-abc1234"', text)
            self.assertEqual(original, source.read_bytes())
            with self.assertRaises(ValueError):
                prepare.isolate(project, 'different', root)

    def test_reject_existing_world_and_unsafe_names(self):
        with TemporaryDirectory() as temp:
            root = Path(temp)
            project = root / 'project.godot'
            original = '[application]\nconfig/version="0.2"\n'
            project.write_text(original)
            (root / 'Pets-0.2-Review-existing').mkdir()
            for name in ('existing', '', '../../live', 'x/y', 'x"'):
                with self.assertRaises(ValueError):
                    prepare.isolate(project, name, root)
            self.assertEqual(project.read_text(), original)

    def test_reject_unverified_template(self):
        with TemporaryDirectory() as temp:
            root = Path(temp)
            fake = root / 'windows_release_x86_64.exe'
            fake.write_bytes(b'wrong version')
            with self.assertRaises(ValueError):
                prepare.prepare_template(fake, root / 'copy.exe')
            self.assertFalse((root / 'copy.exe').exists())


if __name__ == '__main__':
    unittest.main()
