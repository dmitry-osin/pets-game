using Godot;

namespace Pets;

internal static class AudioShutdown
{
    internal static void Stop(AudioStreamPlayer player)
    {
        if (!player.HasStreamPlayback()) return;
        player.Stop();
        WaitForMix();
    }

    internal static void WaitForMix()
    {
        // Stop schedules a fade on the audio thread, even for paused audio.
        // A driver callback may consume only part of Godot 4.8's 512-frame mix block.
        const int mixFrames = 512;
        const ulong timeoutUsec = 150_000;
        double blockSeconds = mixFrames / (double)AudioServer.GetMixRate();
        ulong stoppedAt = Time.GetTicksUsec();
        while (Time.GetTicksUsec() - stoppedAt < timeoutUsec)
        {
            OS.DelayMsec(1);
            double elapsed = (Time.GetTicksUsec() - stoppedAt) / 1_000_000.0;
            if (elapsed - AudioServer.GetTimeSinceLastMix() >= blockSeconds) break;
        }
    }
}
