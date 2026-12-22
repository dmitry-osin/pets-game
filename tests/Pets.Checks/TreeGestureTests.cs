using Pets.Rules;

namespace Pets.Checks;

internal static class TreeGestureTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    private static TreeGesture Rock()
    {
        var g = new TreeGesture();
        g.Sample(-.12f);
        g.Sample(.13f);
        g.Sample(-.14f);
        return g;
    }

    public static void ShakeOnce()
    {
        foreach (var tree in Enum.GetValues<TreeKind>())
        {
            var click = new TreeGesture();
            click.Sample(.009f);
            Check(click.Finish(tree,6,false).Count is 1 or 2,"Click");
            var pull = new TreeGesture();
            pull.Sample(-.11f);
            pull.Sample(0);
            Check(pull.Finish(tree,6,false).Count is 2 or 3,"Pull and return");
            var rock = Rock();
            Check(rock.Finish(tree,6,false).Count is 3 or 4,"Single strongest motion");
            Check(rock.Finish(tree,6,false).Count==0,"Repeated release");
            Check(Rock().Finish(tree,1,false).Count==1,"Last fruit");
            Check(Rock().Finish(tree,0,false).Count==0,"Empty crown");
            Check(Rock().Finish(tree,6,true).Count==0,"Can takes priority");
        }
    }

    public static void ReloadAfterDetach()
    {
        const TreeKind tree = TreeKind.Pear;
        var stock = new Pantry();
        var orchard = new Orchard(stock,new(),OrchardState.Initial);
        var ids = orchard.Detach(tree,Rock().Finish(tree,6,false));
        Check(ids.Length is 3 or 4 && ids.Distinct().Count()==ids.Length,"Distinct ids");
        var snapshot = WorldSnapshot.New(Guid.NewGuid()) with { Orchard=orchard.Capture(), Basket=stock.CaptureAtRest() };
        var restored = WorldCodec.Decode(WorldCodec.Encode(snapshot)).State!;
        Check(restored.Basket.Outside.Select(f=>f.Id).SequenceEqual(ids),"Same ids after restart");
        Check(stock.Outside.All(f=>f.Use==FruitUse.InAction),"Saving does not stop flight");
        orchard.Advance(10);
        var more = orchard.Detach(tree,Rock().Finish(tree,6,false));
        Check(more.Length+ids.Length==6 && orchard.Remaining(tree,0)==80,"Skip unripe slots");
        Check(orchard.Detach(tree,Rock().Finish(tree,6,false)).Length==0,"No repeat");
    }

    public static void Protected()
    {
        var stock = new Pantry();
        var orchard = new Orchard(stock,new(),OrchardState.Initial);
        for (int i=0;i<14;i++) stock.Harvest(FruitKind.Pear,Location.Orchard,new(1,1));
        var selected = stock.Outside[0].Id;
        var oldest = stock.Outside[1].Id;
        stock.Protect(selected,FruitUse.Selected);
        var ids = orchard.Detach(TreeKind.Apple,Rock().Finish(TreeKind.Apple,8,false));
        Check(stock.Outside.Count==14 && stock.Outside[0].Id==selected && stock.Outside.All(f=>f.Id!=oldest),"Oldest free");
        foreach (var item in stock.Outside.ToArray()) stock.Protect(item.Id,FruitUse.InAction);
        var before = stock.Count(FruitKind.Pear);
        var shake = Rock().Finish(TreeKind.Pear,6,false);
        var direct = orchard.Detach(TreeKind.Pear,shake);
        Check(direct.Length==shake.Count && direct.All(id=>id==Guid.Empty) &&
            stock.Count(FruitKind.Pear)==before+shake.Count && stock.Outside.Count==14,"Direct to basket");
        Check(orchard.Capture().Pears.Count(t=>t==90)==shake.Count,"All detached slots growing");
    }
}
