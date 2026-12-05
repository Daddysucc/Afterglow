using System;

namespace Afterglow.Core.Utils.Extensions;

public static class TimeOnlyExtensions
{
    extension(TimeOnly time)
    {
        public DateTimeOffset NextAfter(DateTimeOffset anchor) =>
            anchor.ToTimeOnly() <= time
                ? AtWallClockTime(anchor, 0, time)
                : AtWallClockTime(anchor, 1, time);

        public DateTimeOffset PreviousBefore(DateTimeOffset anchor) =>
            anchor.ToTimeOnly() > time
                ? AtWallClockTime(anchor, 0, time)
                : AtWallClockTime(anchor, -1, time);
    }

    // The given time of day on the anchor's day (or one next to it). For a local time, the UTC
    // offset is that of the resulting time, which differs from the anchor's across a daylight
    // saving change (e.g. sunrise after the clocks go forward is an hour sooner than it would be
    // with the evening's offset).
    private static DateTimeOffset AtWallClockTime(DateTimeOffset anchor, int days, TimeOnly time)
    {
        var wallClock = anchor.DateTime.Date.AddDays(days) + time.ToTimeSpan();
        var local = TimeZoneInfo.Local;

        var offset =
            local.GetUtcOffset(anchor) == anchor.Offset
                ? local.GetUtcOffset(DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified))
                : anchor.Offset;

        return new DateTimeOffset(wallClock, offset);
    }
}
