"""Configuration and evidence checks only. These tests never launch Pets."""
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from io import StringIO

import display
from run import configure


class DisplayCases(unittest.TestCase):
    def test_only_cap_changes_in_pair(self):
        low, fast = [display.CASES[key].device() for key in ('cap30', 'cap120')]
        self.assertEqual(low['Graphics']['Fps'], 30)
        self.assertEqual(fast['Graphics']['Fps'], 120)
        fast['Graphics']['Fps'] = 30
        self.assertEqual(low, fast)
        self.assertFalse(low['Graphics']['VSync'])

    def test_coverage_and_no_artificial_scaling(self):
        cases = display.CASES.values()
        self.assertEqual({c.mode for c in cases}, {0, 1, 2})
        self.assertEqual({c.shadows for c in cases}, {0, 1, 2})
        self.assertEqual({c.blur for c in cases}, {False, True})
        self.assertEqual({c.sync for c in cases}, {False, True})
        for case in cases:
            with self.subTest(case=case), TemporaryDirectory() as tmp:
                folder = Path(tmp)
                (folder / 'copy').mkdir()
                configure(folder, 'display', case)
                cfg = (folder / 'copy/override.cfg').read_text(encoding='utf-8')
                self.assertEqual('mode="viewport"' in cfg, case.scaled)
                self.assertEqual(json.loads((folder / 'device.cfg').read_text()), case.device())
                self.assertIn('display.gd', cfg)
                self.assertTrue((folder / 'copy/route.gd').is_file())
                if case.mode != 1:
                    self.assertEqual((case.width, case.height), (0, 0))

    def test_fresh_profile_is_optional_and_only_for_smoke(self):
        with TemporaryDirectory() as tmp:
            folder = Path(tmp)
            (folder / 'copy').mkdir()
            configure(folder, 'smoke', fresh_profile=True)
            cfg = (folder / 'copy/override.cfg').read_text(encoding='utf-8')
            self.assertIn(f'config/custom_user_dir_name="{folder.name}"', cfg)
            self.assertIn('config/use_custom_user_dir=true', cfg)
            configure(folder, 'smoke')
            self.assertNotIn('custom_user_dir', (folder / 'copy/override.cfg').read_text())
            with self.assertRaises(ValueError):
                configure(folder, 'full', fresh_profile=True)

    def test_old_full_profile_preserved(self):
        with TemporaryDirectory() as tmp:
            folder = Path(tmp)
            (folder / 'copy').mkdir()
            configure(folder, 'full')
            cfg = (folder / 'copy/override.cfg').read_text(encoding='utf-8')
            self.assertIn('mode="viewport"', cfg)
            self.assertNotIn('display.gd', cfg)
            self.assertEqual(json.loads((folder / 'device.cfg').read_text()),
                             display.CASES['scaled'].device())

    def test_no_launch_without_explicit_release_and_consent(self):
        with patch.object(display, 'launch') as launch:
            with self.assertRaises(SystemExit), patch('sys.stderr', new=StringIO()):
                display.main(['dummy', 'cap30'])
            launch.assert_not_called()

    def test_missing_or_mismatched_results_rejected(self):
        case = display.CASES['cap30']
        with self.assertRaises(ValueError):
            display.validate(case, {})
        with self.assertRaises(ValueError):
            display.validate(case, {'fps': 120})

    def test_require_complete_route_and_actual_settings(self):
        case = display.CASES['cap30']
        good = dict(fps=30, vsync=False, mode=0, window=[1280,800], render=[1280,800],
                    cursor_errors_px=[0,.2,.5], glove_errors_px=[0,.2,.5], blur=False,
                    shadows=0, map_size=[1280,800], bounce_ticks=57, physics_hz=60,
                    lift_ms=535, peak_m=2.17, bounce_ms=950, fill_ms=4000, night_ms=8000,
                    apple_timer_ms=57000, apple_ms=57010, pear_timer_ms=87500, pear_ms=87505,
                    days=1, first_draw_ms=2000, portions_ms=[1000,2000,3000,4000],
                    trips=[dict(to=target, ms=1500) for target in
                           ['map3','spring','map4','map0','map5','map5']])
        display.validate(case, good)
        for field, value in [('trips', []), ('portions_ms', [1000,3000,2000,4000]),
                             ('shadows', 1), ('first_draw_ms', 0), ('days', 0),
                             ('cursor_errors_px', [0,0,.7]), ('render', [800,500]),
                             ('glove_errors_px', [0,0,.8]), ('bounce_ticks', 0)]:
            with self.subTest(field=field), self.assertRaises(ValueError):
                display.validate(case, dict(good, **{field:value}))

    def test_30_fps_nominal_frames_not_counted_as_50ms_spikes(self):
        self.assertEqual(display.spikes([33333, 33334, 50000, 50001]), 1)


if __name__ == '__main__':
    unittest.main()
