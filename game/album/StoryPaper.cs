using Godot;
using Pets.Rules;
using Pets.Storage;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pets;

internal sealed class StoryPaper
{
    private static readonly Color Ink=new("694132"), Milk=new("fffae5"), Gold=new("ffdb83"), Pine=new("256958");
    private static readonly Color[] Fabric=[new("388a71"),new("b35468"),new("426691"),new("8563a2")];
    private static readonly string[] Titles=["Моё рождение","Мои любимые угощения","Мои игры","Мой огород",
        "Мои рисунки","Как я рос","Моё превращение","Моя новая жизнь"];
    private static readonly string[] Fruits=["Клубника","Голубика","Малина","Ежевика","Смородина","Крыжовник",
        "Мандарин","Лимон","Киви","Персик","Ананас","Банан","Яблоко","Груша"];
    private readonly Dictionary<Guid,Texture2D> _art=[];
    private readonly Dictionary<Guid,MemoryPlayer> _stills=[];
    private readonly Texture2D _heart=GD.Load<Texture2D>("res://album/heart.svg");
    private readonly Texture2D _book=GD.Load<Texture2D>("res://ui/album.svg");
    private readonly Texture2D _activities=GD.Load<Texture2D>("res://ui/activities.svg");
    private readonly StyleBoxFlat _box=new();
    private StoryBook _c=null!;
    private float U=>_c.U;
    private Vector2 At(float x,float y)=>_c.At(x,y);
    private Vector2 Point(int id)=>_c.Point(id);
    private Rect2 Rect(Vector2 p,float w,float h)=>new(p-new Vector2(w,h)*U/2,new Vector2(w,h)*U);
    private void Panel(Vector2 p,float w,float h,Color color,int r=20)
    {
        _box.BgColor=color;
        _box.SetCornerRadiusAll((int)(r*U));
        _c.DrawStyleBox(_box,Rect(p,w,h));
    }
    private void Text(Vector2 p,string label,int size,Color color,int width=470)
    {
        _c.DrawString(ThemeDB.FallbackFont,p+new Vector2(-width*.5f,size*.34f)*U,label,
            HorizontalAlignment.Center,width*U,Math.Max(9,(int)(size*U)),color);
    }

    internal void Clear()
    {
        foreach(var scene in _stills.Values) scene.Close();
        _stills.Clear();
        _art.Clear();
    }

    internal void SetPicture(ArtReadResult art,bool full)
    {
        if((full ? art.Image : art.Preview) is {} pixels) _art[art.Id]=PageView.Picture(pixels,full ? 1 : 5);
    }

    internal void Prepare(StoryBook book,MemoryFrame? frame)
    {
        if(frame==null || frame.Drawing!=Guid.Empty || _stills.ContainsKey(frame.Id)) return;
        _stills.Add(frame.Id,new MemoryPlayer(book,frame,false,true));
    }

    internal void Tab(StoryBook c)
    {
        _c=c;
        var p=Point(1);
        Panel(p+Vector2.Down*4*U,183,74,Ink,36);
        Panel(p,183,74,Milk,36);
        c.DrawTextureRect(_book,Rect(p+Vector2.Left*50*U,62,62),false);
        Text(p+Vector2.Right*29*U,"Книги",26,Pine,107);
    }

    internal void Begin(StoryBook c)
    {
        _c=c;
        c.DrawRect(new(Vector2.Zero,c.Size),new Color("163d3af7"));
        for(int i=0;i<36;i++)
        {
            var p=At(684*Mathf.Cos(i*2.39f),406*Mathf.Sin(i*2.39f));
            FinishDrawing.Star(c,p,(i%3+3)*U);
        }
    }

    private void Picture(MemoryFrame frame,Vector2 p,float w)
    {
        Panel(p,w+12,w*.5625f+12,Milk,9);
        if(frame.Drawing!=Guid.Empty)
        {
            if(_art.TryGetValue(frame.Drawing,out var drawing)) _c.DrawTextureRect(drawing,Rect(p,w,w/1.8f),false);
            else Text(p,"…",26,Ink);
        }
        else if(_stills.TryGetValue(frame.Id,out var scene))
            _c.DrawTextureRect(scene.Texture,Rect(p,w,w*.5625f),false);
        if(frame.Action is 56 or 57 or 50) BoxesView.Icon(_c,p+new Vector2(.42f,.21f)*w*U,.105f*w*U,frame.Detail);
    }

    internal void Covers(StoryBook c,StoryVolume?[] volumes,BookShelf shelf,bool busy)
    {
        Text(At(0,-306),"Наши истории",47,Milk);
        if(busy) Text(At(0,0),"…",44,Milk);
        for(int i=0;i<volumes.Length;i++)
        {
            var p=Point(10+i);
            if(volumes[i] is not {} v) { Text(p,"Книга недоступна",23,Milk,305); continue; }
            long owner=v.Story.Generation;
            var fabric=Fabric[(owner-1)%Fabric.Length];
            Panel(p+Vector2.Down*13*U,307,433,new("122e29"));
            Panel(p+Vector2.Down*7*U,302,430,Gold);
            Panel(p,310,428,fabric);
            c.DrawDashedLine(p+new Vector2(-126,-202)*U,p+new Vector2(-126,202)*U,Milk,2*U,7*U);
            var mid=p+Vector2.Right*11*U;
            Text(mid+Vector2.Up*145*U,v.Caption,32,Milk,260);
            if(v.Cover(shelf.For(owner).Cover) is {} f) Picture(f,mid-Vector2.Down*11*U,236);
            var seal=mid+Vector2.Down*134*U;
            c.DrawCircle(seal,42*U,Gold);
            Text(seal,owner.ToString(),22,Ink,81);
            if(v.Complete) FinishDrawing.Star(c,seal+Vector2.Left*80*U,18*U);
        }
    }

    private static string Label(MemoryFrame f)=>f.Action switch
    {
        0=>"Наша первая встреча",1=>"Из яйца",2=>"Моё имя",
        >=3 and <=5=>"Волшебное утро",>=6 and <=19=>Fruits[f.Action-6],
        20=>"Первый глоток",21=>"Ласка",22=>"Щекотка",23=>"Сладкий сон",26=>"Кисточка",
        27=>"Росток",28=>"Полив",29=>"Урожай",30=>"Яблоко",31=>"Груша",
        >=32 and <=35=>"Игра в мяч",37=>"Мой рисунок",38=>"Картина в домике",49=>"Встреча",50=>"Украшение",
        52=>"Волшебная веточка",53=>"Куколка",54=>"Новые крылья",55=>"Первый полёт",56=>"Мой подарок",
        _=>"Мой цветочек"
    };

    internal void Spread(StoryBook c,StoryVolume volume,int index,bool past,bool favorite)
    {
        var page=volume.Pages[index];
        var center=At(0,12);
        Panel(center+Vector2.Down*8*U,1090,597,new("11312c"));
        Panel(center,1090,597,new("ad673d"));
        Panel(center,1076,581,new("edc582"));
        foreach(int sign in new[]{-1,1})
            Panel(center+Vector2.Right*sign*264*U,525,562,new("fff2cc"));
        for(int i=-4;i<=4;i++) Panel(center+Vector2.Down*i*58*U,28,8,new("bd8456"),4);
        for(int i=0;i<8;i++)
        {
            if(!volume.Pages.Any(p=>(int)p.Theme==i)) continue;
            var p=Point(30+i);
            Panel(p,93,97,(int)page.Theme==i ? Gold : Milk,18);
            if(i==4) FinishDrawing.Badge(c,p,33*U,FinishIcon.Brush);
            else if(i==0) FinishDrawing.Badge(c,p,33*U,FinishIcon.Leaf);
            else BoxesView.Icon(c,p,33*U,i switch {1=>0,2=>1,3=>12,5=>5,6=>9,_=>13});
        }
        string title=page.Photos[0].Action==0 ? "Наша первая встреча" : Titles[(int)page.Theme];
        Text(At(-261,-239),title,29,Ink);
        if(volume.Complete && volume.Name==PetName.None)
        {
            Panel(Point(9),305,56,Gold,26);
            BoxesView.Icon(c,Point(9)+Vector2.Left*117*U,25*U,12);
            Text(Point(9)+Vector2.Right*17*U,"Дать имя",25,Ink,195);
        }
        else Text(At(261,-239),volume.Caption,29,Pine);
        bool large=page.Photos.Length<=2;
        if(page.Photos.Length==1 || page.Photos.Length==3 && page.Theme==Chapter.Growth)
            Stitch(c,volume,page.Theme==Chapter.Growth,At(265,large ? 10 : 130));
        for(int i=0;i<page.Photos.Length;i++)
        {
            var f=page.Photos[i];
            var p=Point(20+i);
            int w=large ? 450 : 340, h=large ? 309 : 223;
            Panel(p+Vector2.Down*11*U,w,h,new("e4c891"),12);
            Panel(p+Vector2.Down*6*U,w,h,Colors.White,12);
            Picture(f,p-Vector2.Down*(large ? 17 : 14)*U,w-27);
            string age=f.Day>0 && f.Action!=0 ? $"  ·  День {f.Day}" : "";
            if(f.Action!=0) Text(p+Vector2.Down*(h/2-20)*U,Label(f)+age,large ? 23 : 20,Ink,w-9);
            if(f.Action==0 || f.Has(24)||f.Has(25)||f.Has(26)) FinishDrawing.Star(c,p+new Vector2(w/2-19,23-h/2)*U,24*U);
        }
        var likes=volume.Likes;
        if(c.Treat!=null)
        {
            c.DrawTextureRect(c.Treat,Rect(At(-424,347),79,79),false);
            Text(At(-300,347),Fruits[(int)likes.Food],23,Milk,183);
        }
        if(volume.Complete || likes.ToyDiscovered) BoxesView.Icon(c,At(-146,347),32*U,(int)likes.Toy);
        if(volume.Complete || likes.ActivityDiscovered)
        {
            var icon=At(131,347);
            if(likes.Activity==FavoriteActivity.Petting) c.DrawTextureRect(_heart,Rect(icon,63,63),false);
            else if(likes.Activity==FavoriteActivity.Ball) BoxesView.Icon(c,icon,31*U,0);
            else c.DrawTextureRectRegion(_activities,Rect(icon,64,64),
                new(likes.Activity==FavoriteActivity.Drawing ? 256 : 0,0,256,256));
            Text(At(274,347),likes.Activity switch { FavoriteActivity.Drawing=>"Рисование", FavoriteActivity.Gardening=>"Огород",
                FavoriteActivity.Petting=>"Ласка",_=>"Игра в мяч" },23,Milk,244);
        }
        Text(At(0,347),$"{index+1} / {volume.Pages.Length}",24,Gold,150);
        if(past)
        {
            c.DrawCircle(Point(5),46*U,Milk);
            c.DrawTextureRect(_heart,Rect(Point(5),67,67),false,favorite ? Colors.White : new("b8a59599"));
        }
    }

    private void Stitch(StoryBook c,StoryVolume volume,bool growth,Vector2 p)
    {
        if(growth)
        {
            var trail=volume.Photos.Where(f=>f.Action is 1 or 3 or 4 or 5).ToArray();
            for(int i=0;i<trail.Length;i++)
            {
                var node=p+new Vector2((i-(trail.Length-1)*.5f)*99,i%2==0 ? 20 : -20)*U;
                if(i>0) c.DrawDashedLine(node,node+new Vector2(-99,i%2==0 ? -40 : 40)*U,Pine,3*U,9*U);
                float r=(21+5*Growth.At(trail[i].Day).Stage)*U;
                c.DrawCircle(node,r,Pine);
                Text(node,trail[i].Day.ToString(),23,Milk,48);
            }
            return;
        }
        Color petal=new(PersonalFlower.ColorFor(volume.Color));
        for(int i=0;i<8;i++)
        {
            var direction=Vector2.Right.Rotated(Mathf.Tau*i/8);
            c.DrawCircle(p+direction*70*U,39*U,petal);
            if(i%2==1) FinishDrawing.Star(c,p+direction*182*U,15*U);
        }
        c.DrawCircle(p,55*U,Gold);
        c.DrawArc(p,47*U,0,Mathf.Tau,48,Milk,3*U,true);
        Text(p,volume.Story.Generation.ToString(),29,Ink,90);
    }

    internal void Enlarged(StoryBook c,MemoryFrame frame,Texture2D? scene,bool full,bool chosen)
    {
        Text(At(0,-333),Label(frame),39,Milk,750);
        Panel(At(0,0),968,554,Milk,18);
        if(frame.Drawing!=Guid.Empty && _art.TryGetValue(frame.Drawing,out var art))
            c.DrawTextureRect(art,Rect(At(0,0),940,522),false);
        if(scene!=null)
        {
            if(frame.Drawing==Guid.Empty) c.DrawTextureRect(scene,Rect(At(0,0),940,529),false);
            else
            {
                Panel(At(361,201),222,128,Milk,7);
                c.DrawTextureRect(scene,Rect(At(361,201),210,118),false);
            }
        }
        else Picture(frame,At(0,0),940);
        if(frame.Action is 56 or 57 or 50) BoxesView.Icon(c,At(371,166),79*U,frame.Detail);
        Panel(Point(6),254,71,chosen ? Gold : Milk,34);
        Text(Point(6),chosen ? "На обложке" : "На обложку",24,Ink,250);
        if(full)
        {
            Panel(Point(7),303,71,Gold,34);
            Text(Point(7),"Смотреть целиком",24,Ink,300);
        }
    }

    internal void NamePrompt(StoryBook c)
    {
        Text(At(0,-29),"Как зовут бабочку?",38,Milk,590);
        FinishDrawing.Star(c,At(0,-123),42*U);
    }

    internal void Replace(StoryBook c,long[] hearts,RewardLedger ledger)
    {
        Text(At(0,-294),"Кого поменяем?",35,Milk);
        for(int i=0;i<hearts.Length;i++)
        {
            var p=Point(40+i);
            c.DrawCircle(p,83*U,Gold);
            GardenMemory.Portrait(c,p,hearts[i],76*U,ledger.Grants[hearts[i]-1].Color,U);
        }
    }

    internal void Arrows(StoryBook c,bool prev,bool next)
    {
        FinishDrawing.Badge(c,Point(2),47*U,FinishIcon.Return);
        for(int i=0;i<2;i++)
        {
            if(i==0 ? !prev : !next) continue;
            var p=Point(3+i);
            c.DrawCircle(p,44*U,Gold);
            float x=i==0 ? -1 : 1;
            c.DrawColoredPolygon([p+new Vector2(15*x,0)*U,p+new Vector2(-10*x,-17)*U,
                p+new Vector2(-10*x,17)*U],Ink);
        }
    }
}
