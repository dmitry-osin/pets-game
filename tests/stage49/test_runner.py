"""Fast checks without Godot or an installed export."""
import tempfile
import unittest
from pathlib import Path

from run import CASES, passed, new_world, script_for, command, prepare_release
from fixtures import corrupt, read_world, orchard


class RunnerTests(unittest.TestCase):
    def test_full_orchard_keeps_all_fruit_on_the_play_area(self):
        data = dict(Basket=dict(Counts=['0']*14, Outside=[]))
        orchard(data, 'full')
        fruit = data['Basket']['Outside']
        self.assertEqual(len(fruit), 14)
        self.assertEqual(len({item['Id'] for item in fruit}), 14)
        self.assertTrue(all(abs(item['Position']['Z']) < 2.6 for item in fruit))

    def test_require_success_and_clean_exit(self):
        for log in ('PASS exit', '49/Test failures=0\n'):
            self.assertTrue(passed(0, log))
            self.assertFalse(passed(1, log))
            for error in ('FAIL action', 'WARNING: invalid', 'SCRIPT ERROR: bad',
                          'Exception', 'failures=1'):
                self.assertFalse(passed(0, log + '\n' + error))
        for log in ('', 'failures=01', 'PETS_READY', 'PASSIVE'):
            self.assertFalse(passed(0, log))

    def test_catalog(self):
        for case in CASES.values():
            self.assertTrue(script_for(case).is_file(), case)
        self.assertEqual(CASES['trip49'].runs, 2)
        self.assertEqual(CASES['apple19'].runs, 3)

    def test_profile_is_fresh_and_flags_are_user_arguments(self):
        with tempfile.TemporaryDirectory() as location:
            base = Path(location)
            one = new_world('trip49', base)
            two = new_world('trip49', base)
            self.assertNotEqual(one, two)
            self.assertTrue((one / '.pets-test').is_file())
            args = command(CASES['trip49'], one, 1, False)
            self.assertEqual(args[args.index('--') + 1:], ['--pets-test-root=' + str(one)])
            self.assertIn('--windowed', args)
            self.assertIn('--headless', args)

    def test_corruption_only_in_copy(self):
        with tempfile.TemporaryDirectory() as location:
            base = Path(location)
            src, dst = new_world('trip49', base), new_world('bad49', base)
            (src / 'world/art').mkdir(parents=True)
            for name in ('world.json', 'previous-1.json', 'art/work.json'):
                (src / 'world' / name).write_text('{"Version":22}')
            corrupt(src, dst, True)
            self.assertEqual(read_world(src)['Version'], 22)
            self.assertEqual((dst / 'world/art/work.json').read_text(), '{"Version":22}')
            for name in ('world.json', 'previous-1.json'):
                self.assertNotEqual((dst / 'world' / name).read_bytes(),
                                    (src / 'world' / name).read_bytes())

    def test_refuse_instrumented_release(self):
        with tempfile.TemporaryDirectory() as location:
            release = Path(location)
            for name in ('Pets.exe', 'Pets.pck', 'override.cfg'):
                (release / name).touch()
            with self.assertRaises(ValueError):
                prepare_release(release)


if __name__ == '__main__':
    unittest.main()
