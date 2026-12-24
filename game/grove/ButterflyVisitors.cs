using Godot;
using Pets.Rules;
using System;
using System.Collections.Generic;

namespace Pets;

// A visit moves the existing actor. Never instantiate the rest of the archive.
internal sealed class ButterflyVisitors
{
    private readonly Dictionary<long,ButterflyView> _actors = [];
    private readonly Node3D _root = new() { Name="Friends" };
    private readonly ToySets _toys;
    private readonly List<long> _retired = [];
    private long _guest, _leaving;
    private float _departure;
    private Vector3 _from, _scale;
    internal int Count => _actors.Count;

    internal ButterflyVisitors(WonderTree tree)
    {
        tree.AddChild(_root);
        _toys=new(_root);
    }

    internal void Hide() => _root.Hide();

    internal void Frame(RewardLedger rewards, VisitorsBook book, float t, Vector3 destination, float approach)
    {
        _root.Show();
        if (_leaving!=0 && (_leaving==book.Guest || book.Hearts.AsSpan().Contains(_leaving))) _leaving=0;
        if (_guest!=0 && _guest!=book.Guest && !book.Hearts.AsSpan().Contains(_guest))
        {
            _leaving=_guest;
            _departure=t;
            _from=_actors[_guest].Actor.GlobalPosition;
            _scale=_actors[_guest].Actor.Scale;
            _guest=0;
        }
        if (_leaving!=0)
        {
            var old=_actors[_leaving];
            float progress=Mathf.SmoothStep(0,.42f,t-_departure);
            old.Actor.GlobalPosition=_from+new Vector3(1.7f,2.7f,-.5f)*progress;
            old.Actor.Scale=_scale*Mathf.Max(.001f,1-progress);
            old.Pose(1,1,.62f*Mathf.Sin(t*13),0,0,0,0);
            if (progress>=1) _leaving=0;
        }
        _retired.Clear();
        foreach (var owner in _actors.Keys)
            if (owner!=_leaving && owner!=book.Guest && !book.Hearts.AsSpan().Contains(owner)) _retired.Add(owner);
        foreach (var owner in _retired)
        {
            var actor=_actors[owner].Actor;
            actor.Hide();
            actor.QueueFree();
            _actors.Remove(owner);
        }
        int index=0;
        foreach (long owner in book.Hearts) Fly(owner,index++);
        if (_leaving==0)
        {
            _guest=book.Guest;
            if (_guest!=0) Fly(_guest,8);
        }

        void Fly(long owner,int seat)
        {
            if (!_actors.TryGetValue(owner,out var view))
            {
                view=new(_root,_toys,rewards.Grants[owner-1].Color);
                view.Actor.Name="Friend"+owner;
                _actors.Add(owner,view);
            }
            float age=t*(1+.022f*seat)+seat*1.72f;
            float amount=owner==book.Focus ? approach : 0;
            var at=new Vector3((seat%5-2)*1.62f+.34f*Mathf.Cos(age),
                .98f+.48f*Mathf.Sin(1.3f*age),2.02f+1.58f*(seat/5)+.37f*Mathf.Cos(age*1.3f));
            var actor=view.Actor;
            actor.GlobalPosition=_root.ToGlobal(at).Lerp(destination,amount);
            actor.Scale=Vector3.One*(.24f+.17f*amount);
            actor.Rotation=new(-.23f,.27f*Mathf.Cos(age),.19f*Mathf.Sin(age));
            view.Pose(1,1,.59f*Mathf.Sin(age*9),0,0,amount,0);
        }
    }
}
