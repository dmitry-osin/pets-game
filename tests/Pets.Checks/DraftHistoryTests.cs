using Pets.Rules;
using System.Text.Json.Nodes;

namespace Pets.Checks;

internal static class DraftHistoryTests
{
    static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    internal static StrokeData Dot(int i, Ink ink = Ink.Blue) =>
        new(new(ink, 0), [new((i * 22 + 15) / 1440f, .5f, true)]);

    public static void Fifty()
    {
        var h = new DraftHistory();
        for (int i = 0; i < 51; i++) h.Push(Dot(i));
        for (int i = 0; i < 50; i++) Check(h.Undo(), "every retained mark undoes");
        Check(!h.Undo() && h.InkAt(15,400)==Ink.Blue && h.InkAt(37,400)==Ink.Sponge, "only foundation");
        var saved = h.Capture();
        h = new DraftHistory(saved);
        for (int i = 0; i < 50; i++) Check(h.Redo(), "redo after reload");
        Check(!h.Redo() && h.InkAt(1115,400)==Ink.Blue, "last restored");
        h.Undo();
        h.Push(Dot(0,Ink.Sponge));
        Check(!h.Redo() && h.InkAt(15,400)==Ink.Sponge, "branch replaces redo");
        Check(h.Undo() && h.InkAt(15,400)==Ink.Blue && h.InkAt(1115,400)==Ink.Sponge, "erase over base");
        h.ClearConfirmed();
        Check(!h.Undo() && !h.Redo() && h.InkAt(15,400)==Ink.Sponge, "clear starts new history");
        Check(new DraftHistory(saved).InkAt(15,400)==Ink.Blue, "old snapshot unchanged");

        var prefix = new DraftHistory();
        var point = Dot(0);
        prefix.Mark(point.Tool, point.Points[0], point.Points[0]);
        var atPause = prefix.Capture();
        prefix.Push(point);
        Check(ReferenceEquals(prefix.Capture(),atPause), "ending a saved prefix cannot duplicate unchanged paint");
        prefix.Mark(point.Tool, point.Points[0], point.Points[0]);
        var mid = prefix.Capture();
        prefix.Mark(point.Tool, point.Points[0], Dot(4).Points[0] with {Start=false});
        prefix.Push(point);
        Check(new DraftHistory(mid).InkAt(103,400)==Ink.Sponge && prefix.InkAt(103,400)==Ink.Blue &&
            prefix.Cursor==2 && prefix.Capture().Id!=mid.Id, "continue after periodic save without splitting a gesture");

        var world = WorldSnapshot.New(Guid.NewGuid());
        var old = JsonNode.Parse(WorldCodec.Encode(world))!.AsObject();
        old["Version"] = 15;
        old.Remove("Draft");
        Check(WorldCodec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(old)).State==world,"v15 migration");
    }
}
