using System;
using System.IO;

namespace Pets.Storage;

internal static class StorageRoot
{
    // Reject misplaced or ambiguous test arguments rather than opening a real profile.
    internal static string? Resolve(string? live, string[] engineArgs, string[] userArgs)
    {
        const string key = "--pets-test-root";
        static bool TestFlag(string arg) => arg.StartsWith(key, StringComparison.OrdinalIgnoreCase);
        if (Array.Exists(engineArgs, TestFlag)) return null;
        string? path = null;
        foreach (string arg in userArgs)
        {
            if (!TestFlag(arg)) continue;
            if (path != null || !arg.StartsWith(key + "=", StringComparison.Ordinal)) return null;
            path = arg[(key.Length + 1)..];
        }
        if (path == null) return live;
        return ValidateTestPath(path);
    }

    internal static string? ValidateTestPath(string path)
    {
        if (!Path.IsPathFullyQualified(path)) return null;
        try
        {
            var folder = new DirectoryInfo(path);
            if (folder.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetTempPath()) ||
                !folder.Name.StartsWith("Pets-test-", StringComparison.Ordinal) ||
                !File.Exists(Path.Combine(folder.FullName, ".pets-test"))) return null;
            // Do not follow links or directory junctions into another profile.
            if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            foreach (var item in folder.EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
                if (item.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            return folder.FullName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
