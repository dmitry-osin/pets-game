namespace Pets.Rules;

public readonly record struct ViewMode(bool Close)
{
    public bool Allows(Intent intent) => !Close || intent != Intent.Held;
    public bool Allows(TargetKind target) => !Close || target is TargetKind.Leaf or TargetKind.Panel;
}
