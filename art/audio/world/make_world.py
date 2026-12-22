"""Original procedural Foley for Pets 0.2. Run with NumPy, SciPy and SoundFile."""
from pathlib import Path
import sys
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "meadow"))
from render import RATE, time, note, sweep, sine, noise, rng, patter, droplets, add, write


def sound(path, x, peak=-14, loop=False):
    write("audio/world/" + path, x, peak, loop)


def swish(duration, low, high, rate=1):
    t = time(duration)
    flutter = 1 + .21*sine(rate*8, t) + .13*sine(rate*17, t)
    return noise(t, low, high)*np.sin(np.pi*t/duration)**1.5*flutter


def solid(base, length, decay, ratios=(1, 1.53, 2.45, 4.12)):
    t = time(length)
    modes = sum(note(t, base*r, decay/(1+i*.36))/(1+i*.6)
                for i, r in enumerate(ratios))
    return modes + .32*noise(t, 230, 3800)*np.exp(-t/.009)


def stream(duration, size):
    t = time(duration)
    body = noise(t, 240, 1500) + .47*noise(t, 1500, 6200)
    x = body*((.28 if size>1 else .14)+.027*sine(2.4,t)+.025*sine(.51,t))
    for f, density, g in [(360, 37, 1.12), (780, 48, .85), (1690, 34, .42)]:
        x += g*droplets(duration, int(duration*density), f*size, f*size*2)
    return x + .32*droplets(duration, int(8*duration), 210*size, 780*size)


def forest():
    # Distant air, independent treetop clusters and moving insects.
    t = time(9.7)
    air = (.42*noise(t, 190, 700)+noise(t, 770, 3500))*(.8+.2*sine(.34,t))
    sound("meadow/grove", air+.56*patter(9.7,480,(1400,4650),.052,9.45),-26,True)
    t = time(12)
    insect = np.zeros_like(t)
    for when in [1.32,1.63,2.1,3.83,6.42,6.81,7.23,9.5,10.3,10.68]:
        u = time(rng.uniform(.19,.34))
        rhythm = (.52+.48*sine(rng.uniform(18,26),u))**1.8
        chirr = sine(rng.uniform(2260,2360),u)+.17*noise(u,2900,3900)
        add(insect,when,rhythm*chirr*np.hanning(len(u))*rng.uniform(.52,1))
    sound("meadow/crickets",insect,-32,True)
    for variant, pattern in enumerate([[.05,.23,.47,.59,.78],[.03,.39,.66,.83]]):
        calls = time(1.44)*0
        for i,start in enumerate(pattern):
            u = time(rng.uniform(.112,.238))
            env = np.sin(np.pi*u/(u[-1]+1/RATE))**1.45
            f = rng.uniform(1820,2400) + rng.uniform(390,900)*sine(3.1+variant,u) + 71*sine(32,u)
            x = env*(sweep(f)+.08*sweep(2*f))
            add(calls,start,x)
            add(calls,start+.085,x*.13)
            add(calls,start+.19,x*.052)
        sound("meadow/birds"+str(variant),calls,-24)
    t = time(11.5)
    dusk = .23*noise(t,140,520)+.12*noise(t,710,1770)
    for start in [2.41,3.08,8.5]:
        u = time(.54)
        add(dusk,start,.92*np.hanning(len(u))*sweep(473+68*sine(1.7,u)))
    sound("bedroom/night",dusk,-29,True)


def home():
    bed = solid(192,.62,.094)
    add(bed,.081,solid(226,.48,.12))
    add(bed,.11,swish(.39,120,650)*.47)
    sound("bedroom/bed",bed,-16)
    quilt = swish(.73,290,1820)
    add(quilt,.05,swish(.35,950,4270)*.39)
    sound("bedroom/quilt",quilt,-15)
    t = time(10)
    breath = t*0
    for start in [.03,2.97,5.92,9.03]:
        add(breath,start,swish(.96,275,870,.28)+.2*swish(.96,1000,2040))
        if start>8: break
        add(breath,start+1.25,swish(1.31,190,650,.19)*.87)
    sound("bedroom/breath",breath,-24,True)
    for room, base, span in [("bedroom",243,9.7),("kitchen",390,10.4),("studio",334,8.6)]:
        t = time(span)
        x = noise(t,125,430)*.18+noise(t,540,1190)*.078
        for start in [1.3,span*.52,span-.84]:
            if room=="bedroom":
                add(x,start,swish(.73,310,1420)*.4)
            elif room=="kitchen":
                add(x,start,droplets(.56,2,780,1500)*1.5)
            else:
                add(x,start,swish(.34,650,2750)*.34)
            add(x,start+.15,solid(base,.35,.059)*.25)
        sound(room+"/room",x,-29,True)
    sound("kitchen/tap",stream(3.71,1.26),-17,True)
    t = time(3)
    sound("kitchen/pour",stream(3,.74)*.6+.75*sweep(404+137*t+.6*sine(8,t))*noise(t,26,92),-21)
    sound("kitchen/cup",solid(718,.46,.128,(1,1.69,2.85,4.1)),-17)
    basket = patter(.45,75,(560,2850),.014,.31)
    for i in range(4):
        add(basket,.054*i,.55*solid(182+17*i,.18,.057))
    sound("kitchen/basket",basket,-15)
    sound("studio/wood",solid(317,.3,.076),-17)
    sound("studio/jar",solid(1080,.32,.088,(1,1.43,2.36)),-19)
    sound("studio/brush",swish(.21,710,3800)+.56*swish(.21,200,880),-20)
    sound("studio/sponge",swish(.32,170,980,2)+.18*swish(.32,1400,3200),-17)


def garden():
    sound("pots/soil",droplets(.76,51,530,1510)+.38*swish(.76,345,2100),-15)
    sound("pots/leaf",patter(.58,125,(870,5030),.025,.4),-16)
    t = time(.87)
    sprout = sweep(390+380*t+24*sine(3.4,t))*np.hanning(len(t))
    sound("pots/grow",sprout+.38*patter(.87,65,(550,1550),.026,.73),-21)
    flower = t*0
    for start, freq in [(0,1255),(.076,1872),(.174,2510)]:
        add(flower,start,solid(freq,.67,.12,(1,2.04,3.24)))
    sound("pots/bloom",flower,-19)
    sound("pots/foliage",patter(9.3,820,(850,4550),.038,9.14)+.46*swish(9.3,310,1740,.08),-25,True)
    t = time(10.49)
    canopy = noise(t,450,2100)*(.77+.21*sine(.41,t)+.12*sine(.74,t))
    for start in [1.12,3.32,3.89,6.14,8.95]:
        add(canopy,start,swish(1.3,1100,5120,.24))
    sound("orchard/crown",canopy,-23,True)
    branch = patter(.62,63,(610,3990),.036,.35)
    for when in [.01,.089,.235]:
        add(branch,when,solid(rng.uniform(181,266),.32,.08)*1.3)
    sound("orchard/branch",branch,-13)
    hit = solid(126,.3,.057)
    add(hit,.014,swish(.18,620,3400)*.61)
    sound("orchard/fall",hit,-12)
    t = time(.6)
    sound("orchard/tumble",(.7+.24*sine(10,t))*patter(.6,126,(184,895),.016,.53),-18)
    sound("spring/brook",stream(8.7,.78),-22,True)
    t = time(7.43)
    sound("spring/falls",.24*noise(t,130,870)+.79*stream(7.43,1.42),-24,True)
    sound("spring/bubble",droplets(.45,6,550,1455),-15)
    sound("spring/splash",droplets(.58,36,710,2200)+swish(.58,370,3800)*np.exp(-time(.58)*4),-15)
    t = time(.65)
    f = 265+43*sine(3.3,t)+6*sine(30,t)
    frog = (sweep(f)+.64*sweep(2*f)+.25*sweep(4*f))*(.59+.41*sine(46,t))
    sound("spring/frog",frog*(np.hanning(len(t))**.81),-19)
    t = time(.58)
    sound("spring/dart",noise(t,340,2700)*(.51+.49*sine(48,t))*np.hanning(len(t)),-17)
    page = swish(.47,540,3360)
    add(page,.14,swish(.25,1110,6130)*.48)
    add(page,.32,solid(227,.15,.043)*.81)
    sound("ui/page",page,-15)
    sound("ui/twinkle",flower[3200:]*.45+note(time(len(flower[3200:])/RATE),1440,.104),-19)
    sound("ui/touch",solid(547,.17,.041,(1,1.63,2.53)),-19)


if __name__ == "__main__":
    forest()
    home()
    garden()
