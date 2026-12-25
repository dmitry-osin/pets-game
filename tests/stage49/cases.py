"""World name prefixes select branches in the existing Godot checks."""
from dataclasses import dataclass


@dataclass(frozen=True)
class Case:
    name: str
    script: str
    runs: int
    fixture: str
    window: bool


CASES = {}


def register(script, names, runs=1, fixture='', window=False):
    for name in names.split():
        if name in CASES:
            raise ValueError(f'Duplicate case: {name}')
        CASES[name] = Case(name, script, runs, fixture, window)


register('Album', 'album39 return39', 2)
register('Album', 'route39', 3)
register('Art', 'art45 compact45 wide45', 2, fixture='art', window=True)
register('BallGesture', 'catch07')
register('Bed', 'offer32')
register('Bed', 'bed32 tuck32', 2)
register('Bed', 'half50', 2)
register('Berry', 'berry49')
register('Carry', 'carry07')
register('Close', 'close07')
register('DayLight', 'day29')
register('DayLightResume', 'light29', 2)
register('Draft', 'quiet37', 2)
register('Draft', 'art37 prefix37 trip37', 2)
register('Draft', 'history37', 3)
register('Easel', 'clock36 edge36 paint36 size36 sound36 sun36')
register('EdgeTransfer', 'blocked20 cup20 drop20 flip20 focus20')
register('EdgeTransfer', 'after20 before20', 2)
register('Energy', 'pace30 rally30 energy30 repeat30')
register('EnergyResume', 'resume30', 2)
register('Feeding', 'hearts49')
register('Finish', 'clear38 small38')
register('Finish', 'book38 fail38 house38 leave38', 2)
register('Firefly', 'draw35 land35 request35 route35 visit35 watch35')
register('Firefly', 'resume35', 2)
register('Gallery', 'damage40')
register('Gallery', 'view40', 2)
register('Gaze', 'look07')
register('Greeting', 'skip01')
register('Greeting', 'paws26', window=True)
register('Story', 'facts03', fixture='birth03')
register('Story', 'book03', 2, fixture='book03')
register('Story', 'cloudbook03', fixture='replay03')
register('Story', 'finalbook03', fixture='finalbook03')
register('Story', 'replay03', fixture='replay03')
register('Story', 'legacybook03', 2, fixture='import03')
register('Story', 'legacybook03-voice', 2, fixture='spokenbook03')
register('Succession', 'next03', 4, fixture='next03')
register('Succession', 'visit03', 2, fixture='visit03')
for name in ('crown03','buds8','buds9','buds16','buds17'):
    register('Succession', name, fixture=name)
register('House', 'houseview')
register('HouseResume', 'house13', 2)
register('Invite', 'invite42')
register('Invite', 'buds42 garden42 hungry42 loose42 night42 orchard42 paint42 partial42 pear42 pond42 pour42 quiet42 tap42', fixture='invite42')
register('Kitchen', 'carry18 close18 empty18 free18 stop18 trip18', 2)
register('MapResume', 'ignore14 map14 watch14', 2)
register('Needs', 'busy31 care31')
register('Needs', 'cup31 queue31 room31', 2)
register('Night', 'fail34 harvest34 jump34 late34 pause34 twice34')
register('Night', 'stop1 stop3 stop5 stop7', 2)
register('Orchard', 'clock26 drag26 pick26 refresh26')
register('Orchard', 'stages26', fixture='stages')
register('Orchard', 'water26', 2)
register('Outdoor', 'front49', 2)
register('PageGesture', 'page11')
register('Pantry', 'clock21 offer21 side21')
register('Pantry', 'stock21-none', fixture='noapples')
register('Pantry', 'stock21-other', fixture='pile')
register('Pantry', 'stock21-10', fixture='stock10')
register('Pantry', 'stock21-1234567890123456789', fixture='stock1234567890123456789')
register('Pantry', 'stock21-1', fixture='stock1')
register('Pantry', 'stock21-2', fixture='stock2')
register('Pantry', 'stock21-3', fixture='stock3')
register('Pantry', 'stock21-5', fixture='stock5')
register('Pantry', 'stock21-6', fixture='stock6')
register('Pantry', 'stock21-9', fixture='stock9')
register('Pantry', 'orchard21', 2)
register('Pause', 'pause03')
register('Picture', 'artseed')
register('Picture', 'frame41', 2)
register('Plant', 'pick25-0', fixture='plant0')
register('Plant', 'pick25-10', fixture='plant10')
register('Plant', 'pick25-11', fixture='plant11')
register('Plant', 'pick25-1', fixture='plant1')
register('Plant', 'pick25-2', fixture='plant2')
register('Plant', 'pick25-3', fixture='plant3')
register('Plant', 'pick25-4', fixture='plant4')
register('Plant', 'pick25-5', fixture='plant5')
register('Plant', 'pick25-6', fixture='plant6')
register('Plant', 'pick25-7', fixture='plant7')
register('Plant', 'pick25-8', fixture='plant8')
register('Plant', 'pick25-9', fixture='plant9')
register('Pond', 'bank28 falls28 hold28 jump28 water28 pond28')
register('Pond', 'look28 wide28 compact28', window=True)
register('Pot', 'berries24 carry24 click24 crop24 drag24 edge24 tropics24')
register('Pot', 'mixed24 swap24', 2)
register('Recovery', 'arrival47', 3)
register('Residency', 'residency46', 2)
register('Route', 'route10', 3)
register('Shake', 'burst27 cancel27 catch27 click27 play27 pull27 rock27')
register('Shake', 'full27', fixture='full')
register('Shake', 'restart27', 2)
register('Skill', 'bank43 click43 miss43 motion43 play43')
register('Skill', 'learn43 night43', 2)
register('Spring', 'edge23 orchard23 pass23 paths23 pots23 spring23')
register('Spring', 'bank50', 2)
register('Spring', 'invite23', fixture='emptycan')
register('Spring', 'full23', fixture='stream0')
register('Spring', 'cancel23 open23 top23', fixture='stream2')
register('Touch', 'pet07')
register('Transfer', 'arrow19 circuit19 doors19 dry19 local19')
register('Transfer', 'mug19 preview19', 2)
register('Transfer', 'apple19', 3)
register('Travel', 'walk120 walk60')
register('Tray', 'ordinary33 seed33')
register('Tray', 'exit33 last33 loose33 magic33 mature33 move33 pot33 selected33 tree33', fixture='seed33')
register('Tray', 'tray33', 2)
register('Treat', 'click22 drag22 repeat22', fixture='treat')
register('Treat', 'carry22', 2, fixture='treat')
register('Treat', 'resume22', 3, fixture='treat')
register('VisualRegression', 'visual49', window=True)
register('WorldAudio', 'cycle44 focus44 sleep44 voices44')
register('WorldAudio', 'window44', window=True)
register('WorldAudio', 'sound44', 2)
register('WorldClock', 'clock09', 2)
register('WorldLayout', 'world12')
register('WorldLayout', 'layoutview', window=True)
register('WorldMap', 'maponly')
register('stage49/Art', 'rescueart49', fixture='brokenart49')
register('stage49/Edge', 'drop20-790')
register('stage49/Energy', 'awake49')
register('stage49/Exit', 'bad49', fixture='bad49')
register('stage49/Exit', 'replay49', fixture='replay49')
register('stage49/Exit', 'rescue49', fixture='rescue49')
register('stage49/Exit', 'intro49', 2)
register('stage49/Mix', 'mix49', 2)
register('stage49/Night', 'stop1-exit stop3-exit stop5-exit stop7-exit', 2)
register('stage49/Noise', 'noise32', 2)
register('stage49/Rest', 'flow49')
register('stage49/Share', 'share49')
register('stage49/Share', 'sour49', 2, fixture='treat')
register('stage49/Spring', 'auto23-cut manual23-cut', 2, fixture='stream0')
register('stage49/Trip', 'trip49', 2, fixture='legacy')
for location in range(6):
    register('stage49/Overflow', f'limit49-{location}', fixture=f'limit{location}')
register('stage49/Saving', 'holdpet49 loupe49 ballhand49 ballfly49 stroke49', 2)
register('stage49/Saving', 'saveclock49')
register('stage49/Result', 'care49 draw49 levels49')
register('stage49/Result', 'fill49', fixture='stream0')
register('stage49/Focus', 'focus49', window=True)
register('stage49/CanReach', 'potcan49 treecan49', window=True)
register('stage49/Mornings', 'mornings49', 2)
register('Foliage', 'plants07', window=True)
register('stage49/NaturalVisitor', 'visitors07')
register('Partner', 'partner07')

# Keep the original suite reproducible, including pause03 (stage 03 of 0.2).
LEGACY = frozenset(name for name, case in CASES.items() if case.script not in ('Story','Succession'))
# Repeat transferable 0.2 scenarios from the first morning after naming.
ACTIVE = frozenset(name + '-active03' for name in (
    'holdpet49 loupe49 ballhand49 ballfly49 stroke49 care49 draw49 levels49 '
    'bed32 tuck32 half50 art37 frame41 paint36 sun36 drag24 pick26 burst27 '
    'pond28 edge23 cycle44 voices44 sound44 sleep44 '
    'look28 compact28 wide28 potcan49 treecan49 window44').split())
for name in sorted(ACTIVE):
    original = CASES[name.removesuffix('-active03')]
    register(original.script, name, original.runs, fixture='active03', window=original.window)
register('stage49/Focus', 'focus03', fixture='body03', window=True)
for age in ('body03', 'six03', 'spring03', 'ready03'):
    register('Pond', 'look28-' + age, fixture=age)
    if age != 'body03':
        register('Bed', 'half50-active03-' + age, 2, fixture='active03-' + age)
register('Resume', 'resume03', 4, fixture='grant03')
register('Lifecycle', 'loop03', 3, fixture='birth03')
register('Lifecycle', 'likes03', 2, fixture='likes03')
register('Lifecycle', 'migrate03', 2, fixture='import03')
register('Lifecycle', 'repeat03', 4, fixture='boxes03')
for name in ('old03', 'small03', 'large03'):
    register('stage49/Trip', name, 2, fixture=name)
for name in ('ring03', 'dry03', 'map03', 'oldtrip03'):
    register('Route03', name, fixture=name)
register('Birth', 'egg03 houseflight03 gardenflight03 treeflight03 closeflight03 name03', 2, fixture='birth03')
register('Birth', 'hatch03', 3, fixture='birth03')
register('Birth', 'intro03 morning03', fixture='birth03')
register('Birth', 'greet03', 2)
for name in ('age03','six03','nine03','body03','ready03','cancel03','before03','bud03','later03','spring03','field03'):
    register('Growth',name,2 if name in ('age03','ready03','cancel03','field03') else 1,fixture=name)
for name in ('branch03', 'picture03', 'flight03', 'dew03', 'star03', 'shell03', 'dewcut03', 'starcut03',
             'mint03', 'amber03', 'dewmint03', 'dewamber03', 'starmint03', 'staramber03'):
    runs = 8 if name in ('shell03', 'dewcut03', 'starcut03') else 2 if name == 'flight03' else 1
    register('Change', name, runs, fixture=name)
register('Seam', 'seams03', fixture='body03', window=True)
register('Growth', 'postpone03', fixture='flight03')
for name in ('roomgift03','ballgift03'):
    register('Reward', name, 2, fixture=name)
for name in ('boxes03', 'grant03', 'direct03', 'use03', 'portrait03', 'keep03'):
    register('Reward', name, {'grant03': 3, 'portrait03': 3, 'keep03': 2}.get(name, 1), fixture=name)
for name in ('rainbow03','floral03','stars03'):
    register('Growth', name, fixture=name)
for name in ('place03', 'limit03'):
    register('Decor', name, 2, fixture=name)
register('Audio03', 'speech03', 2, fixture='birth03')
register('Audio03', 'music03', fixture='birth03')
register('Growth', 'invite03', fixture='cancel03')
register('Birth', 'quiet03', fixture='quiet03')
register('Picnic03', 'leaf03', fixture='carry03')
register('Picnic03', 'picnicfull03', fixture='picnicfull03')
register('Picnic03', 'carry03', 2, fixture='carry03')
for name in ('base03', 'import03', 'store03', 'guard03'):
    register('World03', name, 2 if name in ('import03', 'store03') else 1, fixture=name)
