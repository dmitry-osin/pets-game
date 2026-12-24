using Pets.Rules;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class GardenLayoutTests
{
    internal static void Places()
    {
        var g=RewardLedger.Empty;
        var grants=new List<Grant>();
        for(int i=1;i<=26;i++)
        {
            var layout=RewardCatalog.Current.Plan(grants.Select(x=>x.Item));
            int id=i<=9 ? i : 7;
            var story=new StoryId(Guid.NewGuid(),i);
            grants.Add(new(new(story,Guid.NewGuid(),layout),i<=9?(i-1)/3:0,id,LeafColor.Spring,
                Guid.NewGuid(),new(Guid.NewGuid(),-1)));
        }
        g=g with { Grants=grants.ToArray() };
        var first=new Ornament(7,0);
        Check(g.Available(first)==18,"Stock");
        var targets=new[]{new Spot(3,10,0),new Spot(2,-10,0),new Spot(0,0,0,true)};
        Check(GardenLayout.Nearest(g,first,-1,targets,0,0,12)==2,"Stable tie, blocked spot");
        Check(GardenLayout.Nearest(g,first,-1,targets,0,0,5)==-1,"Outside");
        for(int i=0;i<16;i++) g=GardenLayout.Put(g,first,-1,i);
        for(int i=0;i<8;i++) g=GardenLayout.Put(g,new(0,i+1),-1,20+i);
        Check(g.Places.Length==24 && g.Available(first)==2,"Independent limits");
        Check(GardenLayout.Put(g,first,-1,16)==g && GardenLayout.Put(g,new(0,9),-1,28)==g,"No overflow");
        Check(GardenLayout.Put(g,first,-1,20)==g,"No mixed replacement");
        var replaced=GardenLayout.Put(g,new(8,0),-1,1);
        Check(replaced.Available(first)==3 && replaced.Available(new(8,0))==0,"Return old decoration");
        replaced=GardenLayout.Put(replaced,new(0,9),-1,20);
        Check(replaced.Available(new(0,1))==1,"Return flower");
        Check(GardenLayout.Remove(replaced,20).Available(new(0,9))==1,"Back to book");
        Check(GardenLayout.Put(g,first,1,17).Places.Any(x=>x.Spot==17),"Move while full");
    }
}
