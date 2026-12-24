using Godot;
using Pets.Rules;

namespace Pets;

public partial class GreetingDirector : CanvasLayer
{
    private readonly Greeting _clock = new();
    private readonly Gesture _click = new();
    private Vector2 _press;
    private GreetingPhase _phase;
    private Node[] _gameplay = [];
    private MeadowCamera _camera = null!;
    private MeadowAudio _audio = null!;
    private Foliage _foliage = null!;
    private ColorRect _shade = null!;
    private Node3D _model = null!;
    private AnimationPlayer _player = null!;
    private LeafMotion _motion = null!;
    private LeafFace _face = null!;
    private RearSteps _rearSteps = null!;

    public double Elapsed => _clock.Elapsed;
    internal event System.Action? Finished;

    public override void _Ready() => ProcessMode = ProcessModeEnum.Disabled;

    public void Begin()
    {
        if (Visible || _clock.IsComplete) return;

        var world = GetParent<WorldStage>();
        var pet = world.Pet;
        _camera = world.Camera;
        _audio = world.Audio;
        _shade = GetNode<ColorRect>("Shade");
        _model = pet.GetNode<Node3D>("Model");
        _player = _model.GetNode<AnimationPlayer>("AnimationPlayer");
        _face = pet.GetNode<LeafFace>("Face");
        _motion = pet.GetNode<LeafMotion>("Motion");
        _gameplay = [
            _camera, world.Pointer, world.GetNode("Loupe"),
            world.GetNode("Wish"), world.Active.Guests!, pet.GetNode("Activity"),
            pet.GetNode("BallPlay"), pet.GetNode("Gaze"), pet.GetNode("Touch")
        ];
        foreach (var node in _gameplay)
            node.ProcessMode = ProcessModeEnum.Disabled;

        _motion.Active = false;
        var rig = (Skeleton3D)_model.FindChild("Skeleton3D", true, false);
        _rearSteps = new RearSteps();
        rig.AddChild(_rearSteps);
        _player.Play("Idle");
        _foliage = world.Active.Plants!;
        _foliage.BeginGreeting();
        _audio.BeginGreeting();
        ProcessMode = ProcessModeEnum.Inherit;
        Show();
        Compose(0);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused || what == NotificationWMWindowFocusOut)
            _click.Cancel();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventMouseButton mouse || !input.IsActionPressed("primary")) return;
        _press = mouse.Position;
        _click.Begin(new(TargetKind.Panel, GetInstanceId()), (long)Time.GetTicksMsec());
        GetViewport().SetInputAsHandled();
    }

    // Only the initial press belongs to GUI hit testing. Keep its release even over the clock.
    public override void _Input(InputEvent input)
    {
        if (!_click.Active) return;
        if (input.IsCanceled() || input.IsActionPressed("cancel") ||
            (input is InputEventMouseButton release && input.IsActionReleased("primary") &&
             !GetViewport().GetVisibleRect().HasPoint(release.Position)))
        {
            _click.Cancel();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is not InputEventMouse mouse) return;
        GetViewport().SetInputAsHandled();
        float side = GetViewport().GetVisibleRect().Size.Y;
        var intent = _click.Advance((long)Time.GetTicksMsec(), mouse.Position.DistanceTo(_press) / side,
            input.IsActionReleased("primary"));
        if (intent != Intent.Click) return;
        _clock.Skip();
        Finish();
    }

    public override void _Process(double delta)
    {
        var phase = _clock.Advance(delta);
        if (_clock.IsComplete)
        {
            Finish();
            return;
        }

        if (_phase != phase)
        {
            _phase = phase;
            Enter(phase);
        }
        Compose((float)Elapsed);
    }

    private void Enter(GreetingPhase phase)
    {
        switch (phase)
        {
            case GreetingPhase.Bush:
                _player.Play("GreetingPeek", 0);
                _player.Advance(0);
                _foliage.StirBush();
                break;
            case GreetingPhase.Emerge:
                _face.React("Smile");
                // The two clips share a pose at the seam. Each segment follows the same bend.
                _player.Play("GreetingCrawl", 0);
                break;
            case GreetingPhase.Wave:
                _rearSteps.Active = false;
                _player.Play("GreetingWave", 0.14);
                _face.React("Smile");
                _face.Voice.PlayCue("hello");
                break;
            case GreetingPhase.Return:
                _player.Play("Idle", 0.2);
                break;
        }
    }

    private void Compose(float t)
    {
        float peek = Mathf.SmoothStep(2.15f, 3.8f, t);
        float walk = Mathf.SmoothStep(4, 6, t);
        float wave = Mathf.SmoothStep(5.5f, 6.7f, t) * (1 - Mathf.SmoothStep(8, 9, t));
        _shade.Modulate = new Color(1, 1, 1, 1 - Mathf.SmoothStep(0, 1.75f, t));
        _model.Visible = t >= 2;
        _face.Look = new Vector2(-0.25f * (1 - walk), 0.25f) * peek * (1 - Mathf.SmoothStep(8, 9, t));
        _face.Interest = peek * (1 - walk);

        float bush = Mathf.SmoothStep(1, 3.4f, t) * (1 - Mathf.SmoothStep(3.95f, 5.3f, t));
        float follow = Mathf.SmoothStep(3.95f, 5.3f, t) * (1 - Mathf.SmoothStep(5.3f, 6.7f, t));
        var pan = new Vector3(-1.7f, 0, -0.45f) * bush + new Vector3(0.42f, 0, -0.55f) * follow
            + new Vector3(-0.4f, 0.32f, 0) * wave;
        float low = Mathf.SmoothStep(0, 1.65f, t) * (1 - Mathf.SmoothStep(3.48f, 5.5f, t));
        _camera.FrameGreeting(pan, 0.39f * bush + 0.32f * follow + 0.46f * wave, low);
    }

    internal void InviteHome() => GetNode<HintView>("../Wish/View").InviteHome();

    private void Finish()
    {
        _click.Cancel();
        _face.EndGreeting();
        _foliage.EndGreeting();
        _audio.EndGreeting();
        _rearSteps.Active = false;
        _rearSteps.QueueFree();
        _player.Stop();
        _model.Show();
        _motion.Active = true;
        _motion.Advance(0);
        _camera.FrameGreeting(Vector3.Zero, 0);
        foreach (var node in _gameplay)
            node.ProcessMode = ProcessModeEnum.Inherit;
        Hide();
        ProcessMode = ProcessModeEnum.Disabled;
        Finished?.Invoke();
    }

    // The greeting clips turn each segment in the rig's root frame. The resized
    // paws inherited the old translation keys, so rotate their rest offsets too.
    private partial class RearSteps : SkeletonModifier3D
    {
        private readonly record struct Paw(int Segment, int Step, Vector3 Offset);
        private Paw _hipL, _hipR, _tailL, _tailR;

        public override void _Ready()
        {
            var rig = GetSkeleton();
            // Horizontal step anchors relative to the body in LeafLab/leaf_reference.glb.
            var hip = new Vector3(-.088337f, .173904f, 0);
            var tail = new Vector3(-.076249f, .150107f, 0);
            _hipL = Bind("04", "L", hip);
            _hipR = Bind("04", "R", -hip);
            _tailL = Bind("05", "L", tail);
            _tailR = Bind("05", "R", -tail);

            Paw Bind(string id, string side, Vector3 original)
            {
                int body = rig.FindBone("Body" + id);
                int step = rig.FindBone("Step" + id + side);
                var anchor = rig.GetBoneRest(step).Origin - rig.GetBoneRest(body).Origin;
                return new(body, step, (anchor - original) with { Z = 0 });
            }
        }

        public override void _ProcessModificationWithDelta(double delta)
        {
            var rig = GetSkeleton();
            var spine = rig.GetBonePosePosition(_tailL.Segment) - rig.GetBonePosePosition(_hipL.Segment);
            var axis = (spine with { Z = 0 }).Normalized();
            PlacePair(_hipL, _tailL);
            PlacePair(_hipR, _tailR);

            Vector3 Retarget(Paw paw)
            {
                var turn = rig.GetBonePoseRotation(paw.Segment);
                return rig.GetBonePosePosition(paw.Step) + turn * paw.Offset - paw.Offset;
            }

            void PlacePair(Paw hip, Paw tail)
            {
                const float diameter = .245f;
                var a = Retarget(hip);
                var b = Retarget(tail);
                // Keep the inside pair apart along the spine without changing step height.
                var spread = axis * (.5f * Mathf.Max(0, diameter - (b - a).Dot(axis)));
                rig.SetBonePosePosition(hip.Step, a - spread);
                rig.SetBonePosePosition(tail.Step, b + spread);
            }
        }
    }
}
