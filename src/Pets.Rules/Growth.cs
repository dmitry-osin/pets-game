using System;

namespace Pets.Rules;

public readonly record struct BodyForm(float Size, float Spacing, float Head, float Sprouts, float Pattern, float Roundness)
{
    public static BodyForm Blend(BodyForm a, BodyForm b, float t)
    {
        if (t <= 0) return a;
        if (t >= 1) return b;
        float Mix(float x, float y) => x + (y-x)*t;
        return new(Mix(a.Size,b.Size),Mix(a.Spacing,b.Spacing),Mix(a.Head,b.Head),
            Mix(a.Sprouts,b.Sprouts),Mix(a.Pattern,b.Pattern),Mix(a.Roundness,b.Roundness));
    }
}

public enum WonderStage { Sapling, Bloom, Fireflies, Branches }
public enum MemoryBloom { None, Bud, Open, Permanent }

public readonly record struct Growth(int Stage, float Fraction, BodyForm Body, WonderStage Tree, bool Magic)
{
    // At day seven all transforms and the original embroidered pattern are unchanged.
    private static readonly BodyForm[] Keys = [
        new(.81f,.91f,1.14f,.38f,0,-.055f),
        new(.90f,.962f,1.07f,.54f,.64f,-.027f),
        new(1,1,1,1,1,0),
        new(1.038f,1.008f,1,1.06f,1,.065f)
    ];

    public static Growth At(int day, long generation = 1)
    {
        if (day < 1 || generation < 1) throw new ArgumentOutOfRangeException();
        int n = Math.Min(day,10)-1;
        int key = Math.Min(n/3,2);
        var body = BodyForm.Blend(Keys[key],Keys[key+1],(n-3*key)/3f);
        if (day <= 2) body = body with { Pattern = 0 };
        if (day <= 5) body = body with { Sprouts = Math.Min(.57f,body.Sprouts) };
        int stage = day switch { <=2 => 1, <=5 => 2, <=8 => 3, _ => 4 };
        var tree = generation > 1 ? WonderStage.Branches : (WonderStage)(stage-1);
        return new(stage,n/9f,body,tree,day is 3 or 6 or 9);
    }
}

// One stable address per story, independent of how often the scene is reloaded.
public readonly record struct MemorySlot(StoryId Story, long Branch, int Index, MemoryBloom Bloom, LeafColor Color)
{
    public static MemorySlot For(StoryId story, int day, LeafColor color, bool flew)
    {
        if (story.Generation < 1 || story.ProfileId == Guid.Empty || day < 1)
            throw new ArgumentOutOfRangeException();
        long offset = story.Generation-1;
        var bloom = flew ? MemoryBloom.Permanent : offset == 0 ? MemoryBloom.None :
            day < 10 ? MemoryBloom.Bud : MemoryBloom.Open;
        return new(story,offset/8,(int)(offset%8),bloom,color);
    }
}
