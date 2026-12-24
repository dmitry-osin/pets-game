using System;
using System.Collections.Generic;
using System.Linq;

namespace Pets.Rules;

public readonly record struct Outfit(BallId Ball,bool Quilt,bool Rug,bool Lamp);
public sealed record Portrait(Guid Id,int Spot);
public sealed record Grant(RewardOffer Offer,int Box,int Item,LeafColor Color,Guid Flower,Portrait? Photo)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Ending { get; init; }
}

public sealed record RewardLedger(RewardOffer? Offer,Grant[] Grants,Outfit Wear,Placement[] Places,bool Editing=false)
{
    public static readonly RewardLedger Empty=new(null,[],default,[]);
    // A verified publication decodes a fresh copy of the complete snapshot before rename.
    public bool Equals(RewardLedger? other) => ReferenceEquals(this,other) || other!=null &&
        Editing==other.Editing && Offer==other.Offer && Wear==other.Wear && Grants.AsSpan().SequenceEqual(other.Grants) &&
        Places.AsSpan().SequenceEqual(other.Places);
    public override int GetHashCode() => HashCode.Combine(Offer,Wear,Grants.Length,Places.Length,Editing);

    private static RewardCatalog Catalog => RewardCatalog.Version03;

    public int Available(Ornament kind) => (kind.Owner>0 ?
        Grants.Count(x=>x.Offer.Story.Generation==kind.Owner && x.Flower!=Guid.Empty) :
        Grants.Count(x=>x.Item==kind.Item))-Places.Count(x=>x.Kind==kind);

    public bool Owns(int item) => Grants.Any(x=>x.Item==item);

    private bool Equipped() => (Wear.Ball==BallId.Original || Enum.IsDefined(Wear.Ball) && Owns((int)Wear.Ball)) &&
        (!Wear.Quilt || Owns(4)) && (!Wear.Rug || Owns(5)) && (!Wear.Lamp || Owns(6));

    internal bool Valid(LifeState life)
    {
        if(Editing && life.Visitors?.Garden!=true && life.Phase is not (LifePhase.Gift or LifePhase.PersonalFlower or LifePhase.StoryEnd)) return false;
        bool given=life.Phase is >=LifePhase.Gift and <=LifePhase.StoryEnd;
        if (Grants==null || Places==null || Grants.Length!=life.Story.Generation-(given ? 0 : 1) ||
            Places.Length>24 || Places.DistinctBy(x=>x.Spot).Count()!=Places.Length ||
            Places.Count(p=>p.Kind.Owner>0)>8 || Places.Count(p=>p.Kind.Owner==0)>16) return false;
        var ids=new HashSet<Guid>();
        var owned=new HashSet<int>();
        for(int i=0;i<Grants.Length;i++)
        {
            var grant=Grants[i];
            bool current=i+1==life.Story.Generation;
            if (grant?.Offer is not { } entry || entry.Story!=new StoryId(life.Story.ProfileId,i+1) ||
                entry.Id==Guid.Empty || !ids.Add(entry.Id) || !Enum.IsDefined(grant.Color) ||
                current && grant.Color!=life.Color || grant.Box is <0 or >2 || entry.Boxes!=Catalog.Plan(owned) ||
                !Catalog.Items.Any(x=>x.Id==grant.Item)) return false;
            if (grant.Ending is { } key && (current || key.Length!=64 ||
                key.AsSpan().ContainsAnyExcept("0123456789ABCDEF".AsSpan()))) return false;
            var expected=entry.Boxes.At(grant.Box);
            if (entry.Boxes.Direct ? expected!=grant.Item :
                owned.Contains(grant.Item) || expected!=(int)Catalog.Find(grant.Item).Group) return false;
            owned.Add(grant.Item);
            if ((grant.Flower!=Guid.Empty)!=(!current || life.Phase>=LifePhase.PersonalFlower) ||
                grant.Flower!=Guid.Empty && !ids.Add(grant.Flower) ||
                (grant.Photo!=null)!=(!current || life.Phase>=LifePhase.Portrait)) return false;
            if (grant.Photo is { } photo && (photo.Id==Guid.Empty || !ids.Add(photo.Id) ||
                photo.Spot!=-1 && !GardenLayout.Fits(new(0,i+1),photo.Spot))) return false;
        }
        if (Offer!=null && (life.Phase is not (LifePhase.FreeFlight or LifePhase.Boxes) ||
            Offer.Story!=life.Story || Offer.Id==Guid.Empty || ids.Contains(Offer.Id) ||
            Offer.Boxes!=Catalog.Plan(owned) || Wear!=default)) return false;
        return (life.Phase!=LifePhase.Boxes || Offer!=null) && Equipped() &&
            Places.All(p=>GardenLayout.Fits(p.Kind,p.Spot) && (!p.Switched || p.Kind.Item==7) && Available(p.Kind)>=0);
    }

    internal static bool Follows(LifeState prior,LifeState next)
    {
        var before=prior.Rewards ?? Empty;
        var after=next.Rewards ?? Empty;
        if (before.Offer!=null && before.Offer!=(next.Phase==LifePhase.Gift ?
            after.Grants.LastOrDefault()?.Offer : after.Offer)) return false;
        if (before.Offer==null && after.Offer!=null && next.Phase!=LifePhase.Boxes) return false;
        if (before.Grants.Length>after.Grants.Length) return false;
        for(int i=0;i<before.Grants.Length;i++)
        {
            var a=before.Grants[i];
            var b=after.Grants[i];
            if (a.Flower==Guid.Empty && next.Phase==LifePhase.PersonalFlower) a=a with { Flower=b.Flower };
            if (a.Photo==null && next.Phase==LifePhase.Portrait) a=a with { Photo=b.Photo };
            if (a!=b) return false;
        }
        return true;
    }

    public static WorldSnapshot Open(WorldSnapshot w)
    {
        if (w.Life is not { Phase:LifePhase.FreeFlight } life) return w;
        var book=life.Rewards ?? Empty;
        if (book.Offer==null)
        {
            book=book with { Wear=default,Offer=new(life.Story,Guid.NewGuid(),Catalog.Plan(book.Grants.Select(x=>x.Item))) };
            w=w with { Pictures=default,Ball=new(2.2f,1.2f) };
        }
        return w with { Life=life with { Rewards=book,Phase=LifePhase.Boxes } };
    }

    public static WorldSnapshot Back(WorldSnapshot w) => w.Life is { Phase:LifePhase.Boxes } life ?
        w with { Life=life with { Phase=LifePhase.FreeFlight } } : w;

    public static WorldSnapshot Choose(WorldSnapshot w,RewardOffer offer,int box,int roll)
    {
        if (w.Life is not { Phase:LifePhase.Boxes, Rewards:{ } g } life || offer!=g.Offer ||
            offer.Story!=life.Story || g.Grants.Length!=life.Story.Generation-1) return w;
        int item=Catalog.Pick(offer.Boxes,box,g.Grants.Select(x=>x.Item),roll);
        if (item==0) return w;
        var grant=new Grant(offer,box,item,life.Color,Guid.Empty,null);
        return w with { Life=life with { Phase=LifePhase.Gift,Rewards=g with { Offer=null,Grants=[..g.Grants,grant] } } };
    }

    public static WorldSnapshot Equip(WorldSnapshot w,int item)
    {
        if (w.Life is not { Rewards:{ } g,Phase:LifePhase.Gift or LifePhase.StoryEnd or LifePhase.Living } life ||
            item is <0 or >6 || item>0 && !g.Owns(item)) return w;
        var outfit=item switch
        {
            <=3=>g.Wear with { Ball=(BallId)item },
            4=>g.Wear with { Quilt=!g.Wear.Quilt },
            5=>g.Wear with { Rug=!g.Wear.Rug },
            _=>g.Wear with { Lamp=!g.Wear.Lamp }
        };
        return w with { Life=life with { Rewards=g with { Wear=outfit } } };
    }

    public static WorldSnapshot Store(WorldSnapshot w) => w.Life is { Phase:LifePhase.Gift } life ?
        w with { Life=life with { Phase=LifePhase.Seed,Rewards=life.Rewards! with { Editing=false } } } : w;

    public static WorldSnapshot Bloom(WorldSnapshot w) => w.Life?.Phase!=LifePhase.Seed ? w :
        Update(w,LifePhase.PersonalFlower,w.Life.Rewards!.Grants[^1] with { Flower=Guid.NewGuid() });

    public static WorldSnapshot Pose(WorldSnapshot w)
    {
        if (w.Life is not { Phase:LifePhase.PersonalFlower,Rewards:{ } g } life) return w;
        var spot=Array.FindIndex(g.Places,p=>p.Kind.Owner==life.Story.Generation);
        return Update(w,LifePhase.Portrait,g.Grants[^1] with { Photo=new(Guid.NewGuid(),spot<0 ? -1 : g.Places[spot].Spot) });
    }

    private static WorldSnapshot Update(WorldSnapshot w,LifePhase phase,Grant grant)
    {
        var life=w.Life!;
        var book=life.Rewards!;
        var entries=(Grant[])book.Grants.Clone();
        entries[^1]=grant;
        return w with { Life=life with { Phase=phase,Rewards=book with { Grants=entries,Editing=false } } };
    }

    public static WorldSnapshot Finish(WorldSnapshot w) => w.Life is { Phase:LifePhase.Portrait } life ?
        w with { Life=life with { Phase=LifePhase.StoryEnd } } : w;
}
