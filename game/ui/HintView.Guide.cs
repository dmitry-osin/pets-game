using Godot;
using Pets.Rules;

namespace Pets;

public partial class HintView
{
    private HelpStep? _goal;
    private WishKind? _outing;
    private double _guideUntil;
    private int _waters;
    private bool Guiding => _goal!=null || _outing!=null;
    public string Guidance { get; private set; } = "";
    public Vector2 HelpPoint { get; private set; }

    private void StopGuide()
    {
        _goal = null;
        _outing = null;
        _world.Travel.FollowSpring = false;
        _world.Travel.SuggestedExit = null;
        Guidance = "";
        QueueRedraw();
    }

    private void GuideFood()
    {
        var path = FoodPath.Find(_world.Snapshot());
        if (path.Length==0) return;
        if (path.Length==1 && path[0].Action is FoodAction.Loose or FoodAction.Basket)
        {
            _state.Highlight();
            _pulse = 1;
            _hand.Hide();
            return;
        }
        EndInvitation();
        _goal = path[^1];
        _waters = 0;
        foreach (var step in path)
            if (step.Action is FoodAction.WaterPot or FoodAction.WaterTree) _waters++;
        _guideUntil = _world.ActiveSeconds+15;
        if (path[0].Action==FoodAction.Travel) _world.Travel.Guide(path[0].At);
    }

    private bool Related(ulong id)
    {
        if (_goal==null) return false;
        var spring = _world.Spring;
        if (spring.Owns(id) || id==spring.Can.GetInstanceId()) return true;
        return Guidance is "WaterPot" or "Plant" && id==_world.Garden.GetInstanceId() ||
            Guidance=="WaterTree" && id==_world.Orchard.GetInstanceId();
    }

    private void GuideFrame()
    {
        if (!Guiding) return;
        if (_world.ActiveSeconds>=_guideUntil || !_pointer.WideView || _world.Bed.Busy)
        {
            StopGuide();
            return;
        }
        Guidance = "";
        QueueRedraw();
        if (_pointer.CapturedId!=0 || _world.Travel.InTransit) return;
        _world.Travel.FollowSpring = false;
        var here = _world.Travel.State.Origin;
        if (_outing is WishKind activity)
        {
            if (Invitation.Destination(activity,here)!=here || ActivityPoint(activity) is not { } target)
            {
                StopGuide();
                return;
            }
            Point(activity.ToString(),target);
        }
        else if (_goal is HelpStep goal)
        {
            if (here.Spring) AtSource(goal);
            else if (here!=goal.At) StopGuide();
            else if (goal.Action is FoodAction.Loose or FoodAction.Basket)
            {
                if (_basket?.Locate(goal) is { } fruit) Point(goal.Action.ToString(),fruit);
                else StopGuide();
            }
            else Crop(goal);
        }
    }

    private void Point(string name,Vector3 position)
    {
        Guidance = name;
        HelpPoint = _camera.UnprojectPosition(position);
    }

    private void AtSource(HelpStep goal)
    {
        var spring = _world.Spring;
        var can = spring.Can;
        if (spring.Running) return;
        if (can.Portions>=_waters)
        {
            _world.Travel.SuggestedExit = goal.At.Place;
            Point("Exit",spring.ExitPoint(goal.At.Place));
        }
        else if (can.Docked) Point("Fill",spring.TapPoint);
        else Point("Dock",can.Selected ? spring.Dock : can.Model.GlobalPosition);
    }

    private void Crop(HelpStep goal)
    {
        var can = _world.Spring.Can;
        bool pot = goal.Action==FoodAction.PickPot;
        if (pot)
        {
            var bed = _world.Garden.State.At(goal.Index);
            if (bed.Kind==null)
            {
                Point("Plant",_world.Garden.ChestPoint);
                return;
            }
            if (bed.Kind!=goal.Kind) { StopGuide(); return; }
            if (bed.Slots[goal.Slot]==GrowthStage.Ripe)
            {
                if (can.Selected) Point("Deselect",can.Model.GlobalPosition);
                else if (_world.Garden.RipePoint(goal.Index,goal.Slot) is { } p) Point("PickPot",p);
                return;
            }
        }
        else if (_world.Orchard.Remaining(goal.Index,goal.Slot)==0)
        {
            if (can.Selected) Point("Deselect",can.Model.GlobalPosition);
            else Point("PickTree",_world.Orchard.FruitPoint(goal.Index,goal.Slot));
            return;
        }

        if (can.Home.State.Site==GardenSite.Spring)
        {
            _world.Travel.FollowSpring = true;
            Point("Spring",_world.Spring.ToGlobal(new(0,1.15f,0)));
        }
        else if (!can.Selected) Point("Can",can.Model.GlobalPosition);
        else if (pot) Point("WaterPot",_world.Garden.Soil(goal.Index));
        else Point("WaterTree",_world.Orchard.Trunk(goal.Index));
    }

    private void DrawGuide()
    {
        if (Guidance.Length==0) return;
        float age = (float)_world.ActiveSeconds;
        float radius = Mathf.Clamp(Size.Y*.048f,27,75);
        for (int i=0;i<8;i++)
        {
            var angle = i*Mathf.Tau/8+age*.63f;
            float wave = .5f+.5f*Mathf.Sin(age*5+2*i);
            var p = HelpPoint+Vector2.FromAngle(angle)*radius*(.89f+.27f*wave);
            DrawTextureRectRegion(_icon.Atlas,Square(p,radius*(.31f+.38f*wave)),Tile(7));
        }
    }
}
