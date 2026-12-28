namespace RE4RSaveManager;

// RE4R reports local wall-clock ticks. Some builds render old files with the
// session offset. Use the two measured offsets, never a fixed one-hour tolerance.
internal readonly record struct NativeTime(long Saved, long Session)
{
    public static NativeTime For(long stamp, DateTime session, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var utc = new DateTime(stamp, DateTimeKind.Utc);
        return new((stamp + zone.GetUtcOffset(utc).Ticks) / TimeSpan.TicksPerSecond,
                   (stamp + zone.GetUtcOffset(session).Ticks) / TimeSpan.TicksPerSecond);
    }

    public int? Delta(long localTicks)
    {
        long seconds = localTicks / TimeSpan.TicksPerSecond;
        if (seconds == Saved || seconds == Session)
            return 0;
        return seconds + 1 == Saved || seconds + 1 == Session ? 1 : null;
    }
}
