"""Fast checks without Godot or an installed export."""
import tempfile
import unittest
from pathlib import Path

from run import CASES, passed, new_world, script_for, command, prepare_release
from fixtures import corrupt, read_world, orchard, overflow


class RunnerTests(unittest.TestCase):
    def test_release_includes_preloaded_geometry_helpers(self):
        from unittest.mock import patch
        with tempfile.TemporaryDirectory() as folder:
            release = Path(folder) / 'release'
            stage = Path(folder) / 'stage'
            (release / 'data_Pets_windows_x86_64').mkdir(parents=True)
            for name in ('Pets.exe', 'Pets.pck', 'data_Pets_windows_x86_64/Pets.dll',
                         'data_Pets_windows_x86_64/Pets.Rules.dll'):
                (release / name).touch()
            with patch('run.tempfile.mkdtemp', return_value=str(stage)):
                self.assertEqual(prepare_release(release), stage)
            for path in ('flight/Wings.gd', 'nest/Opening.gd'):
                self.assertTrue((stage / 'tests' / path).is_file(), path)

    def test_previous_gifts_and_birth_belong_to_same_profile(self):
        import json
        from fixtures import load, reward_copy
        with tempfile.TemporaryDirectory() as location:
            src = new_world('morning03', location)
            (src / '.pets-v23').touch()
            pages = src / 'world/stories'
            pages.mkdir(parents=True)
            (pages / 'first.page').write_text('{"Birth":{"Color":0}}', encoding='utf-8')
            state = {'Version': 23, 'Pet': {'Day': 1}, 'Prompts': {},
                     'Route': {'Origin': {'Place': 5}, 'Target': {'Place': 5}},
                     'Life': {'Phase': 4, 'Readiness': {}, 'FirstPage': 'first', 'Color': 0,
                              'Preferences': {}, 'Discoveries': 0,
                              'Story': {'ProfileId': 'example', 'Generation': 1}}}
            (src / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
            for name, count in [('ballgift03', 2), ('roomgift03', 5), ('direct03', 9), ('limit03', 24)]:
                dst = new_world(name, location)
                reward_copy(dst, src, name)
                life = load(dst / 'world/world.json')['Life']
                page = load(dst / 'world/stories' / (life['FirstPage'] + '.page'))
                self.assertEqual(page['Story'], life['Story'])
                self.assertEqual(page['Story']['Generation'], count+1)
                history = life['Rewards']['Grants']
                self.assertEqual(len(history), count)
                self.assertEqual(life['Rewards']['Wear']['Quilt'], any(g['Item'] == 4 for g in history))
                self.assertTrue(all(g['Offer']['Story']['ProfileId']=='example' for g in history))
                self.assertEqual(len(life['Rewards']['Places']), 24 if name == 'limit03' else 0)
            for name, phase in [('buds9', 4), ('reviewgifts03', 13)]:
                dst = new_world(name, location)
                reward_copy(dst, src, name)
                life = load(dst / 'world/world.json')['Life']
                ledger = life['Rewards']
                self.assertEqual(life['Phase'], phase)
                self.assertEqual(life['Story']['Generation'], 10)
                self.assertEqual([g['Item'] for g in ledger['Grants']], list(range(1, 10)))
                for i, grant in enumerate(ledger['Grants'], 1):
                    end = dst / 'world/stories' / (grant['Ending'] + '.ending')
                    self.assertEqual(load(end)['Story']['Generation'], i)
                    self.assertEqual(end.read_bytes(), end.with_suffix('.backup').read_bytes())
                if phase == 13:
                    self.assertEqual(ledger['Offer']['Story'], life['Story'])
                    self.assertEqual(ledger['Offer']['Boxes'], dict(Direct=True, Left=7, Middle=8, Right=9))
                    self.assertFalse(any(ledger['Wear'].values()))
                else:
                    self.assertIsNone(ledger['Offer'])
            self.assertEqual(load(src / 'world/world.json'), state)

    def test_change_palettes_keep_birth_page_consistent(self):
        import hashlib
        import json
        from fixtures import load, prepare
        with tempfile.TemporaryDirectory() as location:
            src = new_world('morning03', location)
            (src / '.pets-v23').touch()
            pages = src / 'world/stories'
            pages.mkdir(parents=True)
            data = b'{"Birth":{"Color":0}}'
            original = hashlib.sha256(data).hexdigest().upper()
            (pages / (original + '.page')).write_bytes(data)
            state = {'Version': 23, 'Pet': {'Day': 1}, 'Prompts': {},
                     'Route': {'Origin': {'Place': 5}, 'Target': {'Place': 5}},
                     'Life': {'Phase': 4, 'Readiness': {}, 'FirstPage': original, 'Color': 0}}
            (src / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
            for name in ('flight03', 'dewmint03', 'staramber03'):
                dst = new_world(name, location)
                prepare(dst, CASES[name].fixture, lambda _: src, None)
                saved = load(dst / 'world/world.json')
                life = saved['Life']
                self.assertEqual(saved['Route']['Origin']['Place'], 6)
                self.assertEqual(life['Color'], ('flight03', 'dewmint03', 'staramber03').index(name))
                for ext in ('.page', '.reserve'):
                    page = dst / 'world/stories' / (life['FirstPage'] + ext)
                    self.assertEqual(hashlib.sha256(page.read_bytes()).hexdigest().upper(), life['FirstPage'])
                    self.assertEqual(load(page)['Birth']['Color'], life['Color'])
            self.assertEqual(load(src / 'world/world.json'), state)
            self.assertEqual((pages / (original + '.page')).read_bytes(), data)

    def test_growth_uses_a_copy_of_first_morning(self):
        import json
        from fixtures import GROWTH_DAYS, load, prepare
        with tempfile.TemporaryDirectory() as location:
            src = new_world('morning03', location)
            (src / '.pets-v23').touch()
            (src / 'world/stories').mkdir(parents=True)
            (src / 'world/stories/page').write_bytes(b'birth')
            state = {'Version': 23, 'Pet': {'Day': 1}, 'Prompts': {},
                     'Life': {'Phase': 4, 'Readiness': {'Day': 0, 'Invited': False}}}
            (src / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
            for name, day in GROWTH_DAYS.items():
                root = new_world(name, location)
                prepare(root, CASES[name].fixture, lambda _: src, None)
                data = load(root / 'world/world.json')
                self.assertTrue((root / '.pets-v23').is_file())
                self.assertEqual((root / 'world/stories/page').read_bytes(), b'birth')
                self.assertEqual(data['Pet']['Day'], day)
                self.assertEqual(data['DaysLived'], day - 1)
                self.assertEqual(data['Life']['Readiness']['Invited'], day > 10)
            self.assertEqual(load(src / 'world/world.json'), state)
            with self.assertRaises(ValueError):
                prepare(Path(location), 'age03', lambda _: src, None)

    def test_birth_fixture_starts_empty(self):
        from fixtures import prepare
        with tempfile.TemporaryDirectory() as location:
            for name in ('egg03', 'hatch03', 'intro03', 'morning03', 'name03', 'quiet03',
                         'houseflight03', 'gardenflight03', 'treeflight03', 'closeflight03'):
                root = new_world(name, location)
                prepare(root, CASES[name].fixture, None, None)
                self.assertTrue((root / '.pets-v23').is_file())
                self.assertTrue((root / '.pets-test').is_file())
                self.assertFalse((root / 'world/world.json').exists())
                self.assertEqual((root / 'settings.cfg').exists(), name == 'quiet03')

    def test_generation_fixture_is_opt_in(self):
        from fixtures import prepare
        with tempfile.TemporaryDirectory() as location:
            src = new_world('trip49', location)
            (src / 'world/art').mkdir(parents=True)
            data = b'{"Version":22,"Revision":12}'
            (src / 'world/world.json').write_bytes(data)
            (src / 'world/art/one.original').write_bytes(b'pixels')
            for name in ('base03', 'store03', 'import03', 'guard03'):
                dst = new_world(name, location)
                prepare(dst, name, lambda case: src, None)
                self.assertEqual((dst / '.pets-v23').exists(), name != 'base03')
                self.assertEqual((dst / 'world/art/one.original').read_bytes(), b'pixels')
                self.assertEqual((dst / 'reference.json').read_bytes(), data)
                if name == 'guard03':
                    self.assertIn(b'"Version": 24', (dst / 'world/world.json').read_bytes())
            self.assertEqual((src / 'world/world.json').read_bytes(), data)
            self.assertFalse((src / '.pets-v23').exists())

    def test_grove_fixtures_use_separate_v22_inputs(self):
        import json
        from fixtures import prepare
        with tempfile.TemporaryDirectory() as location:
            src = new_world('trip49', location)
            (src / 'world').mkdir()
            state = dict(Version=22, Can=dict(Portions=3), Cup=dict(Portions=3),
                         Route=dict(Origin=dict(Place=0), Target=dict(Place=0), InTransit=False),
                         Basket=dict(Counts=['3']*14, Outside=[]))
            (src / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
            for name in ('ring03', 'dry03', 'map03', 'oldtrip03', 'carry03', 'leaf03', 'picnicfull03'):
                dst = new_world(name, location)
                prepare(dst, CASES[name].fixture, lambda case: src, None)
                self.assertTrue((dst / '.pets-v23').is_file())
                data = read_world(dst)
                self.assertEqual(data['Can']['Portions'], 0 if name == 'dry03' else 4)
                self.assertEqual(data['Route']['InTransit'], name == 'oldtrip03')
                self.assertEqual(data['Basket']['Counts'][12], '7' if name == 'picnicfull03' else '3')
                if name in ('leaf03', 'carry03'):
                    self.assertEqual(data['Cup']['Portions'], 1)
                    self.assertEqual(len({f['Id'] for f in data['Basket']['Outside']}), 2)
            self.assertEqual(read_world(src), state)

    def test_import_must_keep_its_page_and_original_file(self):
        import fixtures
        with tempfile.TemporaryDirectory() as location:
            root = new_world('import03', location)
            (root / '.pets-v23').touch()
            (root / 'world/stories').mkdir(parents=True)
            (root / 'world/world.json').write_text('{"Version":23}')
            (root / 'reference.json').write_text('{"Version":22}')
            with self.assertRaises(ValueError):
                fixtures.verify_import(root)

    def test_limit_world_starts_outside_each_full_destination(self):
        for place, limit in enumerate((3, 6, 3, 8, 14, 6)):
            data = dict(Route=dict(Origin=dict(Place=5)), Basket=dict(Counts=['3']*14, Outside=[]))
            state = overflow(data, place)
            self.assertNotEqual(place, state['Route']['Origin']['Place'])
            items = state['Basket']['Outside']
            self.assertEqual(len(items), limit)
            self.assertEqual((items[0]['Kind'], items[0]['Remaining']), (13, 1))
            self.assertTrue(all(f['Place'] == place and abs(f['Position']['Z']) <= 2.36 for f in items))

    def test_focus_requires_wall_time_and_draft_reopens(self):
        case = CASES['focus49']
        self.assertTrue(case.window)
        args = command(case, Path('logs'), 1, True)
        self.assertIn('--max-fps', args)
        self.assertNotIn('--fixed-fps', args)
        self.assertEqual(CASES['quiet37'].runs, 2)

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

    def test_route_requires_each_recorded_event_once_in_order(self):
        from lifecycle import check_frames
        expected = [[18, 1], [20, 1]]
        frames = [dict(Action=18, Day=1), dict(Action=20, Day=1)]
        check_frames(frames, expected)
        for actual in [frames[::-1], frames[1:], frames*2, [frames[0], dict(Action=20, Day=2)]]:
            with self.assertRaises(ValueError):
                check_frames(actual, expected)

    def test_bad_book_does_not_skip_the_rest_of_the_suite(self):
        import run
        from unittest.mock import patch
        selected = {name: CASES[name] for name in ('loop03', 'migrate03')}
        with patch.object(run, 'CASES', selected), patch.object(run.Runner, 'run',
                side_effect=[ValueError('bad book'), None]) as driver, patch('builtins.print'), \
                patch('sys.argv', ['run.py', '--godot', 'test', '--suite', '--rehearsal', 'test']), \
                patch('sys.stderr'):
            with self.assertRaises(SystemExit) as result:
                run.main()
            self.assertEqual(result.exception.code, 1)
            self.assertEqual([call.args[0].name for call in driver.call_args_list], list(selected))

    def test_legacy_suite_is_separate_from_active_generation(self):
        import cases
        self.assertTrue({'pause03', 'trip49', 'intro49', 'focus49', 'skip01'} <= cases.LEGACY)
        self.assertTrue(cases.LEGACY.isdisjoint({'focus03','resume03','next03','book03','morning03'}))
        self.assertIn('--max-fps', command(CASES['focus03'], Path('logs'), 1, True))

    def test_active_cases_repeat_existing_drivers(self):
        import cases
        self.assertTrue(cases.ACTIVE.isdisjoint(cases.LEGACY))
        for name in ('holdpet49', 'ballfly49', 'art37', 'cycle44', 'sound44', 'compact28'):
            copy = CASES[name+'-active03']
            self.assertIn(copy.name, cases.ACTIVE)
            original = CASES[name]
            self.assertEqual((copy.script, copy.runs, copy.window, copy.fixture),
                             (original.script, original.runs, original.window, 'active03'))

    def test_catalog(self):
        for case in CASES.values():
            self.assertTrue(script_for(case).is_file(), case)
        self.assertEqual(CASES['trip49'].runs, 2)
        self.assertEqual(CASES['apple19'].runs, 3)

    def test_known_preferences_only_change_fixture_egg(self):
        import json
        from fixtures import load, prepare
        with tempfile.TemporaryDirectory() as location:
            src = new_world('egg03', location)
            (src / '.pets-v23').touch()
            (src / 'world').mkdir()
            seed = dict(Version=23, Life=dict(Phase=1, Egg=dict(Steps=0),
                        Preferences=dict(Food=5, Toy=0, Activity=3)))
            path = src / 'world/world.json'
            path.write_text(json.dumps(seed))
            root = new_world('likes03', location)
            prepare(root, 'likes03', lambda _: src, None)
            self.assertEqual(load(path), seed)
            self.assertEqual(load(root / 'world/world.json')['Life']['Preferences'],
                             dict(Food=12, Toy=0, Activity=2))
            self.assertTrue((root / '.pets-v23').is_file())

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

    def test_rehearsal_keeps_generation_format(self):
        with tempfile.TemporaryDirectory() as location:
            src, dst = (new_world(k, Path(location)) for k in ('t39', 'rescueart49'))
            (src / '.pets-v23').touch()
            (src / 'world').mkdir()
            for name in ('world.json', 'previous-1.json'):
                (src / 'world' / name).write_text('{"Version":23,"Revision":3}')
            corrupt(src, dst, daily=True)
            self.assertTrue((dst / '.pets-v23').is_file())
            self.assertEqual((dst / 'expected.txt').read_text(), '3')
            with self.assertRaises(ValueError):
                read_world(src)

    def test_only_empty_export_snapshots_allowed(self):
        import os
        from review03 import unused
        if os.name != 'nt':
            self.skipTest('Windows review build')
        with tempfile.TemporaryDirectory() as location:
            profile = Path(location) / 'Review'
            self.assertTrue(unused(profile))
            snapshots = profile / 'objectdb_snapshots'
            snapshots.mkdir(parents=True)
            self.assertTrue(unused(profile))
            for name in ('shader_cache', 'vulkan'):
                (profile / name).mkdir()
            self.assertFalse(unused(profile))
            self.assertTrue(unused(profile, allow_cache=True))
            (profile / 'world').mkdir()
            self.assertFalse(unused(profile))
            self.assertFalse(unused(profile, allow_cache=True))

    def test_refuse_instrumented_release(self):
        with tempfile.TemporaryDirectory() as location:
            release = Path(location)
            for name in ('Pets.exe', 'Pets.pck', 'override.cfg'):
                (release / name).touch()
            with self.assertRaises(ValueError):
                prepare_release(release)


if __name__ == '__main__':
    unittest.main()
