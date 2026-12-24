using Godot;
using Pets.Rules;

namespace Pets;

// All controls share the same logical coordinates for drawing and hit testing.
public partial class NameFlowers : Control
{
    internal enum Action { None, Daisy, Tulip, Bell, Confirm, Later, Card, Skip, Resume, Accept }
    private static readonly Color Ink = new("76472b"), Cream = new("fff6d7"), Green = new("68bf42");
    private static readonly Color[] ColorsByName = [new("fffaf0"),new("ff7881"),new("9b90ff")];
    private readonly StyleBoxFlat _panel = new() { BgColor=Cream, BorderColor=new("bc713b") };
    private Texture2D _hand = null!;
    private float Unit => Mathf.Min(Size.X/1100,Size.Y/740);
    internal float Age, Hint, Bounce, Spark, Hearts, SkipAlpha;
    internal Texture2D? Preview;
    internal bool Confirming, Card, Morning, Butterfly;
    internal Vector2 Egg, Pet, Arrow;
    internal PetName Candidate;
    internal LifeState? Life;
    internal int Matches;
    internal Color Accent;

    public override void _Ready()
    {
        _panel.SetCornerRadiusAll(30);
        _panel.SetBorderWidthAll(5);
        _hand = new AtlasTexture { Atlas=GD.Load<Texture2D>("res://ui/hand.svg"),
            Region=HandView.Tile(HandView.Shape.Stroke) };
    }

    internal Vector2 Center(Action action) => action switch
    {
        Action.Daisy or Action.Tulip or Action.Bell =>
            new(Size.X*.5f+((int)action-2)*191*Unit,Size.Y-144*Unit),
        Action.Confirm => new(Size.X-112*Unit,Size.Y-112*Unit),
        Action.Later => new(108*Unit,Size.Y-112*Unit),
        Action.Card => new(Size.X*.5f,63*Unit),
        Action.Skip => new(Size.X-91*Unit,Size.Y-88*Unit),
        Action.Accept => Size/2+new Vector2(151,0)*Unit,
        Action.Resume => Size/2-new Vector2(151,0)*Unit,
        _ => Vector2.Zero
    };

    internal Action Hit(Vector2 at)
    {
        bool Near(Action a,float r) => at.DistanceTo(Center(a)) < r*Unit;
        if (Confirming) return Near(Action.Accept,120) ? Action.Accept : Action.Resume;
        if (Life?.Phase==LifePhase.Intro && SkipAlpha>.2f && Near(Action.Skip,62)) return Action.Skip;
        if (Life?.Phase==LifePhase.Naming)
        {
            for (int i=1;i<=3;i++) if (Near((Action)i,89)) return (Action)i;
            if (Near(Action.Later,62)) return Action.Later;
            if (Candidate!=PetName.None && Near(Action.Confirm,72)) return Action.Confirm;
        }
        if (Card)
        {
            var p = (at-Center(Action.Card)).Abs()/Unit;
            if (p.X<130 && p.Y<42) return Action.Card;
        }
        return Action.None;
    }

    private void Disc(Vector2 p,float r,Color fill)
    {
        DrawCircle(p+new Vector2(0,7),r+4,Ink,true,-1,true);
        DrawCircle(p,r+4,new Color("d38a46"),true,-1,true);
        DrawCircle(p,r,Cream,true,-1,true);
        DrawCircle(p,r-6,fill,true,-1,true);
    }

    private void Text(string value,Vector2 center,int size,float width)
    {
        var font = ThemeDB.FallbackFont;
        var origin = center + new Vector2(-width*.5f,size*.34f);
        DrawStringOutline(font,origin,value,HorizontalAlignment.Center,width,size,2,Ink);
        DrawString(font,origin,value,HorizontalAlignment.Center,width,size,Ink);
    }

    private void Chevrons(Vector2 center,float size,Color color,int count)
    {
        for (int i=0;i<count;i++)
        {
            var p = center + Vector2.Right*((i-(count-1)*.5f)*size*.87f);
            DrawColoredPolygon([p+new Vector2(-.35f,-.58f)*size,p+new Vector2(.48f,0)*size,
                p+new Vector2(-.35f,.58f)*size],color);
        }
    }

    private void Flower(int index)
    {
        var center = Center((Action)index)/Unit;
        bool picked = (int)Candidate==index;
        float sway = .04f*Mathf.Sin(2*Age+index) + (picked ? Bounce*.26f*Mathf.Sin(16*Age) : 0);
        Disc(center,picked ? 87 : 76,picked ? new("ffe071") : new("e1f3a5"));
        // Keep the pivot in physical viewport coordinates.
        DrawSetTransform(center*Unit,sway,Vector2.One*Unit);
        DrawLine(new(0,52),new(0,-15),new("518c39"),8,true);
        for (int side=-1;side<=1;side+=2)
        {
            DrawSetTransform((center+new Vector2(side*16,33))*Unit,-side*.54f,new Vector2(1.7f,.78f)*Unit);
            DrawCircle(Vector2.Zero,12,new("60b93d"),true,-1,true);
        }
        var flower = center*Unit + Vector2.Up.Rotated(sway)*18*Unit;
        var color = ColorsByName[index-1];
        if (index==1)
        {
            for (int i=0;i<9;i++)
            {
                float a = Mathf.Tau*i/9+sway;
                DrawSetTransform(flower+Vector2.Up.Rotated(a)*26*Unit,a,new Vector2(.66f,1.12f)*Unit);
                DrawCircle(Vector2.Zero,19,color,true,-1,true);
            }
            DrawSetTransform(flower,0,Vector2.One*Unit);
            DrawCircle(Vector2.Zero,19,new("f5ac1d"),true,-1,true);
            DrawCircle(new(-5,-6),6,new("ffe383"));
        }
        else
        {
            DrawSetTransform(flower,sway,Vector2.One*Unit);
            if (index==2)
            {
                DrawColoredPolygon([new(-41,-36),new(-15,-19),new(0,-43),new(16,-19),new(40,-36),
                    new(36,8),new(19,30),new(-16,30),new(-35,10)],new("d94963"));
                DrawCircle(new(0,2),31,color,true,-1,true);
                DrawLine(new(-20,-8),new(-16,7),new("ffb9aa"),6,true);
            }
            else
            {
                DrawCircle(new(0,30),10,new("ffc246"));
                DrawCircle(new(0,-9),30,color,true,-1,true);
                DrawColoredPolygon([new(-30,-9),new(30,-9),new(33,8),new(45,25),new(21,22),
                    new(0,31),new(-21,22),new(-45,25),new(-33,8)],color);
                DrawLine(new(-15,-21),new(-20,-4),new("dcd3ff"),7,true);
            }
        }
        DrawSetTransform(Vector2.Zero,0,Vector2.One*Unit);
    }

    public override void _Draw()
    {
        if (Life==null || Unit<=0) return;
        var size = Size/Unit;
        DrawSetTransform(Vector2.Zero,0,Vector2.One*Unit);
        if (Life.Phase==LifePhase.Intro && Confirming)
        {
            DrawRect(new Rect2(Vector2.Zero,size),new Color("32233788"));
            var c = size/2;
            DrawStyleBox(_panel,new Rect2(c-new Vector2(313,157),new Vector2(626,314)));
            for (int side=-1;side<=1;side+=2)
            {
                var p=c+Vector2.Right*(151*side);
                Disc(p,120,new("bce39c"));
                if (side<0 && Preview != null)
                {
                    var rect = new Rect2(p-new Vector2(90,73),new Vector2(180,112));
                    DrawRect(rect.Grow(4),Ink);
                    DrawTextureRect(Preview,rect,false);
                }
                else
                {
                    DrawSetTransform((p-Vector2.Down*18)*Unit,0,new Vector2(1,1.25f)*Unit);
                    DrawCircle(Vector2.Zero,48,Cream,true,-1,true);
                    DrawCircle(new(-16,-11),12,Accent);
                    DrawCircle(new(20,12),10,Accent);
                    DrawSetTransform(Vector2.Zero,0,Vector2.One*Unit);
                }
                var play = p+Vector2.Down*68;
                Disc(play,41,side<0 ? Green : new("ffb333"));
                Chevrons(play,33,Colors.White,side<0 ? 1 : 2);
            }
        }
        else if (Life.Phase==LifePhase.Intro && SkipAlpha>0)
        {
            var p = Center(Action.Skip)/Unit;
            DrawSetTransform(p*Unit,0,Vector2.One*Unit*SkipAlpha);
            p = Vector2.Zero;
            Disc(p,54,new("ffb333"));
            Chevrons(p,37,Colors.White,2);
        }
        if (Life.Phase is LifePhase.Nest or LifePhase.Hatching)
        {
            for (int i=0;i<16;i++)
            {
                float angle = i*2.4f+Age*.34f;
                float r = 104+54*Mathf.Sin(i*23+Age*1.7f)+90*Spark;
                var point = Egg/Unit+new Vector2(Mathf.Sin(angle)*1.5f,Mathf.Cos(angle))*r;
                float h = (1.2f+Mathf.Sin(i+Age*4))*(2+Spark*4);
                DrawLine(point-Vector2.Right*h,point+Vector2.Right*h,new("fff7a4"),2,true);
                DrawLine(point-Vector2.Up*h,point+Vector2.Up*h,new("fff7a4"),2,true);
            }
            if (Life.Phase==LifePhase.Nest && Hint>0)
            {
                var p=Egg/Unit+new Vector2(64*Mathf.Sin(Age*2.4f)-23,-19);
                DrawTextureRect(_hand,new Rect2(p,new Vector2(110,110)),false,new Color(1,1,1,Hint));
            }
        }
        if (Life.Phase==LifePhase.Naming)
        {
            var c = new Vector2(size.X/2,80);
            DrawStyleBox(_panel,new Rect2(c-new Vector2(201,48),new Vector2(402,96)));
            Text(Butterfly && Candidate==PetName.None ? "Бабочка" : PetNames.Caption(Candidate==PetName.None ? Life.Name : Candidate),c,49,385);
            for (int i=1;i<=3;i++)
            {
                Flower(i);
                if (Spark<=0) continue;
                for (int j=0;j<7;j++)
                {
                    var p0 = Center((Action)i)/Unit+Vector2.Up.Rotated(j*Mathf.Tau/7+Age)*(120-40*Spark);
                    DrawCircle(p0,5*Spark,new("fff7a4"),true,-1,true);
                }
            }
            var p = Center(Action.Later)/Unit;
            Disc(p,52,new("65bde3"));
            DrawPolyline([p+new Vector2(10,-21),p+new Vector2(-15,0),p+new Vector2(10,21)],Colors.White,10,true);
            if (Candidate!=PetName.None)
            {
                p=Center(Action.Confirm)/Unit;
                Disc(p,65,Green);
                DrawPolyline([p+new Vector2(-30,0),p+new Vector2(-7,22),p+new Vector2(32,-23)],Colors.White,13,true);
            }
        }
        if (Card)
        {
            var p=Center(Action.Card)/Unit;
            DrawStyleBox(_panel,new Rect2(p-new Vector2(129,38),new Vector2(258,76)));
            for (int i=0;i<6;i++) DrawCircle(p+new Vector2(-93,0)+Vector2.Up.Rotated(i*Mathf.Tau/6)*13,9,Colors.White);
            DrawCircle(p+new Vector2(-93,0),10,new("ffb935"));
            Text(PetNames.Caption(Life.Name),p+Vector2.Right*22,28,192);
        }
        if (Morning)
        {
            var p=Arrow/Unit;
            float pulse = 3*Mathf.Sin(Age*4);
            DrawCircle(p,40+pulse,new Color("fffbb833"),false,11,true);
            DrawCircle(p,44+pulse,new Color("ffed85"),false,3,true);
        }
        if (Hearts>0)
        {
            for (int i=0;i<(Matches==2 ? 7 : 4);i++)
            {
                var p=Pet/Unit+new Vector2(105*Mathf.Sin(i*2.4f),-78-(1-Hearts)*104+i*7);
                var color=ColorsByName[(i+1)%3];
                color.A=Mathf.Min(1,Hearts*4);
                DrawCircle(p+new Vector2(-6,0),8,color);
                DrawCircle(p+new Vector2(6,0),8,color);
                DrawColoredPolygon([p+new Vector2(-13,3),p+new Vector2(13,3),p+new Vector2(0,18)],color);
            }
        }
    }
}
