using System;
using System.IO;

namespace Pets.Storage;

internal sealed class WorldLease : IDisposable
{
    private readonly FileStream _handle;

    private WorldLease(FileStream handle) => _handle = handle;

    internal static WorldLease? TryAcquire(string root)
    {
        Directory.CreateDirectory(root);
        try
        {
            // The handle owns the lease. Never unlink the shared lock path on release.
            return new(new FileStream(Path.Combine(root, "world.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33)
        {
            // Windows sharing or lock violation. Other I/O errors do not imply another writer.
            return null;
        }
    }

    public void Dispose() => _handle.Dispose();
}
