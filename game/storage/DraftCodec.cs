using Pets.Rules;
using System;
using System.IO;
using System.IO.Compression;

namespace Pets.Storage;

internal static class DraftCodec
{
    private const int Pixels = DraftHistory.Width * DraftHistory.Height;
    internal const int MaxBytes = Pixels * (2 + 4 * DraftHistory.Limit);

    internal static byte[] Encode(DraftSnapshot draft)
    {
        using var buffer = new MemoryStream();
        using (var zip = new BrotliStream(buffer, CompressionLevel.Fastest, true))
        using (var writer = new BinaryWriter(zip))
        {
            writer.Write((int)draft.Brush.Ink);
            writer.Write(draft.Brush.Size);
            writer.Write((int)draft.Tool.Ink);
            writer.Write(draft.Tool.Size);
            writer.Write(draft.Basis.Length);
            writer.Write(draft.Basis);
            writer.Write(draft.Cursor);
            writer.Write(draft.Changes.Length);
            foreach (var action in draft.Changes)
            {
                writer.Write((int)action.Ink);
                writer.Write(action.Runs.Length);
                foreach (var run in action.Runs)
                {
                    writer.Write(run.Start);
                    writer.Write(run.Length);
                }
            }
        }
        return buffer.ToArray();
    }

    internal static DraftSnapshot? Decode(Guid id, byte[] bytes)
    {
        try
        {
            using var zip = new BrotliStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var reader = new BinaryReader(zip);
            var brush = new PaintTool((Ink)reader.ReadInt32(),reader.ReadInt32());
            var tool = new PaintTool((Ink)reader.ReadInt32(),reader.ReadInt32());
            if (brush.Ink is < Ink.Red or >= Ink.Sponge || brush.Size is < 0 or > 2 ||
                tool.Size is < 0 or > 2 || tool != brush && tool.Ink != Ink.Sponge) return null;
            int length = reader.ReadInt32();
            if (length is not (0 or Pixels)) return null;
            var basis = reader.ReadBytes(length);
            if (basis.Length != length || basis.AsSpan().ContainsAnyExceptInRange((byte)0,(byte)Ink.Sponge))
                return null;
            int cursor = reader.ReadInt32(), count = reader.ReadInt32();
            if (count is < 0 or > DraftHistory.Limit || cursor < 0 || cursor > count) return null;
            var changes = new PaintChange[count];
            for (int i=0; i<count; i++)
            {
                var ink = (Ink)reader.ReadInt32();
                int n = reader.ReadInt32();
                if (!Enum.IsDefined(ink) || n is < 1 or > Pixels / 2) return null;
                var runs = new InkRun[n];
                int end = -1;
                for (int j=0; j<n; j++)
                {
                    int start = reader.ReadInt32(), size = reader.ReadInt32();
                    if (start <= end || start >= Pixels || size < 1 || size > Pixels-start) return null;
                    runs[j] = new(start,size);
                    end = start+size;
                }
                changes[i] = new(ink,runs);
            }
            return zip.ReadByte()==-1 ? new(id,brush,tool,basis,changes,cursor) : null;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or InvalidDataException)
        {
            return null;
        }
    }
}
