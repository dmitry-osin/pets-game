using System;
using System.Collections.Generic;

namespace Pets.Rules;

public enum FoodAction { Travel, Basket, Loose, PickPot, PickTree, Plant, Dock, Fill, WaterPot, WaterTree }

public readonly record struct HelpStep(FoodAction Action, RoutePoint At, FruitKind Kind,
    int Index=0, int Slot=0, Guid Id=default);

// Build a read-only route on demand. One click can only travel or point, never harvest or water.
public static class FoodPath
{
    public static HelpStep[] Find(WorldSnapshot state)
    {
        if (state.Route.InTransit) return [];
        var here = state.Route.Origin;
        HelpStep[] best = [];
        int cost = int.MaxValue;
        void Consider(HelpStep goal,int waters=0,bool plant=false)
        {
            int distance = Math.Abs((int)here.Place-(int)goal.At.Place);
            int steps = waters+(plant ? 2 : 0);
            bool visit = here!=goal.At;
            bool spring = waters>0 && state.Can.Site!=GardenSite.Outside &&
                (state.Can.Portions<waters || state.Can.Site==GardenSite.Spring && !here.Spring);
            bool fill = spring && state.Can.Portions<waters;
            // Prefer a ripe crop to any unfinished crop. Break action ties by ring distance.
            int rank = (steps>0 ? 1000 : 0) + 10*(steps+(visit ? 1 : 0) +
                (spring && !here.Spring ? 2 : 0) + (fill ? state.Can.Docked ? 1 : 2 : 0)) +
                Math.Min(distance,6-distance);
            if (rank>=cost) return;
            cost = rank;
            var path = new List<HelpStep>();
            if (visit && !(here.Spring && spring)) path.Add(goal with {Action=FoodAction.Travel});
            if (plant) path.Add(goal with {Action=FoodAction.Plant});
            if (spring)
            {
                var bank = here.Spring ? here : new RoutePoint(goal.At.Place,true);
                if (!here.Spring) path.Add(goal with {Action=FoodAction.Travel,At=bank});
                if (fill)
                {
                    if (!state.Can.Docked) path.Add(goal with {Action=FoodAction.Dock,At=bank});
                    path.Add(goal with {Action=FoodAction.Fill,At=bank});
                }
                path.Add(goal with {Action=FoodAction.Travel});
            }
            var action = goal.Action==FoodAction.PickTree ? FoodAction.WaterTree : FoodAction.WaterPot;
            for (int i=0;i<waters;i++) path.Add(goal with {Action=action});
            path.Add(goal);
            best = path.ToArray();
        }

        for (int i=0;i<state.Basket.Counts.Length;i++)
        {
            if (state.Basket.Counts[i]=="0") continue;
            foreach (var place in new[] {here.Place,Location.Kitchen,Location.Pots,Location.Orchard})
                if (PileView.AvailableAt(place,state.Route.Visited(new(Location.Kitchen))) || place==Location.Kitchen)
                    Consider(new(FoodAction.Basket,new(place),(FruitKind)i));
            break;
        }
        foreach (var fruit in state.Basket.Outside)
            if (fruit.Use==FruitUse.Free)
                Consider(new(FoodAction.Loose,new(fruit.Place),fruit.Kind,Id:fruit.Id));
        if (best.Length>0) return best;

        for (int i=0; i<4; i++)
        {
            var pot = state.Garden.At(i);
            if (pot.Kind is not FruitKind kind)
            {
                Consider(new(FoodAction.PickPot,new(Location.Pots),FruitKind.Strawberry,i),2,true);
                continue;
            }
            for (int j=0;j<pot.Slots.Length;j++)
            {
                int waters = pot.Slots[j] switch
                {
                    GrowthStage.Ripe => 0,
                    GrowthStage.Flower => 1,
                    GrowthStage.Sprout when FruitCatalog.Get(kind).Plant==FruitPlant.Pot => 3,
                    _ => 2
                };
                Consider(new(FoodAction.PickPot,new(Location.Pots),kind,i,j),waters);
            }
        }
        for (int i=0;i<2;i++)
        {
            var timers = i==0 ? state.Orchard.Apples : state.Orchard.Pears;
            var kind = i==0 ? FruitKind.Apple : FruitKind.Pear;
            for (int j=0;j<timers.Length;j++)
                Consider(new(FoodAction.PickTree,new(Location.Orchard),kind,i,j),(int)Math.Ceiling(timers[j]/30));
        }
        return best;
    }
}
