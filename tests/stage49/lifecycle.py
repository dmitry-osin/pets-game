"""Cross-check the player's independent action log against immutable story pages."""
import hashlib
from fixtures import load


def require(ok, label):
    if not ok:
        raise ValueError(f'Lifecycle: {label}')


def check_frames(frames, expected):
    actual = [[frame['Action'], frame['Day']] for frame in frames]
    require(actual == expected, f'book {actual} vs actions {expected}')


def page(folder, key, primary, backup):
    require(len(key) == 64 and all(ch in '0123456789ABCDEF' for ch in key), 'invalid page id')
    path = folder / (key + primary)
    data = path.read_bytes()
    require(data == (folder / (key + backup)).read_bytes(), 'different reserve')
    require(hashlib.sha256(data).hexdigest().upper() == key, 'page digest')
    return load(path)


def verify_route(root, name):
    first, last, nights = {'loop03': (1, 2, 18), 'likes03': (1, 1, 9),
                           'migrate03': (1, 1, 4), 'repeat03': (9, 11, 32)}[name]
    state = load(root / 'world/world.json')
    pages = root / 'world/stories'
    life = state['Life']
    ledger = life['Rewards']
    grants = ledger['Grants']
    require(state['Version'] == 23 and state['DaysLived'] == nights, 'night count')
    require(life['Phase'] == 1 and life['Story']['Generation'] == last+1 and life['Egg']['Steps'] == 0,
            'fresh nest after restart')
    require(len(grants) == last and len({g['Photo']['Id'] for g in grants}) == last
            and len({g['Flower'] for g in grants}) == last, 'one gift, flower and picture per friend')
    require(life['Visitors']['Hearts'] == list(range(1, min(8, last)+1)), 'favourites')
    if name == 'repeat03':
        require([g['Item'] for g in grants] == list(range(1, 10))+[7, 7], 'ninth gift then two lanterns')
        require(life['Visitors']['Branch'] == 2 and life['Visitors']['Focus'] == 11, 'eleventh flower')
        require(life['Visitors']['Guest'] == 11, 'latest guest')
    else:
        require(ledger['Places'] == [dict(Spot=20, Kind=dict(Item=0, Owner=1), Switched=False)], 'flower kept')
        require(grants[0]['Item'] in (4, 5, 6), 'home gift')
        wear = dict(Ball=0, Quilt=False, Rug=False, Lamp=False)
        if last == 1:
            wear[{4:'Quilt', 5:'Rug', 6:'Lamp'}[grants[0]['Item']]] = True
        else:
            require(grants[1]['Item'] in (1, 2, 3), 'stored toy')
        require(ledger['Wear'] == wear, 'equipped gifts')
    for number in range(first, last+1):
        trace = load(root / f'route-{number}.json')
        initial = [12] if number == 9 else [3, 4] if name == 'migrate03' else list(range(1, 5))
        if name == 'loop03' and number == 1:
            initial.insert(0, 0)
        require(trace['phases'] == initial + list(range(13 if number == 9 else 6, 20)) + [1], 'phase order')
        grant = grants[number-1]
        ending = page(pages, grant['Ending'], '.ending', '.backup')
        opening = page(pages, ending['FirstPage'], '.page', '.reserve')
        owner = dict(ProfileId=state['ProfileId'], Generation=number)
        require(ending['Story'] == opening['Story'] == grant['Offer']['Story'] == owner, 'wrong owner')
        require(ending['Gift'] == {k:v for k,v in grant.items() if k != 'Ending'}, 'gift in book')
        require(ending['Change']['Branch'] == trace['branch'], 'confirmed branch')
        frames = ending['Journal']['Frames']
        check_frames(frames, trace['expected_events'])
        require(all(f['Detail'] == grant['Item'] for f in frames if f['Action'] in (56,57)), 'gift detail')
        if number == 9:
            continue  # Synthetic history begins in free flight.
        require(ending['Name'] == (1 if number % 2 else 2), 'name')
        prefs = ending['Preferences']
        if name == 'migrate03':
            before = load(root / 'reference.json')
            require(opening['Opening'] == 0 and opening['Drawings'] == before['Catalog']['Originals']
                    and state['Catalog'] == before['Catalog'], 'legacy images')
            sources = list(pages.glob('source-*.json'))
            require(len(sources) == 1 and sources[0].read_bytes() == (root / 'reference.json').read_bytes(),
                    'original 0.2 save')
        else:
            require(opening['Opening'] == 1 and opening['Birth']['Color'] == grant['Color'], 'birth')
            require(all(prefs[k] == opening['Birth'][k] for k in ('Food','Toy','Activity')), 'preferences')
            require(next(f for f in frames if f['Action']==18)['Place']['Place']==6, 'picnic')
        for key, action in [('Food', 6+prefs['Food']), ('Toy', 32+prefs['Toy']),
                            ('Activity', [26,32,21,27][prefs['Activity']])]:
            matches = [f for f in frames if f['Action']==action]
            require(prefs[key+'Discovered'] == bool(matches), key+' discovery')
            if name == 'likes03':
                require(len(matches) == 1, 'missing favourite ' + key)
            if matches:
                require(ending['Discoveries'][key] == matches[0]['Id'], key+' receipt')
    print(f'  OK {name} books {first}..{last}, {nights} nights', flush=True)
