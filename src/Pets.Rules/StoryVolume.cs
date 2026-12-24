using System;
using System.Linq;

namespace Pets.Rules;

public readonly record struct Bookmark(long Owner, Guid Cover, Guid Page,PetName LateName=PetName.None);

public sealed record BookShelf(Bookmark[] Marks)
{
    public long Active { get; init; }
    public bool Equals(BookShelf? other) => ReferenceEquals(this,other) ||
        other!=null && Active==other.Active && Marks.AsSpan().SequenceEqual(other.Marks);
    public override int GetHashCode()=>Marks.Length;
    internal bool Valid(long max) => Marks!=null && Active>=0 && Active<=max && Marks.All(m=>m.Owner>0 && m.Owner<=max && Enum.IsDefined(m.LateName)) &&
        Marks.Select(m=>m.Owner).Distinct().Count()==Marks.Length;
    public Bookmark For(long owner) => Marks.FirstOrDefault(x=>x.Owner==owner) with { Owner=owner };
    private BookShelf Put(Bookmark mark) => For(mark.Owner)==mark ? this :
        this with { Marks=[..Marks.Where(x=>x.Owner!=mark.Owner),mark] };
    public BookShelf Choose(long owner,Guid cover) => Put(For(owner) with { Cover=cover });
    public BookShelf NameOnce(StoryVolume volume,PetName choice)
    {
        var entry=For(volume.Story.Generation);
        if (!volume.Complete || volume.Name!=PetName.None || entry.LateName!=PetName.None ||
            !Enum.IsDefined(choice) || choice==PetName.None) return this;
        return Put(entry with { LateName=choice });
    }
    public BookShelf Remember(long owner,Guid page) => Put(For(owner) with { Page=page });
}

public sealed record Spread(Chapter Theme,MemoryFrame[] Photos);

public sealed class StoryVolume
{
    public StoryId Story { get; }
    public PetName Name { get; }
    public string Caption=>Complete && Name==PetName.None ? "Бабочка" : PetNames.Caption(Name);
    public LeafColor Color { get; }
    public Preferences Likes { get; }
    public bool Complete { get; }
    public Spread[] Pages { get; }
    public MemoryFrame[] Photos { get; }
    public StoryVolume(StoryId story,PetName name,LeafColor color,MemoryFrame[] frames,
        Guid[] drawings,Preferences likes,bool complete,DrawingMoment[]? works=null)
    {
        Story=story;
        Name=name;
        Color=color;
        Likes=likes;
        Complete=complete;
        var timeline=new System.Collections.Generic.List<MemoryFrame>();
        var seen=frames.Where(f=>f.Action==37).Select(f=>f.Drawing).ToHashSet();
        foreach(var w in works ?? []) seen.Add(w.Drawing);
        MemoryFrame Drawing(Guid id,int day,DayPhase light)=>new(1,id,0,37,0,day,color,
            new(Location.Studio),light,0,BranchChoice.None,id,0);
        foreach(var old in drawings)
            if(!seen.Contains(old)) timeline.Add(Drawing(old,0,DayPhase.Day));
        int next=0;
        foreach(var frame in frames)
        {
            timeline.Add(frame);
            while(works!=null && next<works.Length && works[next].After==frame.Number)
            {
                var work=works[next++];
                timeline.Add(Drawing(work.Drawing,work.Day,work.Light));
            }
        }
        var all=timeline.ToArray();
        Pages=Enum.GetValues<Chapter>().SelectMany(theme=>all.Where(f=>f.Theme()==theme)
            .Chunk(4).Select(group=>new Spread(theme,group))).ToArray();
        Photos=Pages.SelectMany(p=>p.Photos).ToArray();
    }

    public int Find(Guid anchor) => Math.Max(0,Array.FindIndex(Pages,p=>p.Photos.Any(f=>f.Id==anchor)));
    public MemoryFrame? Cover(Guid chosen) => Photos.FirstOrDefault(f=>f.Id==chosen) ??
        Photos.FirstOrDefault(f=>f.Action==57) ?? Photos.FirstOrDefault();
}
