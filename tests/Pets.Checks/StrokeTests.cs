using Pets.Rules;

namespace Pets.Checks;

internal static class StrokeTests
{
    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public static void DotAndClip()
    {
        var brush = new PaintTool();
        Check(brush.Ink == Ink.Red && brush.Size == 1, "Start with the middle red brush.");
        var click = new Stroke(brush);
        click.Add(.25f, .5f);
        click.Add(.25f, .5f);
        var dot = click.End();
        Check(dot.Points is [{ U: .25f, V: .5f, Start: true }], "One press and release makes one dot.");
        var p = dot.Points[0];
        Check(p.U * 1800 == 450 && p.V * 1000 == 500 &&
              p.U * 900 == 225 && p.V * 500 == 250, "Resize retains relative position.");

        var stroke = new Stroke(new(Ink.Sponge, 2));
        stroke.Add(.1f, .2f);
        stroke.Add(.8f, .2f);
        stroke.Add(1.2f, .2f);
        stroke.Add(-.5f, .7f);
        stroke.Add(.5f, .7f);
        var action = stroke.End();
        Check(action.Tool.Ink == Ink.Sponge && action.Tool.Size == 2, "One continuous sponge action.");
        Check(action.Points.Length == 5 && action.Points.Count(x => x.Start) == 2,
            "The path leaves and re-enters without crossing the paper.");
        Check(action.Points[2] == new StrokePoint(1, .2f, false) &&
              action.Points[3] == new StrokePoint(0, .7f, true), "Clip each run at its own edge.");
        var edge = new Stroke(brush);
        edge.Add(.5f, .5f);
        edge.Add(.75f, -.5f);
        edge.Add(float.NaN, 0);
        edge.Add(.8f, .9f);
        Check(edge.End().Points is [_, { U: .625f, V: 0 }, { Start: true }], "Clip diagonals and break on invalid input.");
    }
}
