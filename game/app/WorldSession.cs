using Godot;
using Pets.Rules;

namespace Pets;

internal sealed class WorldSession(HandView hand, Windows.DisplayController display)
{
    private readonly SessionEpoch _epochs = new();
    private Meadow? _current;

    internal long Attach(Meadow meadow)
    {
        long epoch = _epochs.Attach();
        _current = meadow;
        meadow.TreeExiting += Detach;
        display.Bind(meadow);
        hand.Bind(meadow);
        return epoch;

        void Detach()
        {
            meadow.TreeExiting -= Detach;
            if (!_epochs.Detach(epoch)) return;
            hand.Unbind();
            display.Unbind();
            _current = null;
        }
    }

    internal void RestartMeeting()
    {
        if (_current is not { } old) return;
        var parent = old.GetParent();
        int index = old.GetIndex();
        var fresh = GD.Load<PackedScene>(old.SceneFilePath).Instantiate<Meadow>();

        // RemoveChild emits TreeExiting synchronously, before the next binding.
        parent.RemoveChild(old);
        old.QueueFree();
        parent.AddChild(fresh);
        parent.MoveChild(fresh, index);
        Attach(fresh);
        fresh.GetNode<GreetingDirector>("Greeting").Begin();
    }
}
