using Godot;

namespace Pets;

// Use the actual overview viewport. Nothing in this flight commits a visit.
internal sealed class IntroDirector
{
    private readonly WorldMap _map;
    private readonly Camera3D _camera;
    private readonly EggShell _egg;
    private readonly TextureRect _flight;
    private readonly Vector3 _home;
    private readonly float _width;
    internal float Time { get; private set; }

    internal IntroDirector(WorldMap map, TextureRect flight, Rules.LeafColor color)
    {
        _map = map;
        _flight = flight;
        var viewport = map.BeginFlight();
        _egg = new(viewport.GetNode<Node3D>("Grove/WonderTree/Nest"),color);
        _camera = viewport.GetNode<Camera3D>("Camera");
        _home = _camera.Position;
        _width = _camera.Size;
        flight.Texture = viewport.GetTexture();
        flight.Show();
        Advance(0);
    }

    internal bool Advance(float delta)
    {
        Time = Mathf.Min(20,Time+delta);
        _egg.Animate(Time,0,0,0);
        float forest = Mathf.SmoothStep(0,5,Time);
        float gardens = Mathf.SmoothStep(4,10,Time);
        float roots = Mathf.SmoothStep(9,16,Time);
        var center = new Vector2(-4,12).Lerp(Vector2.Zero,forest)
            .Lerp(new(-10,-.5f),gardens).Lerp(new(17,5),roots);
        _camera.Position = _home + _camera.Basis * new Vector3(center.X,center.Y,0);
        _camera.Size = Mathf.Lerp(Mathf.Lerp(14,_width,forest),12,roots);
        _flight.Size = _flight.GetViewport().GetVisibleRect().Size;
        _flight.Modulate = new Color(1,1,1,1-Mathf.SmoothStep(15.6f,17.4f,Time));
        return Time >= 20;
    }

    internal void Close()
    {
        _egg.Egg.QueueFree();
        _flight.Hide();
        _flight.Texture = null;
        _map.EndFlight();
    }
}
