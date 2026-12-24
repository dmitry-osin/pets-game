using Godot;
using System;
using System.Collections.Generic;
using Pets.Rules;

namespace Pets;

// Read-only projection. Neither the title nor a miniature owns a second clock or route.
internal sealed class WorldPreview(WorldStage stage)
{
    private bool _lampOn, _covered;
    internal RoutePoint Here { get; private set; }
    internal Outfit Wear { get; private set; }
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
    internal void Walls(PictureState state)
    {
        _confirmed = new(state.Bedroom,state.Kitchen,state.Studio);
        foreach (var id in new List<Guid>(_pictures.Keys))
            if (_confirmed.Count(id)==0) _pictures.Remove(id);
        for (int i=0; i<3; i++)
        {
            var frame = stage.Layout.Resolve((Location)i).GetNode<PictureFrame>("Frame");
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
        _lampOn = state.Bed.LampOn;
        _covered = state.Bed.Covered;
        Wear=state.Life?.Rewards?.Wear ?? default;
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

    private void Bedroom(Node3D room)
    {
        var bed = room.GetNodeOrNull<Node3D>("LeafBed");
        if (bed == null)
        {
            room.GetNode<Node3D>("Bed").Hide();
            room.GetNode<Node3D>("Nightstand").Hide();
            bed = MapScenery.Model(room,"house/bed",stage.Bed.Position,1);
            bed.Name = "LeafBed";
            var lamp = new NightLight { Name = "Lantern", Position = stage.Bed.GetNode<Node3D>("../Lantern").Position };
            MapScenery.Model(lamp,"house/nightlight",Vector3.Zero,1).Name = "Model";
            room.AddChild(lamp);
        }
        CollectionView.Bedroom(room,bed.GetNode<MeshInstance3D>("Quilt"),Wear);
        bed.GetNode<MeshInstance3D>("Quilt").SetBlendShapeValue(0,_covered ? 1 : 0);
        room.GetNode<NightLight>("Lantern").Display(_lampOn,_covered,1);
    }

    private void Studio(Node3D room)
    {
        var canvas = stage.Easel.GetNode<CanvasView>("Canvas");
        if (canvas.IsProcessing()) canvas.Preview();
        if (room.HasNode("ArtStand")) return;
        room.GetNode<Node3D>("Easel").Hide();
        room.GetNode<Node3D>("Paints").Transform = stage.Easel.GetNode<Node3D>("../StudioSet/Paints").Transform;
        var stand = MapScenery.Model(room,"studio/easel",stage.Easel.Position,1);
        stand.Name = "ArtStand";
        // Share the live paper, never the editable history or input handlers.
        stand.AddChild(new MeshInstance3D
        {
            Name = "Paper", Mesh = canvas.Mesh, Transform = canvas.Transform,
            MaterialOverride = canvas.MaterialOverride, CastShadow = canvas.CastShadow
        });
    }

    internal void FillCup(Node3D mug)
    {
        var water = mug.GetNode<MeshInstance3D>("Water");
        if (water.MaterialOverride is not ShaderMaterial surface)
        {
            surface = (ShaderMaterial)stage.KitchenFood.Cup.WaterMaterial.Duplicate();
            water.MaterialOverride = surface;
            surface.SetShaderParameter("slope",0f);
        }
        surface.SetShaderParameter("fill",Cup.Portions/(float)WaterFill.Capacity);
        water.Visible = Cup.Portions > 0;
    }

    internal void Furnish(Node3D cottage)
    {
        Bedroom(cottage.GetNode<Node3D>("Interior/BedroomSet"));
        Studio(cottage.GetNode<Node3D>("Interior/StudioSet"));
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
        FillCup(mug);
    }

    internal static void Windows(Node3D cottage, float energy, bool inside = false)
    {
        var glow = cottage.GetNodeOrNull<Node3D>("WindowLight");
        if (glow == null)
        {
            if (energy <= 0) return;
            glow = new Node3D { Name = "WindowLight" };
            cottage.AddChild(glow);
            for (int i = 0; i < 3; i++)
                glow.AddChild(new OmniLight3D { LightColor = new("ffbc48") });
        }
        glow.Visible = energy > 0;
        for (int i = 0; i < glow.GetChildCount(); i++)
        {
            var light = glow.GetChild<OmniLight3D>(i);
            // The title and meadow reuse the same cottage with different facades.
            var room = (Location)i;
            bool top = room == Location.Bedroom;
            light.Position = inside
                ? cottage.GetNode<Node3D>($"Interior/{room}Set").Position + new Vector3(0,3.43f,-3.43f)
                : new Vector3(top ? 0 : room == Location.Kitchen ? -6.39f : 6.39f,
                    top ? 11.21f : 4.93f, top ? 5.85f : 5.04f);
            if (!inside) light.Show();
            light.OmniRange = (inside ? 5.4f : 4.2f) * cottage.Scale.X;
            light.LightEnergy = energy;
        }
    }
}
