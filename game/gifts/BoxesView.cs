using Godot;
using Pets.Rules;

namespace Pets;

internal static class BoxesView
{
    private static readonly Color Ink=new("754038"),Cream=new("fff6d8"),Honey=new("ffd95a");
    private static readonly Color[] Tints=[new("ef6373"),new("49ade3"),new("7fbd41")];

    internal static void Box(Control c,Vector2 p,float u,int n,BoxLayout plan)
    {
        Color tint=Tints[n];
        float w=95+n*6,h=82+(n==1 ? 14 : 0);
        Vector2 A(float x,float y)=>p+new Vector2(x,y)*u;
        void Panel(float x,float y,float width,float height,Color color,float radius=11)
        {
            var r=new Rect2(A(x,y),new Vector2(width,height)*u);
            c.DrawStyleBox(new StyleBoxFlat { BgColor=color, CornerRadiusTopLeft=(int)(u*radius),
                CornerRadiusTopRight=(int)(u*radius),CornerRadiusBottomLeft=(int)(u*radius),
                CornerRadiusBottomRight=(int)(u*radius) },r);
        }
        Panel(-w,h-24,2*w,42,new("40203c55"),19);
        if(plan.Direct)
        {
            Panel(-w,-h,2*w,2*h,new("e2ffff27"));
            Panel(-w,-h,10,2*h,new("fffbd9ac"));
            Panel(w-10,-h,10,2*h,new("fffbd9ac"));
            c.DrawLine(A(-w+23,-h+38),A(-w+43,-h+17),Colors.White,6*u,true);
            Panel(-w-3,h-14,2*w+6,21,tint);
        }
        else
        {
            Panel(-w,-h,2*w,2*h+6,Ink);
            Panel(-w,-h,2*w,2*h,tint.Darkened(.22f));
            Panel(-w+4,-h,2*w-8,2*h-11,tint);
            Panel(-18,-h,36,2*h,Honey);
        }
        float top=-h-13;
        for(int i=-1;i<=1;i+=2)
        {
            c.DrawArc(A(i*26,top-20),23*u,0,Mathf.Tau,32,Ink,10*u,true);
            c.DrawArc(A(i*26,top-20),23*u,0,Mathf.Tau,32,Honey,10*u,true);
        }
        Panel(-w-8,top,2*w+16,31,Ink);
        Panel(-w-8,top-4,2*w+16,30,tint.Lightened(.19f));
        Panel(-21,top-4,42,30,Honey);
        c.DrawCircle(A(0,top-5),16*u,new Color("ffa332"),true,-1,true);
        if(!plan.Direct) Icon(c,A(0,12),59*u,10+plan.At(n));
    }

    internal static void Icon(Control c,Vector2 p,float r,int id)
    {
        Vector2 A(float x,float y)=>p+new Vector2(x,y)*r;
        void Dot(float x,float y,float radius,Color tint)=>c.DrawCircle(A(x,y),r*radius,tint,true,-1,true);
        void Line(float x,float y,float x2,float y2,float width,Color tint)=>c.DrawLine(A(x,y),A(x2,y2),tint,r*width,true);
        void Flower(float x,float y,float scale,Color shade)
        {
            for(int j=0;j<5;j++) Dot(x+Mathf.Sin(j*1.257f)*scale,y+Mathf.Cos(j*1.257f)*scale,.78f*scale,shade);
            Dot(x,y,.76f*scale,Honey);
        }
        Dot(0,.06f,1,Ink); Dot(0,0,1,Honey); Dot(0,0,.91f,Cream);
        Color red=new("dc4044"),leaf=new("499a48"),blue=new("327dbf");
        switch(id)
        {
            case 10:
                Line(-.6f,.13f,.61f,.13f,.48f,red);
                Line(-.34f,-.5f,-.34f,0,.46f,blue);
                Line(-.66f,-.5f,0,-.5f,.14f,Ink);
                Line(.37f,-.4f,.37f,0,.2f,Ink);
                for(int i=-1;i<=1;i+=2) { Dot(i*.37f,.37f,.215f,Ink); Dot(i*.37f,.37f,.1f,Honey); }
                break;
            case 11:
                Line(0,-.21f,0,.55f,.98f,new("e59c44"));
                c.DrawColoredPolygon([A(-.76f,-.07f),A(0,-.7f),A(.76f,-.07f)],red);
                Line(0,.04f,0,.55f,.34f,Ink); Dot(.086f,.29f,.05f,Honey);
                break;
            case 12:
                Line(0,-.13f,0,.69f,.1f,leaf);
                Line(-.43f,.24f,0,.56f,.18f,leaf); Line(.43f,.24f,0,.56f,.18f,leaf);
                Dot(0,-.18f,.39f,red);
                for(int i=-1;i<=1;i++) Dot(i*.275f,-.43f,.169f,red);
                break;
            case 4:
                Line(0,-.53f,0,.54f,1.3f,new("f56a88")); Flower(0,0,.24f,Cream); break;
            case 5:
                Line(-.34f,.14f,.34f,-.14f,.8f,leaf);
                Dot(-.34f,.14f,.398f,leaf); Dot(.34f,-.14f,.398f,leaf); Line(-.72f,.28f,.68f,-.28f,.06f,Honey); break;
            case 6:
                Dot(0,0,.76f,new("544c93")); Dot(0,0,.57f,Honey); Dot(.23f,-.1f,.49f,new("544c93")); Dot(.3f,0,.1f,Cream); break;
            case 7:
                Dot(0,0,.53f,Honey); Line(-.45f,.52f,.45f,.52f,.22f,Ink);Line(-.56f,-.45f,.56f,-.45f,.24f,leaf);
                Dot(0,-.61f,.14f,Ink);Line(0,-.26f,0,.26f,.12f,Cream);break;
            case 8:
                Line(0,0,0,.63f,.41f,new("d29c71")); Dot(0,-.2f,.46f,red);
                for(int i=-1;i<=1;i++) { Dot(i*.37f,-.1f,.32f,red); Dot(i*.34f,-.23f,.09f,Cream); }
                break;
            case 9: Flower(0,0,.41f,new("cf6cda")); break;
            case 13:
                Line(0,-.45f,0,.55f,1.33f,new("ce7536"));Line(-.69f,-.11f,.69f,-.11f,.15f,Ink);
                Dot(0,-.11f,.19f,Honey);break;
            default:
                Dot(0,0,.68f,id switch { 0=>red,1=>blue,2=>leaf,_=>new("8152d6") });
                if(id==2) Flower(0,0,.25f,Cream);
                if(id==1) for(int j=0;j<3;j++) Line(-.54f,j*.23f-.23f,.54f,j*.23f-.23f,.23f,Tints[j]);
                if(id==3) for(int j=0;j<5;j++)
                    Line(0,0,Mathf.Sin(j*1.257f)*.49f,-Mathf.Cos(j*1.257f)*.49f,.194f,Honey);
                Dot(-.25f,-.33f,.13f,new("ffffff91")); break;
        }
    }
}
