using Pets.Rules;
using static Pets.Checks.GenerationTests;

namespace Pets.Checks;

internal static class GrowthTests
{
    internal static void Body()
    {
        for (int day=1;day<=15;day++)
        {
            var g = Growth.At(day);
            int expected = day<3 ? 1 : day<6 ? 2 : day<9 ? 3 : 4;
            Check(g.Stage==expected && (int)g.Tree==expected-1 && g.Magic==(day is 3 or 6 or 9),"Stage "+day);
            Check(day>2 || g.Body.Pattern==0,"Early embroidery");
            Check(day>=10 ? g.Body==Growth.At(10).Body : g.Body.Size<Growth.At(day+1).Body.Size,"Sized "+day);
        }
        Check(Growth.At(7).Body==new BodyForm(1,1,1,1,1,0),"Exact original");
        Check(Growth.At(int.MaxValue)==Growth.At(10),"Size limit only");
    }

    internal static void Bud()
    {
        var id = Guid.NewGuid();
        foreach (long n in new long[]{1,2,8,9,1000})
        {
            var story = new StoryId(id,n);
            MemorySlot Slot(int day,bool flew=false) => MemorySlot.For(story,day,LeafColor.Autumn,flew);
            Check(Slot(1).Bloom==(n==1 ? MemoryBloom.None : MemoryBloom.Bud),"First tree or bud");
            Check(n==1 || Growth.At(1,n).Tree==WonderStage.Branches && Slot(10).Bloom==MemoryBloom.Open,"Adult tree");
            Check(Slot(15)==Slot(10) && Slot(15,true)==Slot(10,true) && Slot(15,true).Bloom==MemoryBloom.Permanent &&
                Slot(15).Branch*8+Slot(15).Index==n-1,"Stable slot");
        }
    }

    internal static void Ready()
    {
        foreach (var day in new[] {9,10,15})
        foreach (var first in new[] {ServingKind.Bite,ServingKind.Sip})
        {
            var care = new CareDay(123);
            var ready = new ChangeReadiness();
            Check(care.Record(new(123,1,first)) && !ready.AfterCare(day,care).Ready,"Single mark");
            Check(!care.Record(new(999,2,first)) && !care.Record(first,1),"Wrong session or replay");
            care.Record(first==ServingKind.Bite ? ServingKind.Sip : ServingKind.Bite,2);
            ready = ready.AfterCare(day,care);
            Check(ready.Pending==(day>=10) && !ready.Show().Pending && ready.Show().Invited==(day>=10),"Once");
            var morning = new CareDay(123);
            Check(!morning.ReadyForBed && ready.AfterCare(day+1,morning)==ready,"Persistent");
        }
    }

    internal static void Age()
    {
        var egg = Birth.Create(Guid.NewGuid(), LeafColor.Spring, FruitKind.Apple, BallId.Original,
            FavoriteActivity.Drawing, AudioLevels.Defaults);
        var state = Birth.FinishNaming(Birth.Hatch(Birth.Stroke(Birth.Stroke(Birth.Stroke(Birth.EndIntro(egg)))),
            new string('A',64)),null);
        for (int day=1;day<=15;day++)
        {
            Check(state.Pet.Day==day && state.DaysLived==day-1 && state.IsValid(),"Day "+day);
            if (day==10)
            {
                var ready = state with { Ate=true,Drank=true };
                Check(!ready.IsValid(),"Both marks must include durable readiness");
            }
            var bed = new Bedtime();
            bed.Enter();
            bed.Evening();
            bed.Cover(true,true);
            state = state with { Life = state.Life! with
                { Readiness = state.Life!.Readiness.AfterCare(day,new CareDay(1,true,true)) } };
            var bedroom = new RoutePoint(Location.Bedroom);
            var visits = state.Route.Visits | (1 << (int)Location.Bedroom);
            state = state with { Route=new(bedroom,bedroom,false,visits,[]), Bed=bed.State,
                ActiveSeconds=610, Ate=true, Drank=true };
            Check(state.IsValid(),"Evening "+day);
            var dawn = Night.Complete(Night.Complete(state));
            Check(WorldCodec.Decode(WorldCodec.Encode(dawn),true).State==dawn,"Before growth "+day);
            var waking = Night.Complete(dawn);
            Check(waking.DaysLived==day && waking.Pet.Day==day+1 && waking.Bed.Stage==NightStage.Waking,"Dawn");
            Check(WorldCodec.Decode(WorldCodec.Encode(waking),true).State==waking,"Resume "+day);
            if (day is 9 or 10)
            {
                var old = System.Text.Json.Nodes.JsonNode.Parse(WorldCodec.Encode(waking))!;
                Check(old["Life"]!.AsObject().Remove("Readiness"),"Remove new field");
                byte[] raw = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(old);
                Check(WorldCodec.Decode(raw,true).State==waking,"Recover old v23 "+day);
                Check(WorldCodec.Decode(raw).State==null,"Still opt-in");
            }
            state = Night.Complete(waking);
            Check(state.Life!.Readiness.Ready==(day>=10),"Carry readiness "+day);
            Check(!state.Ate && !state.Drank && state.DaysLived==day && Night.Complete(state)==state,"One reset");
        }
    }
}
