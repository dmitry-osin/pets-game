using Pets.Rules;
using Pets.Storage;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class StoryTests
{
    private static WorldSnapshot NewPet()
    {
        var egg=Birth.EndIntro(Birth.Create(Guid.NewGuid(), LeafColor.Spring, FruitKind.Pear, BallId.Original,
            FavoriteActivity.Ball, AudioLevels.Defaults));
        for (int i=0;i<3;i++) egg=Birth.Stroke(egg);
        var born=StoryCatalog.Transition(egg,Birth.Hatch(egg,StoryStore.BirthKey(egg.Life!)));
        return StoryCatalog.Transition(born,Birth.FinishNaming(born,PetName.Leaf)) with { Revision=1 };
    }

    internal static void Facts()
    {
        var state=NewPet();
        Check(state.Life!.Journal!.Frames.Length==2,"Birth and name");
        var play=StoryCatalog.Record(state,32);
        var frame=play.Life!.Journal!.Frames[^1];
        Check(frame.Has(25) && frame.Has(26) && frame.Has(32) && play.Life.Discoveries.Toy==frame.Id
            && play.Life.Discoveries.Activity==frame.Id,"Three results, one photo");
        Check(StoryCatalog.Record(play,32)==play,"Never duplicate a fact");
        var food=StoryCatalog.Record(play,19);
        Check(food.Life!.Journal!.Frames[^1].Has(24) && food.Life.Discoveries.Food!=frame.Id,"Favorite pear");
        var other=StoryCatalog.Record(NewPet(),32);
        Check(other.Life!.Journal!.Frames[^1].Id!=frame.Id,"Names do not identify pets");
        Check(WorldCodec.Decode(WorldCodec.Encode(food),true).State==food,"Facts round trip");
        var lost=food.Life with { Journal=null };
        Check(!lost.CanFollow(food.Life),"History cannot be erased");
        Check(!StoryCatalog.Supported(36) && !StoryCatalog.Supported(51),"Unavailable toy and carousel");
        for (int i=1;i<=57;i++)
            Check(StoryCatalog.Supported(i)==(i is not (36 or >=39 and <=48 or 51)), $"Coverage {i}");
    }

    internal static void Pages()
    {
        var world=NewPet();
        foreach(int code in new[]{3,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,27,52,56})
            world=StoryCatalog.Record(world,code,code==56 ? 2 : 0);
        var id=Guid.NewGuid();
        world=StoryCatalog.Transition(world,world with { Catalog=world.Catalog.Publish(id,FinishChoice.Book).Catalog });
        var life=world.Life!;
        var book=new StoryVolume(life.Story,life.Name,life.Color,life.Journal!.Frames,[id],life.Preferences,false);
        Check(book.Pages.Select(p=>p.Theme).Distinct().Count()==8,"Eight populated chapters");
        Check(book.Pages.Count(p=>p.Theme==Chapter.Food)>1 && book.Pages.All(p=>p.Photos.Length is >0 and <=4),"Overflow");
        Check(book.Pages.SelectMany(p=>p.Photos).Count(f=>f.Drawing==id)==1,"No duplicate drawing");
        var anchor=book.Pages[^1].Photos[0];
        Check(book.Pages[book.Find(anchor.Id)].Photos.Contains(anchor),"Restore by photo");
        var shelf=new BookShelf([]).Choose(1,anchor.Id);
        var marked=world with { Life=life with { Shelf=shelf } };
        Check(WorldCodec.Decode(WorldCodec.Encode(marked),true).State==marked,"Cover persists");
    }

    internal static void InvalidPlant()
    {
        var world=StoryCatalog.Record(NewPet(),27,99);
        Check(!world.IsValid(),"Invalid plant cannot reach the viewer");
        Check(!StoryCatalog.Record(NewPet(),19,99).IsValid(),"Invalid bite cannot reach the viewer");
    }

    internal static void ImportedOrder()
    {
        using var box=new Sandbox();
        var source=box.Seed();
        var opened=WorldStore.Open(box.Root);
        using var store=opened.Store!;
        var w=opened.State!;
        var id=Guid.NewGuid();
        var now=StoryCatalog.Transition(w,w with { Catalog=w.Catalog.Publish(id,FinishChoice.Book).Catalog });
        var volume=store.Stories!.Volume(now,1)!;
        Check(volume.Photos.Where(f=>f.Action==37).Select(f=>f.Drawing).SequenceEqual(now.Catalog.Originals),
            "Preserve imported drawings before new ones");
        var later=StoryCatalog.Transition(now,now with { Pet=SessionStart.AtAge(8),
            Catalog=now.Catalog.Publish(Guid.NewGuid(),FinishChoice.Book).Catalog });
        Check(store.Stories.Volume(later,1)!.Photos.Last(f=>f.Action==37).Day==8,"Remember later drawing age");
    }

    internal static void Originals()
    {
        var state=NewPet();
        var id=Guid.NewGuid();
        var catalog=state.Catalog.Publish(id,FinishChoice.Book).Catalog;
        var first=StoryCatalog.Transition(state,state with { Catalog=catalog });
        var placed=StoryCatalog.Transition(first,first with { Pictures=new(id,null,null) });
        var next=Guid.NewGuid();
        var edited=StoryCatalog.Transition(placed,placed with {
            Catalog=catalog.Publish(next,FinishChoice.Book).Catalog, Pictures=new(next,null,null) });
        var photos=edited.Life!.Journal!.Frames;
        Check(photos.Length==4 && photos[^1].Has(38) && photos[^1].Drawing==id && photos[^2].Drawing==id,
            "Frame retains original after editing");
        Check(edited.IsValid(),"Valid drawing references");
        Check(!(edited with { Catalog=ArtworkCatalog.Empty, Pictures=default }).IsValid(),"Missing original rejected");
    }
}
