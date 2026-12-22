using Godot;
using System;
using System.Collections.Generic;
using Pets.Rules;

namespace Pets;

// Read-only projection. Neither the title nor a miniature owns a second clock or route.
internal sealed class WorldPreview
{
    internal RoutePoint Here { get; private set; }
    internal MeadowPoint Ball { get; private set; }
    internal bool KitchenSeen { get; private set; }
    internal bool CupAtHome { get; private set; }
    private FruitKind?[] _seats = [];
    internal OrchardState Orchard { get; private set; }
    internal GardenState Garden { get; private set; }
    internal CanPlacement Can { get; private set; }
    internal CupSnapshot Cup { get; private set; }

    private readonly Dictionary<Guid,Texture2D?> _pictures = [];
    private readonly Transform3D[] _walls = new Transform3D[3];
    private PictureState _confirmed;
    internal Storage.ArtStore? Art { get; set; }

    internal Texture2D? Drawing(Guid? id)
    {
        if (id == null) return null;
        if (_pictures.TryGetValue(id.Value,out var cached)) return cached;
        var pixels = Art?.Read(id.Value).Preview;
        var image = pixels == null ? null : PageView.Picture(pixels,5);
        if (_confirmed.Count(id.Value)>0) _pictures[id.Value] = image;
        return image;
    }

    // Only the three confirmed references are shared with scenery and the title.
    internal void Walls(WorldStage world, PictureState state)
    {
        _confirmed = new(state.Bedroom,state.Kitchen,state.Studio);
        foreach (var id in new List<Guid>(_pictures.Keys))
            if (_confirmed.Count(id)==0) _pictures.Remove(id);
        for (int i=0; i<3; i++)
        {
            var frame = world.Layout.Resolve((Location)i).GetNode<PictureFrame>("Frame");
            _walls[i] = frame.Transform;
            var id = state.In((Location)i);
            frame.Display(id,Drawing(id));
        }
    }

    internal PictureFrame Wall(Node3D cottage, Location room)
    {
        var set = cottage.GetNode<Node3D>($"Interior/{room}Set");
        var frame = set.GetNodeOrNull<PictureFrame>("Frame");
        if (frame == null)
        {
            frame = GD.Load<PackedScene>("res://house/PictureFrame.tscn").Instantiate<PictureFrame>();
            set.AddChild(frame);
            frame.Transform = _walls[(int)room];
        }
        var id = _confirmed.In(room);
        frame.Display(id,Drawing(id));
        return frame;
    }

    internal void Refresh(WorldSnapshot state)
    {
        Here = state.Route.Origin;
        Ball = state.Ball;
        KitchenSeen = state.Route.Visited(new(Location.Kitchen));
        Cup = state.Cup;
        Can = state.Can;
        Garden = state.Garden;
        Orchard = state.Orchard;
        var choice = state.Route.InTransit ? state.Transfer : state.Choice;
        CupAtHome = Cup.Position == null && choice != MeadowChoice.Cup;
        FruitKind? reserved = choice >= MeadowChoice.Seat1 && !FruitSelection.Loose(choice)
            ? FruitSelection.Kind(choice) : null;
        _seats = FruitLibrary.Seats(Pantry.Restore(state.Basket), reserved);
    }

    internal void FillBasket(Node3D basket)
    {
        for (int i = 0; i < _seats.Length; i++)
        {
            var name = $"Treat{i}";
            var slot = basket.GetNodeOrNull<FruitView>(name);
            if (_seats[i] is not { } kind)
            {
                slot?.Hide();
                continue;
            }
            if (slot == null)
            {
                slot = FruitLibrary.Create(kind);
                slot.Name = name;
                slot.Position = new((i-1)*.39f, i==1 ? .84f : .69f, 0);
                basket.AddChild(slot);
            }
            else if (slot.Kind != kind)
                slot.Show(kind, FruitCatalog.Get(kind).Bites, false);
            slot.Visible = true;
        }
    }

    internal void Kitchen(Node3D cottage)
    {
        for (int i=0; i<3; i++) Wall(cottage,(Location)i);
        var room = cottage.GetNode<Node3D>("Interior/KitchenSet");
        var set = room.GetNodeOrNull<Node3D>("Furniture");
        if (set == null)
        {
            room.GetNode<Node3D>("Table").Hide();
            room.GetNode<Node3D>("Sink").Hide();
            set = MapScenery.Model(room, "house/kitchen", Vector3.Zero, 1);
            set.Name = "Furniture";
            var seat = set.GetNode<Node3D>("PantryTable/BasketSeat");
            MapScenery.Model(seat, "care/basket", Vector3.Zero, 1);
            MapScenery.Model(set, "care/cup", Vector3.Zero, 1).Name = "Mug";
        }
        var basket = set.GetNode<Node3D>("PantryTable/BasketSeat");
        basket.Visible = KitchenSeen;
        if (KitchenSeen) FillBasket(basket);
        var mug = set.GetNode<Node3D>("Mug");
        mug.Visible = CupAtHome && (KitchenSeen || Cup.Portions == 0);
        mug.GlobalPosition = set.GetNode<Node3D>(Cup.AtSink ? "Daisy/Dock" : "PantryTable/MugSeat").GlobalPosition;
        mug.GetNode<Node3D>("Water").Visible = Cup.Portions != 0;
    }

    internal static void Windows(Node3D cottage, float energy, bool inside = false)
    {
        var glow = cottage.GetNodeOrNull<Node3D>("WindowLight");
        if (glow == null)
        {
            if (energy <= 0) return;
            glow = new Node3D { Name = "WindowLight" };
            cottage.AddChild(glow);
            foreach (var room in new[] { Location.Bedroom, Location.Kitchen, Location.Studio })
            {
                bool top = room == Location.Bedroom;
                var center = !inside
                    ? new Vector3(top ? 0 : room == Location.Kitchen ? -6.39f : 6.39f,
                        top ? 11.21f : 4.93f, top ? 5.85f : 5.04f)
                    : cottage.GetNode<Node3D>($"Interior/{room}Set").Position + new Vector3(0,3.43f,-3.43f);
                glow.AddChild(new OmniLight3D
                {
                    Position = center, LightColor = new("ffbc48"),
                    OmniRange = (inside ? 5.4f : 4.2f) * cottage.Scale.X
                });
            }
        }
        glow.Visible = energy > 0;
        for (int i = 0; i < glow.GetChildCount(); i++)
            glow.GetChild<OmniLight3D>(i).LightEnergy = energy;
    }
}
