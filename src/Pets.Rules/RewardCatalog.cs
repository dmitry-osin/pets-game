using System;
using System.Collections.Generic;
using System.Linq;

namespace Pets.Rules;

public enum RewardGroup { Toys, Home, Garden }
public enum RewardSlot { Ball, Quilt, Rug, Lamp, Decor }
public sealed record RewardItem(int Id, RewardGroup Group, RewardSlot Slot, string Key);
public readonly record struct BoxLayout(bool Direct,int Left,int Middle,int Right)
{
    public int At(int index) => index switch { 0=>Left, 1=>Middle, 2=>Right, _=>-1 };
}

public sealed record RewardOffer(StoryId Story, Guid Id, BoxLayout Boxes);

public sealed class RewardCatalog
{
    // Format 23 always replays the original availability rules, even after catalog expansion.
    public static RewardCatalog Current => Version03;
    public static readonly RewardCatalog Version03=new([
        new(1,RewardGroup.Toys,RewardSlot.Ball,"rainbow"),
        new(2,RewardGroup.Toys,RewardSlot.Ball,"flowers"),
        new(3,RewardGroup.Toys,RewardSlot.Ball,"stars"),
        new(4,RewardGroup.Home,RewardSlot.Quilt,"quilt"),
        new(5,RewardGroup.Home,RewardSlot.Rug,"rug"),
        new(6,RewardGroup.Home,RewardSlot.Lamp,"moon"),
        new(7,RewardGroup.Garden,RewardSlot.Decor,"lantern"),
        new(8,RewardGroup.Garden,RewardSlot.Decor,"mushroom"),
        new(9,RewardGroup.Garden,RewardSlot.Decor,"fairy")
    ]);

    public IReadOnlyList<RewardItem> Items { get; }
    public RewardCatalog(IEnumerable<RewardItem> entries)
    {
        Items=entries.OrderBy(x=>x.Id).ToArray();
        if (Items.Any(x=>x.Id<1 || !Enum.IsDefined(x.Group) || !Enum.IsDefined(x.Slot) ||
            string.IsNullOrWhiteSpace(x.Key)) || Items.DistinctBy(x=>x.Id).Count()!=Items.Count ||
            !new[]{7,8,9}.All(id=>Items.Any(x=>x.Id==id && x.Slot==RewardSlot.Decor)))
            throw new ArgumentException("Invalid reward catalog.");
    }

    public RewardItem Find(int id) => Items.First(x=>x.Id==id);

    public BoxLayout Plan(IEnumerable<int> obtained)
    {
        var owned=obtained.ToHashSet();
        var available=Items.Where(x=>!owned.Contains(x.Id)).Select(x=>(int)x.Group).ToHashSet();
        int Next(int index) => available.Contains(index) ? index :
            available.Contains((index+1)%3) ? (index+1)%3 : (index+2)%3;
        return available.Count==0 ? new(true,7,8,9) : new(false,Next(0),Next(1),Next(2));
    }

    public int Pick(BoxLayout plan,int index,IEnumerable<int> obtained,int roll)
    {
        var owned=obtained.ToHashSet();
        if (index is <0 or >2 || roll<0 || plan!=Plan(owned)) return 0;
        if (plan.Direct) return plan.At(index);
        var pool=Items.Where(x=>(int)x.Group==plan.At(index) && !owned.Contains(x.Id)).ToArray();
        return pool[roll%pool.Length].Id;
    }
}
