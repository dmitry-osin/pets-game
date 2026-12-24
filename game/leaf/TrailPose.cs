using Godot;
using Pets.Rules;

namespace Pets;

// Work in the horizontal plane. The imported rig faces diagonally across it.
internal partial class TrailPose : SkeletonModifier3D
{
    private static readonly Vector3 Forward = new Vector3(-0.875f, 0, 0.484f).Normalized();
    // The short outer joints have less room for rotation than the middle pair.
    private static readonly float[] BendWeights = [0, 0.18f, 0.5f, 0.85f, 1];
    private const float MaxSpineTurn = 1.05f;
    // Mesh radii plus the longitudinal wave. The narrow gap between
    // the basket and shrub is 0.94 m across.
    private static readonly float[] SegmentRadii = [0.69f, 0.46f, 0.47f, 0.45f, 0.41f];
    private readonly Link[] _links = new Link[5];
    private float _heading;
    private const float NeckLimit = 1.13f;
    private const float MaxGazeOffset = 0.82f;
    private float _neckYaw;
    private float _restYaw;
    private float _headYaw;
    private float _headSpeed;
    private float _anchorYaw;
    private float _headRelease;
    private bool _hasHeading;
    private int _skull;
    private bool _started;
    private bool _travelling;
    private WorldLayout? _crossing;
    private Vector3 _stride;

    private sealed class Link
    {
        public required int Bone;
        public required Vector3 Rest;
        public required Foot Left;
        public required Foot Right;
        public Vector3 Offset;
        public Vector3 Point;
        public Vector3 Center => Rest + Offset;
        public float Yaw;
        public float Spacing;
    }

    private sealed class Foot(int bone, Vector3 rest)
    {
        public readonly int Bone = bone;
        public readonly Vector3 Rest = rest;
        public Vector3 Plant;
        public bool PlantedLastFrame;
        public bool Grounded;
        public float Step;
    }

    public Vector3 Front => GlobalPosition + _links[0].Rest + _links[0].Offset;
    internal LeafPalette Pet { private get; set; } = null!;
    internal Vector3 Tail => GlobalPosition + GroundCenter(_links[^1], Pet.Form);

    // Keep trail snapshots in rig space. Only project to the current size at the boundary.
    private Vector3 GroundCenter(Link link, BodyForm form) =>
        (link.Center + LeafGrowthPose.ShiftFrom(_links[0].Center, link.Center, form)) * form.Size;
    public bool Suspended { get; set; }

    internal TrailSnapshot? Capture()
    {
        if (!_started) return null;
        SegmentPose Segment(Link link) => new(new(link.Offset.X, link.Offset.Z),
            Mathf.Wrap(link.Yaw, -Mathf.Pi, Mathf.Pi));
        return new(Segment(_links[0]), Segment(_links[1]), Segment(_links[2]),
            Segment(_links[3]), Segment(_links[4]), _neckYaw, _restYaw);
    }

    internal void Restore(TrailSnapshot trail)
    {
        SegmentPose[] segments = [trail.Front, trail.Second, trail.Middle, trail.Fourth, trail.Tail];
        for (int i = 0; i < _links.Length; i++)
        {
            var link = _links[i];
            var segment = segments[i];
            link.Offset = new(segment.Offset.X, 0, segment.Offset.Z);
            link.Yaw = segment.Yaw;
            link.Point = GlobalPosition + link.Rest + link.Offset;
        }
        _heading = trail.Front.Yaw;
        _neckYaw = trail.Neck;
        _restYaw = trail.RestNeck;
        _headYaw = Vector3.Back.SignedAngleTo(_links[0].Point - _links[1].Point, Vector3.Up) + _neckYaw;
        _anchorYaw = _headYaw - _neckYaw;
        _headRelease = 0;
        _started = _hasHeading = true;
    }

    internal void Relax(float weight, float headRelease)
    {
        if (!_started) return;
        _headRelease = weight < 1 ? headRelease : 0;
        foreach (var link in _links)
        {
            link.Offset *= 1 - weight;
            link.Yaw *= 1 - weight;
        }
        _heading *= 1 - weight;
        if (weight < 1) return;
        _started = _hasHeading = _travelling = false;
        _headYaw = _headSpeed = _anchorYaw = 0;
        _neckYaw = _restYaw;
        _focusYaw = null;
        PlayTarget = null;
        Replant();
    }

    internal void Replant()
    {
        _crossing = null;
        foreach (var link in _links)
        {
            link.Point = GlobalPosition + link.Rest + link.Offset;
            link.Left.Grounded = link.Right.Grounded = false;
            link.Left.Step = link.Right.Step = 0;
        }
    }

    internal PlayArea.Landing LandingFor(PlayArea area, Vector3? ball, bool walking = false)
    {
        System.Span<PlayArea.Obstacle> footprint = stackalloc PlayArea.Obstacle[_links.Length];
        var form = Pet.Form;
        for (int i = 0; i < _links.Length; i++)
        {
            var offset = GroundCenter(_links[i], form);
            float radius = SegmentRadii[i] * form.Size * (i == 0 ? form.Head : 1 + form.Roundness);
            footprint[i] = new(new(offset.X, offset.Z), radius);
        }
        return area.LandingFor(footprint, ball, walking);
    }

    private float? _focusYaw;
    public bool Resting => Mathf.IsEqualApprox(_neckYaw, _focusYaw ?? _restYaw);

    // A meal and the loupe are mutually exclusive. Pick a side once, even
    // when the neck starts almost exactly opposite the viewer.
    internal void FaceTreat(bool active)
    {
        _focusYaw = null;
        if (!active || !_started)
            return;

        var neck = _links[0].Point - _links[1].Point;
        float viewer = neck.SignedAngleTo(Vector3.Back, Vector3.Up);
        _focusYaw = Mathf.Clamp(viewer, -NeckLimit, NeckLimit);
    }

    // Keep the side of the shot stable even as the head and antennae move.
    internal float FramePet(bool close)
    {
        if (!close)
        {
            _focusYaw = null;
            return 0;
        }

        var neck = _links[0].Rest + _links[0].Offset - _links[1].Rest - _links[1].Offset;
        float heading = Vector3.Back.SignedAngleTo(neck, Vector3.Up);
        float side = heading > 0 ? -1 : 1;
        _focusYaw = side * 0.98f;
        return heading + side * 1.10f;
    }

    public override void _Ready()
    {
        var rig = GetSkeleton();
        _skull = rig.FindBone("Skull");
        Foot Paw(int bone) => new(bone, rig.GetBoneGlobalRest(bone).Origin);
        for (int i = 0; i < _links.Length; i++)
        {
            string id = $"{i + 1:00}";
            int bone = rig.FindBone("Body" + id);
            var rest = rig.GetBoneGlobalRest(bone).Origin with { Y = 0 };
            _links[i] = new Link
            {
                Bone = bone,
                Rest = rest,
                Left = Paw(rig.FindBone("Step" + id + "L")),
                Right = Paw(rig.FindBone("Step" + id + "R")),
                Spacing = i == 0 ? 0 : rest.DistanceTo(_links[i - 1].Rest)
            };
        }

        // The resting mesh looks towards the camera across a diagonal body.
        var axis = _links[0].Rest - _links[1].Rest;
        _neckYaw = _restYaw = axis.SignedAngleTo(Vector3.Back, Vector3.Up);
    }

    public float Steer(Vector3 direction, float dt)
    {
        _started = _travelling = true;
        if (direction.IsZeroApprox())
            return 0;

        float desired = Forward.SignedAngleTo(direction, Vector3.Up);
        _heading = Mathf.RotateToward(_heading, desired, 1.65f * dt);
        float turn = Mathf.AngleDifference(_heading, desired);
        float lead = Mathf.Clamp(turn, -0.55f, 0.55f);
        TurnNeck(lead - 0.40f * direction.X, dt);
        return turn;
    }

    private void TurnNeck(float target, float dt)
    {
        // A neck joint has two stops. Crossing from one side to the other
        // must always go through neutral, even when world yaw crosses pi.
        _neckYaw = Mathf.MoveToward(_neckYaw, Mathf.Clamp(target, -NeckLimit, NeckLimit), 2.5f * dt);
    }

    public Vector3? PlayTarget { get; set; }

    public void FaceViewer(float dt)
    {
        _travelling = false;
        if (PlayTarget is Vector3 ball)
        {
            var axis = _links[0].Point - _links[1].Point;
            var direction = ball - Front;
            direction.Y = 0;
            TurnNeck(axis.SignedAngleTo(direction, Vector3.Up), dt);
            return;
        }
        TurnNeck(_focusYaw ?? _restYaw, dt);
    }

    public void Follow(Vector3 front, PlayArea area, Node3D pet, float dt)
    {
        var origin = pet.GlobalPosition;
        _links[0].Point = front;
        _links[0].Yaw = _heading;
        BendAlongTrail(area, origin, dt);
        var heading = Forward.Rotated(Vector3.Up, _heading);
        bool pivot = front.DistanceTo(Front) < 0.48f * dt || (front - _links[1].Point).Dot(heading) < 0;
        ResolvePose(area, origin, pivot, dt);

        CommitPose(pet, front);
    }

    public float TurnAlong(Vector3 tangent, float dt)
    {
        _started = _travelling = true;
        float desired = Forward.SignedAngleTo(tangent with { Y = 0 }, Vector3.Up);
        _heading = Mathf.RotateToward(_heading, desired, 7 * dt);
        float turn = Mathf.AngleDifference(_heading, desired);
        TurnNeck(Mathf.Clamp(turn, -0.36f, 0.36f), dt);
        return turn;
    }

    // Previous support points move with the scenery. Limit the bend of each
    // joint and shorten the horizontal stride on slopes to retain body length.
    public void Guide(Vector3 front, Vector3 shift, WorldLayout layout, Node3D pet, float dt)
        => Guide(front, shift, layout, pet, dt, null);

    internal void Climb(Vector3 front, Vector3 tangent, Node3D pet, float dt, System.Func<Vector3,float> height)
    {
        TurnAlong(tangent, dt);
        Guide(front, Vector3.Zero, null, pet, dt, height);
    }

    private void Guide(Vector3 front, Vector3 shift, WorldLayout? layout, Node3D pet, float dt,
        System.Func<Vector3,float>? height)
    {
        float Ground(Vector3 p) => layout != null
            ? layout.Floor(layout.Origin.X + p.X) - layout.Origin.Y
            : height!(p);
        _crossing = layout;
        _stride = front - (Front + shift);
        var origin = pet.GlobalPosition + shift;
        for (int i = 0; i < _links.Length; i++)
        {
            var link = _links[i];
            link.Left.Plant += shift;
            link.Right.Plant += shift;
            if (i == 0)
            {
                link.Point = front;
                link.Yaw = _heading;
                continue;
            }
            var prev = _links[i - 1];
            var delta = prev.Point - (origin + link.Rest + link.Offset);
            float target = Forward.SignedAngleTo(delta with { Y = 0 }, Vector3.Up);
            float yaw = Mathf.RotateToward(link.Yaw, target, 9 * dt);
            link.Yaw = Mathf.RotateToward(prev.Yaw, yaw, 0.48f);
            var step = Forward.Rotated(Vector3.Up, link.Yaw) * link.Spacing;
            step.Y = prev.Point.Y - Ground(prev.Point - step);
            link.Point = prev.Point - step.Normalized() * link.Spacing;
            link.Point.Y = Ground(link.Point);
        }
        CommitPose(pet, front);
    }

    private void CommitPose(Node3D pet, Vector3 front)
    {
        // A viewer behind the pet should not pull its head over either shoulder.
        var axis = (front - _links[1].Point) with { Y = 0 };
        float viewer = axis.SignedAngleTo(Vector3.Back, Vector3.Up);
        _restYaw = Mathf.Clamp(viewer, -0.95f, 0.95f) * (1 - Mathf.SmoothStep(1.6f, 2.9f, Mathf.Abs(viewer)));

        var middle = (_links[0].Point + _links[^1].Point - _links[0].Rest - _links[^1].Rest) / 2;
        pet.GlobalPosition = middle;
        foreach (var link in _links)
            link.Offset = link.Point - middle - link.Rest;
    }

    private void BendAlongTrail(PlayArea area, Vector3 origin, float dt)
    {
        // Steer the neck first. Each following segment is pulled along the
        // previous segment's trace, with a limited bend at each joint.
        for (int i = 1; i < _links.Length; i++)
        {
            var link = _links[i];
            var prior = origin + link.Rest + link.Offset;
            var previous = _links[i - 1];
            float tangent = Forward.SignedAngleTo(prior.DirectionTo(previous.Point), Vector3.Up);
            float desired = Mathf.RotateToward(previous.Yaw, tangent, 0.62f);
            link.Yaw = Mathf.RotateToward(link.Yaw, desired, 2.2f * dt);
            var point = previous.Point - Forward.Rotated(Vector3.Up, link.Yaw) * link.Spacing;
            if (i == _links.Length - 1)
                point = area.GuideTail(point, link.Spacing);
            link.Point = prior.MoveToward(point, 1.65f * dt);
        }
    }

    private void ResolvePose(PlayArea area, Vector3 origin, bool pivot, float dt)
    {
        // Resolve the links together in tight corners. A wall must not fold
        // the tail through its neighbour or push the front off the route.
        for (int pass = 0; pass < 6; pass++)
        {
            for (int i = _links.Length - 1; i > 0; i--)
            {
                if (i > 2)
                    Separate(0, i, i == 3 ? 0.82f : 0.72f, true);
                if (i > 1)
                    Separate(i - 2, i, 0.63f, true);
                Separate(i - 1, i, _links[i].Spacing, false);
            }
            for (int i = 1; i < _links.Length; i++)
            {
                var link = _links[i];
                var before = origin + link.Rest + link.Offset;
                var point = pivot ? Pivot(link, _links[i - 1].Point, before, dt) : link.Point;
                link.Point = area.ConstrainSegment(before.MoveToward(point, 2.4f * dt), SegmentRadii[i]);
            }
        }
    }

    // Swing around the preceding joint on a sharp reversal. When the links
    // are already compressed, give separation priority over rotation.
    private static Vector3 Pivot(Link link, Vector3 previous, Vector3 before, float dt)
    {
        if (before.DistanceTo(previous) < 0.29f)
            return link.Point;

        float angle = Forward.SignedAngleTo(link.Point.DirectionTo(previous), Vector3.Up);
        float bend = Mathf.RotateToward(angle, link.Yaw, 10.0f * dt);
        return previous - Forward.Rotated(Vector3.Up, bend) * link.Spacing;
    }

    private void Separate(int a, int b, float spacing, bool minimum)
    {
        var axis = _links[b].Point - _links[a].Point;
        float length = axis.Length();
        if (length < 0.00001f || (minimum && length >= spacing))
            return;

        var shift = axis * ((spacing - length) / length);
        if (a > 0)
        {
            shift *= 0.5f;
            _links[a].Point -= shift;
        }
        _links[b].Point += shift;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        if (!_started)
            return;

        var rig = GetSkeleton();
        // Steering can keep turning while a wall or the ball holds the tail.
        // Distribute the bend along the actual spine, including after a stop.
        // On a hairpin, reduce the longitudinal wave and compress the plush
        // horizontally before the inside of a skin blend folds over itself.
        float span = _links[0].Center.DistanceTo(_links[^1].Center);
        float space = Mathf.SmoothStep(0.80f, 1.43f, span);
        float width = Mathf.Lerp(0.68f, 1f, space);
        var scale = new Vector3(width, 1, width);
        float front = SpineYaw(0, 2);
        float rear = SpineYaw(2, 4);
        float turn = Mathf.Clamp(Mathf.AngleDifference(front, rear), -MaxSpineTurn, MaxSpineTurn);
        float middle = Mathf.LerpAngle(front, rear, 0.5f);
        float shoulder = middle - turn * 0.5f;
        for (int i = 0; i < _links.Length; i++)
        {
            var link = _links[i];
            var rotation = new Basis(Vector3.Up, shoulder + turn * BendWeights[i]);
            var pose = rig.GetBoneGlobalPose(link.Bone);
            var point = SpinePoint(i);
            var animated = (pose.Origin - link.Rest) * new Vector3(space, 1, space);
            pose.Origin = point + rotation * animated;
            pose.Basis = rotation * pose.Basis.Scaled(scale);
            rig.SetBoneGlobalPose(link.Bone, pose);
            var frame = new Transform3D(rotation.Scaled(scale), GlobalPosition + point);
            PlaceFoot(rig, link.Left, link, frame, rotation, (float)delta);
            PlaceFoot(rig, link.Right, link, frame, rotation, (float)delta);
        }
        if (_crossing == null && !Suspended)
        {
            // The new mesh has no feet on Body03.
            SeparatePaws(rig, _links[0], _links[1]);
            SeparatePaws(rig, _links[1], _links[3]);
            SeparatePaws(rig, _links[3], _links[4]);
        }
        AlignHead(rig, shoulder, width, (float)delta);
    }

    private Vector3 SpinePoint(int i)
    {
        var point = _links[i].Center;
        if (i == 0 || i == _links.Length - 1) return point;
        var midpoint = (_links[i - 1].Center + _links[i + 1].Center) * 0.5f;
        return point.Lerp(midpoint, 0.5f) with { Y = point.Y };
    }

    private float SpineYaw(int from, int to)
    {
        var axis = _links[from].Center - _links[to].Center;
        return Forward.SignedAngleTo(axis with { Y = 0 }, Vector3.Up);
    }

    private void AlignHead(Skeleton3D rig, float shoulder, float width, float dt)
    {
        var front = rig.GetBoneGlobalPose(_links[0].Bone).Origin;
        var axis = front - rig.GetBoneGlobalPose(_links[1].Bone).Origin;
        axis.Y = 0;
        var skull = rig.GetBoneGlobalPose(_skull);
        // Skull inherits Body01. Keep the face and the nose contact at full size.
        var correctionScale = new Vector3(1 / width, 1, 1 / width);
        skull.Basis = skull.Basis.Scaled(correctionScale);
        skull.Origin = front + (skull.Origin - front) * correctionScale;
        var animatedPose = skull;
        var up = Vector3.Up;
        var course = new Basis(up, shoulder);
        float bodyYaw = Vector3.Back.SignedAngleTo(axis, up);
        if (!_hasHeading)
            _anchorYaw = bodyYaw;
        _anchorYaw = Mathf.LerpAngle(_anchorYaw, bodyYaw, 1 - Mathf.Exp(-18 * dt));
        float align = _anchorYaw - Vector3.Back.SignedAngleTo(course * Forward, up);
        skull.Origin = front + new Basis(up, align) * (skull.Origin - front);

        // Include the animation and cursor response in the final joint limit.
        var look = -skull.Basis.Y;
        look.Y = 0;
        float animated = (course * Vector3.Back).SignedAngleTo(look, up);
        // Reserve room for the shoulders to swing during a tight reversal.
        float range = _travelling ? 0.44f : NeckLimit;
        float target = Mathf.Clamp(_neckYaw + animated, -range, range);
        float yaw = FollowYaw(bodyYaw, animated, target, dt);
        float correction = look.SignedAngleTo(axis, up) + yaw;
        skull.Basis = new Basis(up, correction) * skull.Basis;
        // The filtered anchor can lag the gaze in a reversal. Swing the neck
        // around the shoulder without stretching it or changing the gaze.
        var neck = skull.Origin - front;
        var gaze = -skull.Basis.Y;
        float offAxis = (neck with { Y = 0 }).SignedAngleTo(gaze with { Y = 0 }, up);
        float swing = offAxis - Mathf.Clamp(offAxis, -MaxGazeOffset, MaxGazeOffset);
        if (swing != 0)
            skull.Origin = front + neck.Rotated(up, swing);
        // Hand the head back to the authored pose before the modifier stops.
        if (_headRelease > 0)
            skull = skull.InterpolateWith(animatedPose, _headRelease);
        rig.SetBoneGlobalPose(_skull, skull);
    }

    // Filter the combined pose once per rendered frame. Measure the error
    // inside the neck's range so the head cannot turn through a shoulder.
    private float FollowYaw(float bodyYaw, float animated, float target, float dt)
    {
        if (!_hasHeading)
        {
            _headYaw = animated;
            _hasHeading = true;
        }

        float relative = Mathf.AngleDifference(bodyYaw, _headYaw);
        // Allow a little more speed to catch up with the body before a stop.
        float limit = 2f + 0.8f * Mathf.SmoothStep(0.75f, 1.05f, Mathf.Abs(relative));
        float speed = Mathf.Clamp((target - relative) * 8, -limit, limit);
        _headSpeed = Mathf.Lerp(_headSpeed, speed, 1 - Mathf.Exp(-21 * dt));
        float yaw = Mathf.Clamp(relative + _headSpeed * dt, -NeckLimit, NeckLimit);
        _headYaw = bodyYaw + yaw;
        return yaw;
    }

    // The camera crossing compresses distance much more than the walk cycle.
    // Land slightly ahead, hold the contact in landscape coordinates and lift
    // before exceeding reach instead of dragging the paw along the boards.
    private Vector3 BridgeStep(WorldLayout path, Foot foot, Vector3 point, Link link, float dt)
    {
        float height = point.Y - (foot.Rest.Y + link.Point.Y);
        if (foot.Grounded)
        {
            if (height <= 0.001f && foot.Plant.DistanceTo(point) < 0.20f)
                return foot.Plant;
            foot.Grounded = false;
            foot.Step = 1;
        }

        if (foot.Step > 0)
        {
            height = Mathf.Max(height, 0.045f * Mathf.Sin(Mathf.Pi * (0.1f + 0.8f * foot.Step)));
            foot.Step = Mathf.Max(0, foot.Step - 12 * dt);
        }
        else if (height < 0.001f)
        {
            point += (_stride * 0.5f).LimitLength(0.17f);
            height = 0;
            foot.Grounded = true;
        }

        point.Y = foot.Rest.Y + height + path.Support(point);
        if (foot.Grounded) foot.Plant = point;
        return point;
    }

    private void SeparatePaws(Skeleton3D rig, Link front, Link rear)
    {
        SeparatePaws(rig, front.Left, rear.Left);
        SeparatePaws(rig, front.Right, rear.Right);
    }

    private void SeparatePaws(Skeleton3D rig, Foot front, Foot rear)
    {
        const float diameter = 0.245f;
        var a = rig.GetBoneGlobalPose(front.Bone);
        var b = rig.GetBoneGlobalPose(rear.Bone);
        var gap = (b.Origin - a.Origin) with { Y = 0 };
        if (gap.LengthSquared() >= diameter * diameter) return;

        // Redirect the swinging paw. A foot that stayed planted must not slide.
        bool moveFront = rear.Grounded && (rear.PlantedLastFrame || !front.Grounded);
        var foot = moveFront ? front : rear;
        var pose = moveFront ? a : b;
        var shift = gap.Normalized() * diameter - gap;
        pose.Origin += moveFront ? -shift : shift;
        if (foot.Grounded) foot.Plant = GlobalPosition + pose.Origin;
        rig.SetBoneGlobalPose(foot.Bone, pose);
    }

    private void PlaceFoot(Skeleton3D rig, Foot foot, Link link, Transform3D frame, Basis rotation, float dt)
    {
        foot.PlantedLastFrame = foot.Grounded;
        var pose = rig.GetBoneGlobalPose(foot.Bone);
        var point = frame * (pose.Origin - link.Rest);
        if (_crossing is { } path)
        {
            pose.Origin = BridgeStep(path, foot, point, link, dt) - GlobalPosition;
            pose.Basis = rotation * pose.Basis;
            rig.SetBoneGlobalPose(foot.Bone, pose);
            return;
        }

        // A planted foot must never stay behind when the whole pet is moved.
        if (Suspended)
        {
            foot.Step = 0;
            foot.Grounded = false;
        }
        bool supported = !Suspended && point.Y <= foot.Rest.Y + 0.0001f;
        // Lock each supporting foot in world space. On the outside of a
        // tight turn a short extra step keeps it within reach of its segment.
        if (foot.Step <= 0 && foot.Grounded && (!supported || foot.Plant.DistanceTo(point) > 0.105f))
            foot.Step = 1;

        if (foot.Step > 0)
        {
            foot.Step = Mathf.Max(0, foot.Step - dt / 0.16f);
            float arc = Mathf.Sin(foot.Step * Mathf.Pi);
            point = point.Lerp(foot.Plant, Mathf.SmoothStep(0, 1, foot.Step));
            point.Y = Mathf.Max(point.Y, foot.Rest.Y + 0.048f * arc);
        }
        else if (foot.Grounded)
            point = foot.Plant;

        foot.Grounded = supported && foot.Step == 0;
        if (foot.Grounded)
            foot.Plant = point;
        pose.Origin = point - GlobalPosition;
        pose.Basis = rotation * pose.Basis;
        rig.SetBoneGlobalPose(foot.Bone, pose);
    }
}
