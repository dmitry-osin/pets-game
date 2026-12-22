using Godot;
using Pets.Rules;

namespace Pets;

public partial class HintView
{
    private HintStage _assistance;
    private Node3D? _source;
    private System.Guid _completed;
    private (Activity,InputMethod)? _example;
    private double _exampleUntil;
    private double _attemptAt;
    private Texture2D? _preview;

    private void Attempt(InputMethod method, Vector2 release, Node3D source)
    {
        if (_completed==_pointer.Interaction || !_pointer.WideView || _world.Bed.Busy) return;
        bool drink = source==_cup?.Model;
        var action = drink ? HelpAction.Drink : HelpAction.Feed;
        var aim = method==InputMethod.Drag ? _mouth : _head;
        float range = method==InputMethod.Drag ? .064f : .115f;
        if (release.DistanceTo(_camera.UnprojectPosition(aim.GlobalPosition))>Size.Y*range)
        {
            CancelAttempts();
            return;
        }
        _source = source;
        _attemptAt = _world.ActiveSeconds;
        Memory.Miss(action,method,_attemptAt);
        if (Memory.Help(_attemptAt)==HintStage.None) return;
        _preview = source is FruitView item ? _world.PantryPanel.Picture(item.Kind) : null;
    }

    private void HideAssistance()
    {
        _source = null;
        if (_assistance==HintStage.None) return;
        _assistance = HintStage.None;
        _hand.Hide();
        QueueRedraw();
    }

    private void CancelAttempts()
    {
        Memory.Cancel();
        HideAssistance();
    }

    private bool Assist()
    {
        if (_source==null) return false;
        double now = _world.ActiveSeconds;
        if (!IsInstanceValid(_source) || !_source.IsVisibleInTree() || !_pointer.PageFree ||
            _pointer.CapturedId!=0 || Guiding || _shown!=null || _world.Travel.InTransit || _world.Bed.Busy)
        {
            CancelAttempts();
            return false;
        }
        double idle = now-System.Math.Max(_attemptAt,_idleSince);
        var stage = now-_attemptAt>12 ? HintStage.None : Memory.Help(_attemptAt+idle);
        if (stage==HintStage.None)
        {
            HideAssistance();
            return false;
        }
        _assistance = stage;
        _target = _camera.UnprojectPosition(_source.GlobalPosition);
        _side = Mathf.Clamp(Size.Y*.145f,84,236);
        _hand.Visible = stage==HintStage.Demo;
        if (_hand.Visible)
        {
            float t = Mathf.Clamp((float)(idle-2.4)/2.8f,0,1);
            var wish = Memory.Target==HelpAction.Feed ? Activity.Apple : Activity.Water;
            ShowExample(wish,Memory.Method,t,_camera.UnprojectPosition(_head.GlobalPosition));
        }
        QueueRedraw();
        return true;
    }

    private void DrawAssistance()
    {
        float age = (float)(_world.ActiveSeconds-_attemptAt);
        var goal = Memory.Method==InputMethod.Click ? _head : _mouth;
        var point = _camera.UnprojectPosition(goal.GlobalPosition);
        float radius = _side*(.35f+.022f*Mathf.Sin(age*5));
        DrawArc(point,radius,0,Mathf.Tau,48,new Color(.83f,1,.48f,.78f),_side*.035f,true);
        if (_assistance==HintStage.Highlight) return;
        for (int i=0;i<7;i++)
        {
            var p = point+Vector2.FromAngle(i*Mathf.Tau/7+age*.72f)*radius;
            DrawTextureRectRegion(_icon.Atlas,Square(p,_side*(.1f+.04f*Mathf.Sin(age*5+i))),Tile(7));
        }
        if (!_hand.Visible || Memory.Method!=InputMethod.Drag) return;
        var bounds = Square(_tip,_previewSize);
        if (_preview!=null) DrawTextureRect(_preview,bounds,false,_hand.Modulate);
        else DrawTextureRectRegion(_icon.Atlas,bounds,Tile(2),_hand.Modulate);
    }
}
