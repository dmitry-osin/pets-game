using System;

namespace Pets.Rules;

public readonly record struct InvitationHistory(WishKind? Last, WishKind? Previous, int Refusals, double After)
{
    internal bool Valid(double now) => Refusals is >=0 and <=3 && After>=0 && After<=now+300 &&
        (Last==null || Invitation.IsActivity(Last.Value)) &&
        (Previous==null || Invitation.IsActivity(Previous.Value));

    public InvitationHistory Played(WishKind? activity,double now) =>
        new(activity ?? Last,activity==null || activity==Last ? Previous : Last,0,now+90);

    public InvitationHistory Ignored(WishKind activity,double now) =>
        new(activity,Last,Math.Min(3,Refusals+1),now+Math.Min(300,180+60*Refusals));
}

public readonly record struct InvitationContext(RouteSnapshot Route,double Now,double Idle,EnergyBand Energy,
    bool BallFree,bool Ripe,InvitationHistory History=default,bool Busy=false);

public static class Invitation
{
    public static bool IsActivity(WishKind kind) => kind is >= WishKind.Ball and <= WishKind.Garden;

    public static WishKind? Choose(InvitationContext context) => context.Idle<50 ? null : Interest(context);

    public static WishKind? Interest(InvitationContext c)
    {
        if (c.Busy || c.Idle<25 || c.Now<c.History.After || c.History.Refusals>=3 || c.Route.InTransit) return null;
        var here = c.Route.Origin;
        bool calm = c.Energy>=EnergyBand.Tired;
        bool evening = WorldClock.PhaseAt(c.Now)==DayPhase.Evening;
        WishKind? best = null;
        int score = int.MinValue;
        void Offer(WishKind kind,int local,int away)
        {
            if (kind==c.History.Last) return;
            var at = Destination(kind,here);
            int value = at==here ? local : away + (c.Route.Visited(at) ? 0 : 12);
            if (kind==c.History.Previous) value -= 36;
            if (value<=score) return;
            best = kind;
            score = value;
        }
        if (evening) Offer(WishKind.Fireflies,140,calm ? 45 : 125);
        if (!calm && c.BallFree) Offer(WishKind.Ball,120,54);
        if (!calm && c.Ripe) Offer(WishKind.Harvest,114,64);
        Offer(WishKind.Garden,calm ? 65 : 104,46);
        Offer(WishKind.Draw,115,calm ? 80 : 60);
        Offer(WishKind.Pond,110,calm ? 78 : 58);
        Offer(WishKind.Splash,110,36);
        Offer(WishKind.Flowers,calm ? 104 : 94,48);
        Offer(WishKind.Belly,here.Place==Location.Bedroom ? 110 : calm ? 63 : 97,0);
        return best;
    }

    public static RoutePoint Destination(WishKind kind,RoutePoint here) => kind switch
    {
        WishKind.Draw => new(Location.Studio),
        WishKind.Splash => new(Location.Kitchen),
        WishKind.Pond => new(here.Place==Location.Orchard ? Location.Orchard : Location.Pots,true),
        WishKind.Garden => new(Location.Pots),
        WishKind.Harvest => new(Location.Orchard),
        WishKind.Ball or WishKind.Flowers or WishKind.Fireflies => new(Location.Meadow),
        _ => here
    };
}
