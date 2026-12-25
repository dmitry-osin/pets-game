from pathlib import Path
import tempfile
import unittest

from metrics import frames
from report import group_frames, validate_run, validate_series


class ReportTests(unittest.TestCase):
    def test_frame_groups_overlap_and_truncation_is_rejected(self):
        csv = """us,section,phase,writing,days,laps,active
10000,first,start,0,0,0,1
12000,lap1,forward,1,0,0,2
15000,lap2,book,1,1,1,3
14000,lap3,reverse,0,2,2,4
13000,night3,sleep,0,3,3,5
"""
        data = dict(active=5, laps=3, mornings=3,
                    timings=dict(total=frames([10000, 12000, 15000, 14000, 13000])))
        with tempfile.TemporaryDirectory() as location:
            path = Path(location) / 'frames.csv'
            path.write_text(csv, encoding='utf-8')
            groups, days = group_frames(path, data)
            self.assertEqual(days, {1: {1}, 2: {2}, 3: {3}})
            self.assertEqual(groups['Постановки и сон'], [13000])
            self.assertEqual(groups['Обычная игра'], [10000, 12000, 15000, 14000])
            self.assertEqual(groups['Запись'], [12000, 15000])
            self.assertEqual(groups['Переходы с записью'], [12000])
            self.assertEqual(groups['Все круги'], [12000, 15000, 14000])
            path.write_text(csv.split('13000')[0], encoding='utf-8')
            with self.assertRaises(ValueError):
                group_frames(path, data)

    def test_reject_incomplete_or_short_runs(self):
        data = dict(mode='full', active=1800, mornings=3, laps=20, completed=True, eligible=True)
        validate_run(data, 'T39 DONE full')
        for change in (dict(mode='smoke'), dict(active=1799), dict(mornings=2),
                       dict(completed=False), dict(eligible=False)):
            with self.assertRaises(ValueError):
                validate_run(data | change, 'T39 DONE full')
        with self.assertRaises(ValueError):
            validate_run(data, 'T39 DONE smoke')

    def test_reject_partial_or_mixed_display_series(self):
        with self.assertRaises(ValueError):
            validate_series({}, 'a' * 64)
        from display import CASES
        with self.assertRaisesRegex(ValueError, 'PCK'):
            validate_series({name: {'pck': 'b' * 64} for name in CASES}, 'a' * 64)


if __name__ == '__main__':
    unittest.main()
