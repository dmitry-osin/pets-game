namespace Pets.Rules;

public enum InterruptKind { Focus, Minimize, Lock, Sleep }
public enum ResumeMode { Auto, Wait, Manual }

public static class ResumePolicy
{
    public static ResumeMode Resolve(InterruptKind cause, long awayMs, bool manual)
    {
        if (manual) return ResumeMode.Manual;
        return cause is InterruptKind.Lock or InterruptKind.Sleep || awayMs >= 30_000
            ? ResumeMode.Wait : ResumeMode.Auto;
    }
}
