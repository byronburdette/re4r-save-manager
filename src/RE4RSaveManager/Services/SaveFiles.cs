using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;


namespace RE4RSaveManager;

static class SaveFiles
{
    public static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
    internal static bool GameRunning()
    {
        var ps = Process.GetProcessesByName("re4");
        foreach (var p in ps)
            p.Dispose();
        return ps.Length > 0;
    }
    public static void Closed()
    {
        if (GameRunning())
            throw new IOException("Close RE4R first.");
    }
    internal static void Validate(byte[] b)
    {
        // All observed PC slot payloads have 156 bytes plus complete 4640-byte blocks.
        if (b.Length < 4796 || b.Length % 4640 != 156 || b.Length > 134217728 || !b.AsSpan(0, 4).SequenceEqual("DSSS"u8))
            throw new InvalidDataException("Unexpected save format");
    }
    internal static (long stamp, byte[] bytes) Read(string file, bool exclusive)
    {
        var stamp = File.GetLastWriteTimeUtc(file).Ticks;
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, exclusive ? FileShare.Read : FileShare.ReadWrite | FileShare.Delete);
        if (s.Length > 134217728)
            throw new InvalidDataException();
        var b = new byte[s.Length];
        s.ReadExactly(b);
        if (s.Length != b.Length || File.GetLastWriteTimeUtc(file).Ticks != stamp)
            throw new IOException("Save in progress");
        Validate(b);
        return (stamp, b);
    }
    public static void Write(string path, byte[] b, long? stamp = null, Action? check = null, bool replace = true)
    {
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (var s = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                s.Write(b);
                s.Flush(true);
            }
            if (stamp.HasValue)
                File.SetLastWriteTimeUtc(temp, new(stamp.Value, DateTimeKind.Utc));
            if (!File.ReadAllBytes(temp).AsSpan().SequenceEqual(b))
                throw new IOException("Staged write mismatch");
            // A Windows reader can briefly prevent a replacement. Revalidate the
            // destination on every attempt so a stale restore can never be retried blindly.
            for (int attempt = 0; ; attempt++)
            {
                check?.Invoke();
                try
                {
                    File.Move(temp, path, replace);
                    break;
                }
                catch (Exception ex) when (replace && attempt < 4 && ex is IOException or UnauthorizedAccessException
                 && (ex.HResult & 0xffff) is 5 or 32 or 33 && File.Exists(temp) && File.Exists(path))
                {
                    Thread.Sleep(5 << attempt);
                }
            }
        }
        finally { File.Delete(temp); }
    }
}
