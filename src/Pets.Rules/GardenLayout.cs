using System;
using System.Linq;

namespace Pets.Rules;

// A nonzero owner is the generation within this profile, never an inventory item.
public readonly record struct Ornament(int Item,long Owner);
public readonly record struct Placement(int Spot,Ornament Kind,bool Switched=false);
public readonly record struct Spot(int Id,float X,float Y,bool Blocked=false);

public static class GardenLayout
{
    public const int FlowerStart=20, End=30;

    public static bool Fits(Ornament kind,int spot) => kind.Owner>0 ?
        kind.Item==0 && spot is >=FlowerStart and <End :
        kind is { Item: >=7 and <=9, Owner:0 } && spot is >=0 and <FlowerStart;

    public static bool Full(RewardLedger g,Ornament kind) =>
        g.Places.Count(p=>(p.Kind.Owner>0)==(kind.Owner>0)) >= (kind.Owner>0 ? 8 : 16);

    public static bool Allowed(RewardLedger g,Ornament kind,int from,int to)
    {
        if (!Fits(kind,to) || from==to) return false;
        bool occupied=g.Places.Any(p=>p.Spot==to);
        if (from>=0) return !occupied && g.Places.Any(p=>p.Spot==from && p.Kind==kind);
        return from==-1 && g.Available(kind)>0 && occupied==Full(g,kind);
    }

    public static int Nearest(RewardLedger g,Ornament kind,int from,ReadOnlySpan<Spot> points,
        float x,float y,float radius)
    {
        float best=radius*radius;
        int found=-1;
        foreach(var point in points)
        {
            float dx=x-point.X,dy=y-point.Y,d=dx*dx+dy*dy;
            if (point.Blocked || !float.IsFinite(d) || d>best || d==best && found>=0 && point.Id>=found ||
                !Allowed(g,kind,from,point.Id)) continue;
            best=d;
            found=point.Id;
        }
        return found;
    }

    public static RewardLedger Put(RewardLedger g,Ornament kind,int from,int to)
    {
        if (!Allowed(g,kind,from,to)) return g;
        bool light=g.Places.Any(p=>p.Spot==from && p.Switched);
        return g with { Places=[..g.Places.Where(p=>p.Spot!=from && p.Spot!=to),new(to,kind,light)] };
    }

    public static RewardLedger Remove(RewardLedger g,int spot) => !g.Places.Any(p=>p.Spot==spot) ? g :
        g with { Places=g.Places.Where(p=>p.Spot!=spot).ToArray() };

    public static RewardLedger Toggle(RewardLedger g,int spot) => !g.Places.Any(p=>p.Spot==spot && p.Kind.Item==7) ? g :
        g with { Places=g.Places.Select(p=>p.Spot==spot ? p with { Switched=!p.Switched } : p).ToArray() };
}
