using Godot;
using Pets.Rules;
using System;

namespace Pets;

// The current butterfly already occupies one of nine places in the portrait scene.
internal sealed class GardenGuests
{
    private readonly Node3D _root;
    private readonly Vector3 _tree;
    private readonly long[] _hearts;
    private readonly ButterflyView?[] _guests;
    private readonly long[] _owners;

    internal GardenGuests(Node3D root,Vector3 tree,LifeState life)
    {
        _root=root;
        _tree=tree;
        _hearts=VisitorsBook.For(life).Hearts;
        _guests=new ButterflyView?[Math.Min(8,_hearts.Length+1)];
        _owners=new long[_guests.Length];
    }

    private ButterflyView Guest(int index,long owner,RewardLedger book)
    {
        if (_guests[index] is { } previous)
        {
            if (_owners[index]==owner) return previous;
            previous.Actor.Hide();
            previous.Actor.QueueFree();
        }
        var guest=new ButterflyView(_root,book.Grants[owner-1].Color);
        guest.Actor.Name="GardenGuest"+owner;
        _owners[index]=owner;
        _guests[index]=guest;
        return guest;
    }

    internal void Update(bool show,float t,LifeState life,long visitor,Vector3 destination,float approach)
    {
        bool invited=visitor>0 && visitor!=life.Story.Generation && !_hearts.AsSpan().Contains(visitor);
        int seat=_hearts.Length<8 ? _hearts.Length : 0;
        for (int i=0;i<_guests.Length;i++)
        {
            bool visiting=invited && i==seat;
            if (!show || (i>=_hearts.Length && !visiting))
            {
                _guests[i]?.Actor.Hide();
                continue;
            }
            long owner=visiting ? visitor : _hearts[i];
            var view=Guest(i,owner,life.Rewards!);
            var actor=view.Actor;
            actor.Show();
            float age=t*(1+i*.074f)+i;
            var at=_tree+new Vector3((i-3.5f)*1.32f+.4f*Mathf.Cos(age),1.08f+.32f*Mathf.Sin(age),.79f+.46f*Mathf.Cos(age*1.2f));
            float amount=visitor==owner ? approach : 0;
            actor.Position=at.Lerp(destination,amount);
            actor.Scale=Vector3.One*.25f;
            actor.Rotation=new(-.53f,0,.2f*Mathf.Sin(age));
            view.Pose(1,1,.54f*Mathf.Sin(10*age),0,0,amount,0);
        }
    }
}
