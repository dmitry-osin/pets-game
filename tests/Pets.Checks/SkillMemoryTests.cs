using Pets.Rules;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class SkillMemoryTests
{
    private static void Check(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void ThreeSuccess()
    {
        var skills = new SkillMemory();
        const HelpAction feed = HelpAction.Feed;
        var id = Guid.NewGuid();
        for (int bite=0;bite<4;bite++)
            Check(skills.Complete(feed,InputMethod.Click,id,true)==new Mastery(1,false),"one meal");
        skills.Complete(feed,InputMethod.Click,Guid.NewGuid(),true);
        var clicks = skills.Complete(feed,InputMethod.Click,Guid.NewGuid(),false);
        Check(clicks.Mastered() && !skills.State.FeedDrag.Mastered(),"only clicks");
        for (int i=0;i<4;i++) skills.Complete(feed,InputMethod.Drag,Guid.NewGuid(),true);
        Check(!skills.State.FeedDrag.Mastered() && skills.State.DrinkDrag==default,"needs independent success");
        var hints = new HintState();
        hints.Memory.Restore(skills.State);
        for (int i=0;i<8;i++)
        {
            hints.Advance(Activity.Idle,0);
            Check(hints.Advance(Activity.Apple,2.7)==HintStage.Sparkles,"mastered clicks stay quiet");
        }
        var before = skills.State;
        skills.Miss(feed,InputMethod.Click,1);
        skills.Miss(feed,InputMethod.Drag,2);
        skills.Miss(feed,InputMethod.Click,3);
        Check(skills.Help(7)==HintStage.None,"different attempts");
        skills.Miss(feed,InputMethod.Click,4);
        skills.Miss(feed,InputMethod.Click,5);
        Check(skills.Help(5)==HintStage.Highlight && skills.Help(6.6)==HintStage.Sparkles &&
              skills.Help(8)==HintStage.Demo && skills.State==before,"offer help after a pause");
        skills.Complete(feed,InputMethod.Click,Guid.NewGuid(),true);
        Check(skills.Help(8)==HintStage.None && skills.State==before,"success clears help");
        for (int i=0;i<3;i++) skills.Miss(feed,InputMethod.Drag,10+i);
        skills.Cancel();
        Check(skills.Help(16)==HintStage.None,"cancel");
    }

    public static void SavedSkills()
    {
        var memory = new SkillMemory();
        memory.Complete(HelpAction.Drink,InputMethod.Drag,Guid.NewGuid(),false);
        var state = WorldSnapshot.New(Guid.NewGuid()) with { Skills=memory.State,
            Invitations=new(WishKind.Draw,null,1,180) };
        Check(WorldCodec.Decode(WorldCodec.Encode(state)).State==state,"retain skills");
        var next = Night.Complete(state with { Bed=state.Bed with { Stage=NightStage.Dawn } });
        Check(next.DaysLived==1 && next.Skills==state.Skills,"next morning");
        var data = JsonNode.Parse(WorldCodec.Encode(state))!.AsObject();
        data["Skills"]!["DrinkDrag"]!["Count"]=4;
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(data)).Status==ReadStatus.Invalid,"invalid count");
        data.Remove("Skills");
        data["Version"]=21;
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(data)).State==state with {Skills=default},"v21 keeps invitation history");
    }
}
