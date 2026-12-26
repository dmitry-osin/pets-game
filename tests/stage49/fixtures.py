"""Build marked test worlds from successful isolated runs of this same build."""
import hashlib
import json
import shutil
import uuid


def load(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def read_world(root, version=22):
    if not (root / '.pets-test').is_file():
        raise ValueError('Missing test marker')
    world = load(root / 'world/world.json')
    if world['Version'] != version:
        raise ValueError('Review fixtures for this save version')
    return world


def saves(root):
    world = root / 'world'
    return [world / 'world.json', *world.rglob('previous-*.json'), *world.rglob('daily-*.json')]


def fingerprints(root):
    return {p.relative_to(root): hashlib.sha256(p.read_bytes()).digest() for p in saves(root)}


def corrupt(source, target, all_copies=False, daily=False):
    generations = daily and (source / '.pets-v23').is_file()
    read_world(source, 23 if generations else 22)
    if not (target / '.pets-test').is_file():
        raise ValueError('Missing destination marker')
    if generations:
        (target / '.pets-v23').touch()
    shutil.copytree(source / 'world', target / 'world')
    intact = []
    for path in saves(target):
        if all_copies or path.name == 'world.json' or (daily and path.name.startswith('daily-')):
            path.write_bytes(b'{damaged')
        else:
            intact.append(load(path)['Revision'])
    if not all_copies:
        (target / 'expected.txt').write_text(str(max(intact)), encoding='ascii')


def legacy(root):
    audio = {name: dict(Percent=level, Muted=name == 'Master')
             for name, level in zip(('Master', 'Leaf', 'Effects', 'Ambience'), (68, 75, 56, 15))}
    settings = dict(Display=dict(Mode=1, Width=1280, Height=800),
                    Graphics=dict(Fps=60, VSync=False, Shadows=1, Blur=False), Audio=audio)
    (root / 'settings.cfg').write_text(json.dumps(settings), encoding='utf-8')


GROVE_FIXTURES = ('ring03', 'dry03', 'map03', 'oldtrip03', 'carry03', 'picnicfull03')


def generation_copy(root, source, name):
    """Use a real v22 world and its images, never a migration as the oracle."""
    state = read_world(source)
    if not (root / '.pets-test').is_file():
        raise ValueError('Missing destination marker')
    shutil.copytree(source / 'world', root / 'world')
    shutil.copyfile(source / 'world/world.json', root / 'reference.json')
    if name != 'base03':
        (root / '.pets-v23').touch()
    if name in GROVE_FIXTURES:
        state['Can'].update(Portions=0 if name == 'dry03' else 4, Introduced=True)
        if name == 'oldtrip03':
            state['Route']['Origin']['Place'] = 5
            state['Route']['InTransit'] = True
        if name == 'picnicfull03':
            state['Basket']['Counts'][12] = '7'
        if name == 'carry03':
            state['Route']['Origin']['Place'] = state['Route']['Target']['Place'] = 5
            state['Cup']['Portions'] = 1
            state['Basket']['Outside'] = [
                dict(Id=str(uuid.uuid4()), Kind=kind, Place=5, Use=0, Remaining=left,
                     Peeled=False, Position=dict(X=x, Z=1.6))
                for kind, left, x in [(12, 3, -2.7), (0, 3, 2.7)]]
        (root / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
    if name == 'spokenbook03':
        state['Audio']['Master']['Muted'] = False
        (root / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
    if name == 'guard03':
        state['Version'] = 24
        (root / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')


def verify_import(root):
    """Check durable data independently after the engine process has exited."""
    reference = (root / 'reference.json').read_bytes()
    old = json.loads(reference)
    world = root / 'world'
    state = load(world / 'world.json')
    stories = world / 'stories'
    sources = list(stories.glob('source-*.json'))
    if len(sources) != 1 or sources[0].read_bytes() != reference:
        raise ValueError('Pre-import source changed or missing')
    pages = list(stories.glob('*.page'))
    if len(pages) != 1 or state['Version'] != 23:
        raise ValueError('Expected a single migrated story')
    data = pages[0].read_bytes()
    key = hashlib.sha256(data).hexdigest().upper()
    if state['Life']['FirstPage'] != key or pages[0].stem != key or (stories / (key + '.reserve')).read_bytes() != data:
        raise ValueError('Story page and independent reserve must match the published index')
    page = json.loads(data)
    if (page['Story'] != dict(ProfileId=old['ProfileId'], Generation=1)
            or page['Drawings'] != old['Catalog']['Originals']):
        raise ValueError('Original drawings attached to the wrong generation')


GROWTH_DAYS = {'age03':2, 'six03':5, 'nine03':8, 'body03':1, 'ready03':10,
               'cancel03':10, 'before03':9, 'bud03':9, 'later03':15, 'spring03':7, 'field03':10}


def growth_copy(root, source, name):
    """Advance only the age of a synthetic first-generation world, keeping its real birth page."""
    if not all((p / '.pets-test').is_file() for p in (root, source)):
        raise ValueError('Growth requires marked profiles')
    state = load(source / 'world/world.json')
    if not (source / '.pets-v23').is_file() or state['Version'] != 23:
        raise ValueError('Expected an isolated version 23 world')
    if state['Pet']['Day'] != 1 or state['Life']['Phase'] != 4:
        raise ValueError('Expected the first morning')
    day = GROWTH_DAYS[name]
    (root / '.pets-v23').touch()
    shutil.copytree(source / 'world/stories', root / 'world/stories')
    state['Pet'].update(Day=day, Stage=1 if day<3 else 2 if day<6 else 3 if day<9 else 4)
    state['DaysLived'] = day - 1
    state['Prompts']['QuietUntil'] = 0
    if day>10:
        state['Life']['Readiness'].update(Day=10,Invited=True)
    (root / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')


def change_copy(root, source, name):
    growth_copy(root, source, 'later03')
    path = root / 'world/world.json'
    state = load(path)
    state['Route']['Origin']['Place'] = state['Route']['Target']['Place'] = 6
    state['Trail'] = None
    if name not in ('branch03', 'picture03'):
        # The staged history replaces the seed pet, including its palette and identity.
        state["Life"].pop("Journal", None)
        # Keep the synthetic birth page consistent with the chosen test palette.
        color = 1 if 'mint' in name else 2 if 'amber' in name else 0
        life = state['Life']
        pages = root / 'world/stories'
        birth = load(pages / (life['FirstPage'] + '.page'))
        birth['Birth']['Color'] = life['Color'] = color
        data = json.dumps(birth, separators=(',', ':')).encode()
        key = hashlib.sha256(data).hexdigest().upper()
        for suffix in ('.page', '.reserve'):
            (pages / (key + suffix)).write_bytes(data)
        life['FirstPage'] = key
        if 'amber' in name:
            state['ActiveSeconds'] = 670
    if name == 'branch03':
        state['Life']['Name'] = 0
        state['Route']['ReturnPath'] = [dict(Place=5, Spring=False)]
    path.write_text(json.dumps(state), encoding='utf-8')


def reward_copy(root, source, name):
    """Produce a coherent past in a marked copy, never alter the source profile."""
    change_copy(root, source, 'amber03' if name == 'place03' else 'flight03')
    path = root / 'world/world.json'
    state = load(path)
    life = state['Life']
    toy = {'rainbow03': 1, 'floral03': 2, 'stars03': 3}.get(name)
    count = 9 if toy else dict(roomgift03=5, ballgift03=2, boxes03=8, direct03=9, use03=9, place03=10, limit03=24).get(name, 0)
    archive = {'book03': 10, 'visit03': 10, 'crown03': 1000, 'load03': 1000, 'buds8': 8, 'buds9': 9, 'reviewgifts03': 9, 'buds16': 16, 'buds17': 17}
    count = archive.get(name, count)
    life['Story']['Generation'] = count+1
    life['NextGeneration'] = count+2
    if name == 'book03':
        life['Name'] = 1
    pages = root / 'world/stories'
    birth = load(pages / (life['FirstPage'] + '.page'))
    birth['Story'] = life['Story']
    data = json.dumps(birth, separators=(',', ':')).encode()
    key = hashlib.sha256(data).hexdigest().upper()
    for ext in ('.page', '.reserve'):
        (pages / (key + ext)).write_bytes(data)
    life['FirstPage'] = key

    def uid():
        return str(uuid.uuid4())

    life['Phase'] = 12
    life['Change'] = dict(Branch=1, NameOffered=True, Decision=uid(), Emergence=uid(), FirstFlight=uid())
    grants, places = [], []
    for i in range(count):
        direct = i >= 9
        layout = (7, 8, 9) if direct else (min(2, i//3), max(1, i//3), 2)
        boxes = dict(Direct=direct, Left=layout[0], Middle=layout[1], Right=layout[2])
        story = dict(life['Story'], Generation=i+1)
        offer = dict(Story=story, Id=uid(), Boxes=boxes)
        grants.append(dict(Offer=offer, Box=0, Item=7 if direct else i+1, Color=i % 3,
                           Flower=uid(), Photo=dict(Id=uid(), Spot=-1)))
    if name in archive:
        # The same names deliberately recur. Each profile-local story has its own pages.
        for grant in grants:
            owner = grant['Offer']['Story']
            page = dict(birth, Story=owner, Birth=dict(birth['Birth'], Color=grant['Color']))
            raw = json.dumps(page, separators=(',', ':')).encode()
            key = hashlib.sha256(raw).hexdigest().upper()
            ending = dict(Story=owner, FirstPage=key, Name=1, Preferences=life['Preferences'],
                          Discoveries=life['Discoveries'], Change=dict(life['Change'], Decision=uid(),
                          Emergence=uid(), FirstFlight=uid()), Gift=grant)
            if name == 'book03' and owner['Generation']==8:
                ending['Name'] = 0
            ending["DrawingEnd"] = 0
            encoded = json.dumps(ending, separators=(',', ':')).encode()
            stem = grant["Ending"] = hashlib.sha256(encoded).hexdigest().upper()
            for ext in ('.page', '.reserve'):
                (pages / (key+ext)).write_bytes(raw)
            for ext in ('.ending', '.backup'):
                (pages / (stem+ext)).write_bytes(encoded)
    if name == 'visit03':
        places.append(dict(Spot=24, Kind=dict(Item=0, Owner=3), Switched=False))
    if name in ('limit03', 'load03'):
        for spot in [*range(16), *range(20, 28)]:
            kind = dict(Item=7, Owner=0) if spot < 20 else dict(Item=0, Owner=spot-19)
            places.append(dict(Spot=spot, Kind=kind, Switched=False))
    life['Rewards'] = dict(Offer=None, Grants=grants, Places=places, Editing=False,
                           Wear=dict(Ball=1 if count else 0, Quilt=count>=4, Rug=False, Lamp=False))
    if name == 'reviewgifts03':
        life['Phase'] = 13
        life['Rewards']['Wear'] = dict(Ball=0, Quilt=False, Rug=False, Lamp=False)
        life['Rewards']['Offer'] = dict(Story=life['Story'], Id=uid(),
                                        Boxes=dict(Direct=True, Left=7, Middle=8, Right=9))
    elif name in archive:
        life.update(Phase=4, Change=None)
    if name == 'orbitload03':
        life['Phase'] = 11
        life['Change']['FirstFlight'] = str(uuid.UUID(int=0))
    if name == 'next03':
        state['Cup'].update(Portions=1, Position=None, AtSink=False)
        state['Garden']['First'] = state['Garden']['Second'].copy()
        state['Orchard']['Apples'][0] = 45
        state['Basket']['Counts'][0] = "7"
        state['Can'].update(Site=1, Portions=2, Docked=False, Introduced=True, Invite=False,
                            Position=None, Selected=False)
    if toy:
        life.update(Phase=4, Change=None)
        life['Rewards']['Wear'] = dict(Ball=toy, Quilt=True, Rug=True, Lamp=True)
        state['Ball'] = dict(X=2.2, Z=1.2)
    path.write_text(json.dumps(state), encoding='utf-8')


def prepare(root, fixture, seed, rehearsal):
    if fixture == 'likes03':
        source = seed('egg03')
        if not (root / '.pets-test').is_file() or not (source / '.pets-v23').is_file() or not (source / '.pets-test').is_file():
            raise ValueError('Expected marked egg profiles')
        state = load(source / 'world/world.json')
        life = state['Life']
        if state['Version'] != 23 or life['Phase'] != 1 or life['Egg']['Steps'] != 0:
            raise ValueError('Expected an untouched egg')
        life['Preferences'].update(Food=12, Toy=0, Activity=2)
        (root / '.pets-v23').touch()
        (root / 'world').mkdir()
        (root / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
        return
    if fixture.startswith('active03'):
        age = fixture.partition('-')[2] or 'body03'
        growth_copy(root, seed('morning03'), age)
        (root / '.first-active').touch()
        return
    if fixture in ('old03', 'small03', 'large03'):
        age = {'old03':'spring03', 'small03':'body03', 'large03':'ready03'}[fixture]
        growth_copy(root, seed('morning03'), age)
        state = load(root / 'world/world.json')
        state['Audio']['Master']['Muted'] = True
        (root / 'world/world.json').write_text(json.dumps(state), encoding='utf-8')
        return
    if fixture == 'finalbook03':
        # A real saved portrait, supplemented with earlier chapters to exercise paging.
        shutil.copytree(seed('portrait03') / 'world', root / 'world')
        (root / '.pets-v23').touch()
        path = root / 'world/world.json'
        state = load(path)
        life = state['Life']
        if life['Phase'] != 18:
            raise ValueError('Expected the end portrait')
        source = seed('picture03')
        state['Catalog'] = load(source / 'world/world.json')['Catalog']
        art = state['Catalog']['Originals'][0]
        (root / 'world/art').mkdir(exist_ok=True)
        for ext in ('.original', '.reserve'):
            filename = uuid.UUID(art).hex + ext
            shutil.copyfile(source / 'world/art' / filename, root / 'world/art' / filename)
        frames = life['Journal']['Frames']
        first = []
        for n in (1, 21, 32, 27, 28, 37, 38, 3, 4, 5, *range(6, 21), 52, 53, 54, 55):
            day = 1 if n < 3 else {3: 3, 4: 6, 5: 9}.get(n, 10)
            detail = 9 if n in (27, 28) else 0
            first.append(dict(Version=1, Id=str(uuid.uuid4()), Number=0, Action=n, Marks=1 << n,
                              Day=day, Color=life['Color'], Place=dict(Place=6, Spring=False),
                              Light=0, Detail=detail, Branch=life['Change']['Branch'] if n >= 52 else 0,
                              Drawing=art if n in (37, 38) else str(uuid.UUID(int=0)), Visitor=0))
        life['Journal']['Frames'] = first + frames
        for i, frame in enumerate(life['Journal']['Frames']):
            frame['Number'] = i + 1
        path.write_text(json.dumps(state), encoding='utf-8')
        return
    if fixture == 'replay03':
        shutil.copytree(seed('next03') / 'world', root / 'world')
        (root / '.pets-v23').touch()
        return
    if fixture in ('roomgift03','ballgift03','next03'):
        reward_copy(root, seed('morning03'), fixture)
        original = seed('picture03')
        path = root / 'world/world.json'
        state = load(path)
        state['Catalog'] = load(original / 'world/world.json')['Catalog']
        art = state['Catalog']['Originals'][0]
        state['Pictures'].update(Bedroom=art, Kitchen=art, Studio=art)
        (root / 'world/art').mkdir(exist_ok=True)
        for ext in ('.original', '.reserve'):
            filename = uuid.UUID(art).hex + ext
            shutil.copyfile(original / 'world/art' / filename, root / 'world/art' / filename)
        path.write_text(json.dumps(state), encoding='utf-8')
        return
    if fixture in ('emptyhearts03', 'fewhearts03'):
        reward_copy(root, seed('morning03'), 'limit03')
        path = root / 'world/world.json'
        state = load(path)
        state['Life']['Visitors'] = dict(Hearts=[] if fixture == 'emptyhearts03' else [9, 3],
                                        Guest=0, Reason=0, Garden=False, Branch=0, Focus=0, Reading=0)
        path.write_text(json.dumps(state), encoding='utf-8')
        return
    if fixture in ('reviewgifts03', 'load03', 'orbitload03', 'book03', 'visit03', 'crown03', 'buds8', 'buds9', 'buds16', 'buds17', 'rainbow03', 'floral03', 'stars03', 'boxes03', 'grant03', 'direct03', 'use03', 'portrait03', 'keep03', 'place03', 'limit03'):
        reward_copy(root, seed('morning03'), fixture)
        return
    if fixture in ('branch03', 'picture03', 'flight03', 'dew03', 'star03', 'shell03', 'dewcut03', 'starcut03',
                   'mint03', 'amber03', 'dewmint03', 'dewamber03', 'starmint03', 'staramber03'):
        change_copy(root, seed('morning03'), fixture)
        if fixture == 'picture03':
            art = seed('art37')
            draft = read_world(art)['Draft']
            path = root / 'world/world.json'
            state = load(path)
            state['Draft'] = dict(draft, AtEasel=False)
            (root / 'world/art').mkdir(exist_ok=True)
            for ext in ('.draft', '.backup'):
                filename = uuid.UUID(draft['Id']).hex + ext
                shutil.copyfile(art / 'world/art' / filename, root / 'world/art' / filename)
            path.write_text(json.dumps(state), encoding='utf-8')
        return
    if fixture in GROWTH_DAYS:
        growth_copy(root, seed('morning03'), fixture)
        return
    if fixture in ('birth03', 'quiet03'):
        if fixture == 'quiet03':
            legacy(root)
        (root / '.pets-v23').touch()
        return
    if fixture in ('base03', 'import03', 'store03', 'guard03', 'spokenbook03') + GROVE_FIXTURES:
        generation_copy(root, seed('trip49'), fixture)
        return
    if not fixture:
        return
    if fixture == 'legacy':
        legacy(root)
        return
    if fixture == 'brokenart49':
        if not rehearsal or not (rehearsal / '.pets-test').is_file():
            raise ValueError('Supply --rehearsal with a completed T39 test root')
        summary = load(rehearsal / 'summary.json')
        if not summary['completed'] or summary['mode'] not in ('rehearse', 'full'):
            raise ValueError('Incomplete T39 world')
        corrupt(rehearsal, root, daily=True)
        return
    if fixture in ('bad49', 'rescue49', 'replay49'):
        source = seed('trip49')
        if fixture == 'replay49':
            shutil.copytree(source / 'world', root / 'world')
        else:
            corrupt(source, root, all_copies=fixture == 'bad49')
        return
    if fixture in ('seed33', 'invite42', 'art'):
        source = seed('artseed' if fixture == 'art' else fixture)
        shutil.copyfile(source / 'world/world.json', root / 'seed.json')
        if fixture == 'art':
            shutil.copytree(source / 'world/art', root / 'world/art')
        return
    world = synthetic(fixture, seed)
    (root / 'world').mkdir()
    (root / 'world/world.json').write_text(json.dumps(world), encoding='utf-8')


def synthetic(kind, seed):
    if kind.startswith('limit'):
        return overflow(synthetic('treat', seed), int(kind[-1]))
    if kind.startswith('stream'):
        data = read_world(seed('spring23'))
        data['Can'].update(Portions=int(kind[-1]), Selected=False, Docked=False, Position=None)
        data['Choice'] = 0
        return data
    base = 'carry24' if kind.startswith('plant') else 'orchard21' if kind == 'treat' else 'pick26'
    data = read_world(seed(base))
    data.update(Choice=0, Transfer=0, Mode=1)
    data['Basket']['Outside'] = []
    data['Prompts'].update(QuietUntil=0, Showing=None, Until=0)
    data['Orchard'] = dict(Apples=[0]*8, Pears=[0]*6)
    if kind == 'treat':
        meadow = dict(Place=5, Spring=False)
        data['Route'].update(Origin=meadow, Target=meadow, Visits=32, InTransit=False, ReturnPath=[])
        data['Can'] = dict(Site=0, Portions=0, Docked=False, Selected=False, Invite=False,
                           Introduced=False, Position=None)
        data['Position'] = dict(X=0, Z=0)
        data['Basket']['Counts'] = '3 1 2 5 9 6 100000 2 3 1 4 3 3 5'.split()
    elif kind.startswith('plant'):
        index = int(kind[5:])
        slots = [3, 5, 4, 4, 5, 4, 3, 3, 3, 2, 1, 4][index]
        data['Can'].update(Selected=False, Portions=4, Position=None)
        data['Garden'] = {k: dict(Kind=index, Slots=[3]*slots)
                          for k in ('First', 'Second', 'Third', 'Fourth')}
    else:
        orchard(data, kind)
    return data


def overflow(data, place):
    # Start with a full destination and a bitten pear as its oldest free fruit.
    # Use the kitchen as the source except before the first visit there.
    if place != 1:
        kitchen = dict(Place=1, Spring=False)
        data['Route'].update(Origin=kitchen, Target=kitchen, Visits=34)
    basket = data['Basket']
    basket['Counts'][13] = '0'
    for i in range([3, 6, 3, 8, 14, 6][place]):
        basket['Outside'].append(dict(Id=str(uuid.uuid4()), Kind=13 if i == 0 else 12,
                                      Place=place, Use=0, Remaining=1 if i == 0 else 4,
                                      Peeled=False, Position=dict(X=-3+i%7, Z=1.5+(i//7)*.66)))
    return data


def orchard(data, kind):
    basket = data['Basket']
    basket['Counts'][12] = '3'
    if kind == 'emptycan':
        data['Can'].update(Site=3, Portions=0, Invite=True, Introduced=False,
                           Selected=False, Docked=False, Position=None)
    elif kind == 'stages':
        data['Orchard'].update(Apples=[59,47,37,12,0,0,0,0], Pears=[89,71,55,18,0,0])
    elif kind.startswith('stock'):
        basket['Counts'][12] = kind[5:]
    elif kind == 'noapples':
        basket['Counts'] = ['0']*14
    elif kind in ('pile', 'full'):
        basket['Counts'][12] = '1'
        if kind == 'full':
            data['Choice'] = 5
        else:
            data['Can'].update(Site=3, Portions=0, Introduced=True, Invite=False,
                               Selected=False, Position=None)
        for i in range(14):
            pos = dict(X=-3+i%7, Z=1.5+(i//7)*.66) if kind == 'full' else dict(
                X=round(-3.3+i%5*.62, 2), Z=round(-.5+i//5*.53, 2))
            basket['Outside'].append(dict(Id=str(uuid.uuid4()), Kind=12, Place=4, Use=0,
                                          Remaining=4, Peeled=False, Position=pos))
    else:
        raise ValueError('Unknown fixture ' + kind)
