"""Compare the active Blender scene export to the day-seven reference from 0.2."""
import hashlib
import json
from pathlib import Path
import struct
import sys


def read(path, grown):
    raw = Path(path).read_bytes()
    if not grown:
        assert hashlib.sha256(raw).hexdigest() == '58bf27a5b6cd1cf43f0704da639cfddd0a9a1f39cd200e44c0b1a2022eb52278'
    length = struct.unpack_from('<I',raw,12)[0]
    doc = json.loads(raw[20:20+length])
    data = raw[28+length:]
    views = doc.pop('bufferViews')
    access = doc.pop('accessors')
    doc.pop('buffers')

    def content(view):
        item = views[view]
        start = item.get('byteOffset',0)
        return hashlib.sha256(data[start:start+item['byteLength']]).digest()

    def attr(i):
        item = access[i]
        result = item.copy()
        if 'bufferView' in item:
            result['bufferView'] = content(item['bufferView'])
        if 'sparse' in item:
            result['sparse'] = item['sparse'].copy()
            for field in ('indices','values'):
                block = item['sparse'][field]
                result['sparse'][field] = dict(block,bufferView=content(block['bufferView']))
        return result

    assert len(doc['skins'][0]['joints'])==21 and len(doc['animations'])==24
    for skin in doc['skins']:
        skin['inverseBindMatrices'] = attr(skin['inverseBindMatrices'])
    for img in doc['images']:
        img['bufferView'] = content(img['bufferView'])
    for clip in doc['animations']:
        for sampler in clip['samplers']:
            for key in ('input','output'):
                sampler[key] = attr(sampler[key])
    triangles = 0
    forms = 0
    for mesh in doc['meshes']:
        extra = grown and mesh['name'].startswith('Plush')
        if extra:
            assert mesh.pop('weights')==[0,0,0]
            assert mesh.pop('extras')['targetNames']==['Hatchling','Young','Adult']
            forms += 1
        for part in mesh['primitives']:
            part['indices'] = attr(part['indices'])
            triangles += part['indices']['count']//3
            part['attributes'] = {k:attr(i) for k,i in part['attributes'].items()}
            if extra:
                targets = part.pop('targets')
                assert len(targets)==3
                for target in targets:
                    assert attr(target['POSITION'])['count']==part['attributes']['POSITION']['count']
            else:
                for target in part.get('targets',[]):
                    for key in target:
                        target[key] = attr(target[key])
    assert forms==(5 if grown else 0)
    print(path,triangles,'triangles',forms,'modified segments')
    return doc


if __name__ == '__main__':
    original = read(sys.argv[1],False)
    candidate = read(sys.argv[2],True)
    for key in original.keys() | candidate.keys():
        assert original[key]==candidate[key],key
    print('PASS unchanged day seven, materials, rig, face and animation tracks')
