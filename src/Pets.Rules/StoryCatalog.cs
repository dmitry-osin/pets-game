using System;
using System.Linq;

namespace Pets.Rules;

public enum Chapter { Birth, Food, Play, Garden, Art, Growth, Change, Gift }

// Event numbers follow the album design. A single action can discover several preferences.
public sealed record MemoryFrame(int Version, Guid Id, int Number, int Action, long Marks, int Day,
    LeafColor Color, RoutePoint Place, DayPhase Light, int Detail, BranchChoice Branch, Guid Drawing, long Visitor)
{
    public bool Has(int code) => (Marks & (1L<<code))!=0;

    public Chapter Theme() => Action switch
    {
        0 or 1 or 2 => Chapter.Birth,
        >=3 and <=5 => Chapter.Growth,
        >=6 and <=20 => Chapter.Food,
        >=27 and <=31 => Chapter.Garden,
        37 or 38 => Chapter.Art,
        >=52 and <=55 => Chapter.Change,
        50 when Branch!=BranchChoice.None => Chapter.Gift,
        56 or 57 => Chapter.Gift,
        _ => Chapter.Play
    };
}

public readonly record struct DrawingMoment(Guid Drawing,int Day,DayPhase Light,int After);

public sealed record StoryJournal(StoryId Story,MemoryFrame[] Frames)
{
    public DrawingMoment[] Works { get; init; }=[];
    public bool Equals(StoryJournal? other) => ReferenceEquals(this,other) ||
        other!=null && Story==other.Story && Frames.AsSpan().SequenceEqual(other.Frames) && Works.AsSpan().SequenceEqual(other.Works);
    public override int GetHashCode() => HashCode.Combine(Story,Frames.Length);
    internal bool Extends(StoryJournal prior) => Story==prior.Story && Frames.AsSpan().StartsWith(prior.Frames) && Works.AsSpan().StartsWith(prior.Works);

    public bool Valid(StoryId story,LeafColor color,ArtworkCatalog? art=null)
    {
        if (Story!=story || Frames is not {Length: >0 and <=45}) return false;
        if(Works==null) return false;
        int previous=0,original=0;
        foreach(var work in Works)
        {
            if(work.Drawing==Guid.Empty || work.After<previous || work.After>Frames.Length ||
                work.Day<1 || !Enum.IsDefined(work.Light)) return false;
            if(art!=null)
            {
                original=art.Originals.IndexOf(work.Drawing,original);
                if(original<0) return false;
                original++;
            }
            previous=work.After;
        }
        long seen=0;
        for(int i=0;i<Frames.Length;i++)
        {
            var f=Frames[i];
            if (f==null || f.Version!=1 || f.Id==Guid.Empty || f.Number!=i+1 || f.Day<1 ||
                f.Color!=color || !Enum.IsDefined(f.Light) || !Enum.IsDefined(f.Branch) || !f.Place.Valid ||
                !StoryCatalog.Supported(f.Action) || f.Marks==0 || (seen & f.Marks)!=0 ||
                (f.Marks & ~((1L<<f.Action)|(7L<<24)))!=0 ||
                (f.Action is 37 or 38) != (f.Drawing!=Guid.Empty) ||
                f.Drawing!=Guid.Empty && art!=null && !art.Originals.Contains(f.Drawing) ||
                f.Action is >=6 and <=19 && (f.Detail<0 || f.Detail>FruitCatalog.Get((FruitKind)(f.Action-6)).Bites) ||
                f.Action is >=27 and <=31 && !Enum.IsDefined((FruitKind)f.Detail) ||
                f.Action is 56 or 57 && f.Detail is <1 or >9 ||
                f.Action==50 && f.Detail is <7 or >9 ||
                f.Action==49 && (!Enum.IsDefined((LeafColor)f.Detail) || f.Visitor<=0 || f.Visitor>=story.Generation)) return false;
            for(int j=0;j<i;j++) if (Frames[j].Id==f.Id) return false;
            seen|=f.Marks;
        }
        return true;
    }
}

public static class StoryCatalog
{
    public static bool Supported(int code) => code is >=1 and <=35 or 37 or 38 or 49 or 50 or >=52 and <=57;

    public static WorldSnapshot Record(WorldSnapshot state,int action,int detail=0,Guid drawing=default,long visitor=0)
    {
        if (state.Life is not { Egg:null } life || !Supported(action) || action is 24 or 25) return state;
        var frames=life.Journal?.Frames ?? [];
        long marks=action==26 ? 0 : 1L<<action;
        foreach(var f in frames) marks&=~f.Marks;
        if (marks==0 && action!=26) return state;
        var key=Guid.NewGuid();
        FruitKind? food=action is >=6 and <=19 ? (FruitKind)(action-6) : null;
        BallId? toy=action is >=32 and <=35 ? (BallId)(action-32) : null;
        FavoriteActivity? activity=action switch
        {
            21=>FavoriteActivity.Petting, 26=>FavoriteActivity.Drawing,
            >=27 and <=31=>FavoriteActivity.Gardening,
            >=32 and <=35=>FavoriteActivity.Ball,
            _=>null
        };
        var next=life.Discover(key,food,toy,activity);
        if(next.Discoveries.Food==key) marks|=1L<<24;
        if(next.Discoveries.Toy==key) marks|=1L<<25;
        if(next.Discoveries.Activity==key) marks|=1L<<26;
        if(marks==0) return state;
        var photo=new MemoryFrame(1,key,frames.Length+1,action,marks,state.Pet.Day,life.Color,
            state.Route.Origin,WorldClock.PhaseAt(state.ActiveSeconds),detail,life.Change?.Branch??BranchChoice.None,drawing,visitor);
        return state with { Life=next with { Journal=new(life.Story,[..frames,photo]) { Works=life.Journal?.Works ?? [] } } };
    }

    public static WorldSnapshot Transition(WorldSnapshot before,WorldSnapshot after)
    {
        if(before.Life is not {} old || after.Life is not { Egg:null } life || old.Story!=life.Story) return after;
        if (old.Phase!=life.Phase)
        {
            int action=life.Phase switch
            {
                LifePhase.Naming when old.Phase==LifePhase.Hatching => 1,
                LifePhase.Waking when Growth.At(after.Pet.Day).Magic => Growth.At(after.Pet.Day).Stage+1,
                LifePhase.Cocoon=>52, LifePhase.MagicNight=>53, LifePhase.WaitFlight=>54,
                LifePhase.FreeFlight when old.Phase==LifePhase.Orbit=>55,
                LifePhase.Gift=>56, LifePhase.Portrait=>57, _=>0
            };
            if(action!=0) after=Record(after,action,action>=56 ? life.Rewards!.Grants[^1].Item : 0);
        }
        if(life.Name!=PetName.None && old.Name==PetName.None) after=Record(after,2);
        if(before.Bed.Stage==NightStage.Settling && after.Bed.Stage==NightStage.Moon) after=Record(after,23);
        if(after.Catalog.Originals.Length>before.Catalog.Originals.Length)
        {
            var id=after.Catalog.Originals[^1];
            var prior=after.Life!.Journal;
            after=Record(after,37,drawing:id);
            if(prior!=null && prior==after.Life!.Journal)
            {
                var work=new DrawingMoment(id,after.Pet.Day,WorldClock.PhaseAt(after.ActiveSeconds),prior.Frames.Length);
                after=after with { Life=after.Life with { Journal=prior with { Works=[..prior.Works,work] } } };
            }
        }
        if(before.Pictures!=after.Pictures)
            for(var room=Location.Bedroom;room<=Location.Studio;room++)
                if(after.Pictures.In(room) is {} picture && before.Pictures.In(room)!=picture)
                    after=Record(after,38,(int)room,picture);
        if(life.Visitors is { Focus:>0 } book && book.Focus!=old.Visitors?.Focus && life.Phase==LifePhase.Living)
            after=Record(after,49,(int)life.Rewards!.Grants[book.Focus-1].Color,visitor:book.Focus);
        if(life.Rewards is {} items && old.Rewards is {} previousItems && items.Places!=previousItems.Places)
            foreach(var p in items.Places)
                if(p.Kind.Item>0 && !previousItems.Places.Any(o=>o.Spot==p.Spot && o.Kind==p.Kind))
                    after=Record(after,50,p.Kind.Item);
        return after;
    }
}
