using Godot;
using Pets.Rules;

namespace Pets;

// Hold the chosen gesture through recovery, even when the first quiet frame changes the band.
internal sealed class RestPose
{
    private EnergyBand _pose;
    private int _turns;

    internal bool Due(EnergyBand band, Activity last)
    {
        if (last == Activity.Rest || band == EnergyBand.Fresh) return false;
        int spacing = band switch { EnergyBand.Calm => 4, EnergyBand.Tired => 2, _ => 1 };
        return ++_turns >= spacing;
    }

    internal float Begin(EnergyBand band, LeafMotion motion, float duration)
    {
        _turns = 0;
        _pose = band;
        switch (band)
        {
            case EnergyBand.Sleepy:
                motion.PlayReaction("CurlUp");
                return 5;
            case EnergyBand.Tired:
                motion.PlayReaction("StretchYawn");
                return 4;
            default:
                motion.PlayReaction("Settle");
                return duration + (band == EnergyBand.Calm ? 1.8f : 1.3f);
        }
    }

    internal void Animate(LeafFace face, float seconds, float weight)
    {
        if (_pose == EnergyBand.Sleepy)
        {
            face.Repose = .45f * weight;
            face.SlowBlink = Pulse(seconds, .45f, 1.4f, 2.25f) + Pulse(seconds, 2.5f, 3.4f, 4.65f);
        }
        else if (_pose == EnergyBand.Tired)
        {
            face.Yawn = Pulse(seconds, 1.25f, 2.34f, 3.58f);
            face.SlowBlink = Pulse(seconds, .4f, .9f, 1.4f) + Pulse(seconds, 1.46f, 2.52f, 3.64f);
        }
        else face.Repose = weight;
    }

    internal void Clear(LeafFace face) => face.Yawn = face.SlowBlink = face.Repose = 0;

    private static float Pulse(float time, float start, float peak, float end) =>
        Mathf.SmoothStep(start, peak, time) * (1 - Mathf.SmoothStep(peak, end, time));
}
