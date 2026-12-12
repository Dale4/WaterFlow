namespace WaterFlow.Api.Readings;

public sealed record MeterSpan(
    long MeterId,
    long ServiceLocationId,
    string LocationCode,
    string SerialNo,
    DateTimeOffset StartAt,
    DateTimeOffset? EndAt,
    string? Unit,
    decimal? Multiplier,
    int? RegisterDigits,
    decimal? InstallReading);

public static class MeterSpanPicker
{
    public static MeterSpan? Pick(IReadOnlyList<MeterSpan> spans, DateTimeOffset readAt)
    {
        MeterSpan? covering = null;
        MeterSpan? earliest = null;
        foreach (var span in spans)
        {
            if (earliest is null || span.StartAt < earliest.StartAt)
                earliest = span;

            var covers = span.StartAt <= readAt && (span.EndAt is null || span.EndAt > readAt);
            if (covers && (covering is null || span.StartAt > covering.StartAt))
                covering = span;
        }

        if (covering is not null)
            return covering;

        if (earliest is not null && readAt < earliest.StartAt)
            return earliest;

        return null;
    }
}
