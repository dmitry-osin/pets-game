import unittest

from metrics import frames, verdict, nearest_sample
from pathlib import Path
from tempfile import TemporaryDirectory
from run import finish_route


class Measurements(unittest.TestCase):
    def test_only_play_counts_towards_live_budget(self):
        from metrics import interval_group, verify_egg
        for phase in ('intro','egg','hatch','naming','sleep','waking'):
            self.assertEqual(interval_group(phase), 'presentation')
        for phase in ('forward','fireflies','bed','rest','album'):
            self.assertEqual(interval_group(phase), 'play')
        egg = dict(Version=23, ProfileId='id', Life=dict(Phase=0, Egg=dict(Steps=0),
                   Story=dict(Generation=1), Color=1, Preferences=dict(Toy=0)))
        self.assertTrue(verify_egg(egg, None))
        self.assertTrue(verify_egg(dict(egg, Life=dict(egg['Life'],Phase=1)), egg))
        self.assertFalse(verify_egg(dict(egg, ProfileId='other'), egg))
        self.assertFalse(verify_egg(dict(egg, Life=dict(egg['Life'], Color=2)), egg))
        self.assertFalse(verify_egg(dict(Version=22), None))

    def test_missing_frame_log_rejects_success(self):
        with TemporaryDirectory() as root:
            self.assertFalse(finish_route(Path(root), 'full', True))

    def test_alignment_uses_shared_time(self):
        samples = [{'ms': 510, 'epoch_ms': 1001510}, {'ms': 1010, 'epoch_ms': 1002010}]
        event = {'ms': 703, 'epoch_ms': 1001980}
        self.assertEqual(nearest_sample(samples, event), (samples[1], 30))

    def test_timing(self):
        sample = frames([10000] * 98 + [20000, 40000])
        self.assertEqual((sample['median_ms'], sample['p99_ms'], sample['max_ms']), (10, 20, 40))
        self.assertAlmostEqual(sample['fps'], 100 / 1.04, places=2)
        self.assertEqual(sample['slow'], 1)
        self.assertEqual(frames([33330, 33331])['slow'], 1)

    def test_cannot_pass_on_time_alone(self):
        for mode, seconds, days, laps, complete in [
            ('rehearse', 2000, 3, 5, True), ('smoke', 2000, 3, 5, True),
            ('full', 1799.99, 3, 5, True), ('full', 1900, 2, 5, True),
            ('full', 1900, 3, 1, True), ('full', 1900, 3, 5, False)]:
            self.assertFalse(verdict(mode, seconds, days, laps, complete))
        self.assertTrue(verdict('full', 1800, 3, 2, True))


if __name__ == '__main__':
    unittest.main()
