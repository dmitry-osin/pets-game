"""Check the production GLB against the previous rig without opening the game."""
import json
from pathlib import Path
import struct
import unittest

ROOT = Path(__file__).resolve().parents[1]


def glb(path):
    with path.open('rb') as stream:
        magic, version, size, length, kind = struct.unpack('<4sIII4s', stream.read(20))
        assert (magic, version, size, kind) == (b'glTF', 2, path.stat().st_size, b'JSON')
        return json.loads(stream.read(length))


def shapes(model):
    return {name for mesh in model['meshes'] for name in mesh.get('extras', {}).get('targetNames', [])}


def clips(model):
    return {a['name']: round(max(model['accessors'][s['input']]['max'][0]
                                 for s in a['samplers']), 4) for a in model['animations']}


class LeafRigChecks(unittest.TestCase):
    def test_interaction_rig(self):
        reference = glb(ROOT / 'tests/LeafLab/leaf_reference.glb')
        candidate = glb(ROOT / 'game/leaf/leaf.glb')
        old = {node['name']: node for node in reference['nodes']}
        new = {node['name']: node for node in candidate['nodes']}
        # WorldPicker maps each skinned PlushNN mesh to a BodyNN attachment.
        plush = {name for name in new if name.startswith('Plush')}
        with self.subTest('picking'):
            self.assertEqual(plush, {f'Plush{i:02}' for i in range(1, 6)})
            for name in plush:
                self.assertIn('mesh', new[name])
                self.assertIn('skin', new[name])
        for side in 'LR':
            with self.subTest(grip=side):
                foot = new['Foot01' + side]
                self.assertIn('Paw' + side, [candidate['nodes'][i]['name']
                                             for i in foot.get('children', [])])
                self.assertEqual(new['Paw' + side].get('translation', [0, 0, 0]), [0, 0, 0])
        # TrailPose derives steering, link spacing and framing from these pivots.
        root_children = {candidate['nodes'][i]['name'] for i in new['Root']['children']}
        for i in range(1, 6):
            name = f'Body{i:02}'
            with self.subTest(pivot=name):
                self.assertIn(name, root_children)
                for axis in range(3):
                    self.assertAlmostEqual(new[name]['translation'][axis],
                                           old[name]['translation'][axis], places=5)

        # BallSpace aims at Head. LeafBall uses the Head-to-Nose direction.
        # Skull and Head offsets here are in the unrotated parent bone frame.
        def head_depth(nodes):
            return sum(nodes[name].get('translation', [0, 0, 0])[1]
                       for name in ('Body01', 'Skull', 'Head'))

        self.assertAlmostEqual(head_depth(new), head_depth(old), places=5)
        self.assertAlmostEqual(new['ButtonNose']['translation'][0], 0, places=5)

    def test_candidate(self):
        old = glb(ROOT / 'tests/LeafLab/leaf_reference.glb')
        path = ROOT / 'game/leaf/leaf.glb'
        self.assertTrue(path.is_file(), 'Missing production model')
        new = glb(path)
        self.assertTrue(old != new, 'Keep the ten-foot reference separate')
        primitives = [p for mesh in new['meshes'] for p in mesh['primitives']]
        self.assertEqual(sum(new['accessors'][p['indices']]['count'] for p in primitives), 150000)
        self.assertEqual(clips(old), clips(new))
        self.assertEqual(shapes(old), shapes(new))
        self.assertEqual(len(new['skins']), 1)
        bones = {new['nodes'][i]['name'] for i in new['skins'][0]['joints']}
        self.assertEqual(bones, {old['nodes'][i]['name'] for i in old['skins'][0]['joints']})
        names = {node['name'] for node in new['nodes']}
        self.assertTrue({'Head', 'PawL', 'PawR', 'Nose', 'Mouth', 'ButtonNose', 'SproutL', 'SproutR'} <= names)
        by_name = {node['name']: node for node in new['nodes']}
        self.assertIn('mesh', by_name['ButtonNose'], 'Sniff must move a visible nose')
        self.assertIn('Nose', [new['nodes'][child]['name'] for child in by_name['ButtonNose']['children']])
        for side in 'LR':
            self.assertIn(by_name['SoftFace' + side]['mesh'], range(len(new['meshes'])))
            for i in (1, 2, 4, 5):
                part = f'Foot0{i}{side}'
                step = by_name[f'Step0{i}{side}']
                self.assertIn(part, [new['nodes'][child]['name'] for child in step['children']])
        feet = {node['name'] for node in new['nodes'] if 'mesh' in node and node['name'].startswith('Foot')}
        self.assertEqual(feet, {f'Foot0{i}{side}' for i in (1, 2, 4, 5) for side in 'LR'})
        self.assertTrue(all('uri' not in image for image in new['images']))
        self.assertTrue(all({'NORMAL', 'TEXCOORD_0'} <= p['attributes'].keys() for p in primitives))


if __name__ == '__main__':
    unittest.main()
