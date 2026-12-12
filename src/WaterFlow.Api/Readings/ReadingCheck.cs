using System.Globalization;

namespace WaterFlow.Api.Readings;

public sealed record ReadingPoint(decimal Register, string ReadType, string Status);

public sealed record ReadingWarning(string Code, string Message);

public sealed record ReadingAssessment(
    decimal? Usage,
    bool Rollover,
    decimal? RecentHigh,
    IReadOnlyList<ReadingWarning> Warnings);

public static class ReadingCheck
{
    public const decimal HighMultiple = 2.5m;

    public const int MinimumHistory = 3;

    public const int HistoryWindow = 12;

    public const decimal RolloverStart = 0.95m;

    public static decimal? Modulus(int? registerDigits)
    {
        if (registerDigits is null or < 1 or > 9)
            return null;

        decimal modulus = 1;
        for (var i = 0; i < registerDigits.Value; i++)
            modulus *= 10;
        return modulus;
    }

    public static bool IsRollover(decimal previous, decimal next, int? registerDigits)
    {
        var modulus = Modulus(registerDigits);
        return modulus is not null && next < previous && previous >= modulus.Value * RolloverStart;
    }

    public static decimal? Usage(decimal previous, decimal next, int? registerDigits)
    {
        if (next >= previous)
            return next - previous;

        var modulus = Modulus(registerDigits);
        if (modulus is null || !IsRollover(previous, next, registerDigits))
            return null;

        return modulus.Value - previous + next;
    }

    public static List<decimal> Usages(IEnumerable<ReadingPoint> ordered, int? registerDigits)
    {
        decimal? previous = null;
        var usages = new List<decimal>();
        foreach (var point in ordered)
        {
            var reset = point.ReadType.Equals("initial", StringComparison.OrdinalIgnoreCase);
            var usable = point.Status.Equals("valid", StringComparison.OrdinalIgnoreCase);
            if (!usable && !reset)
                continue;

            if (previous is null || reset)
            {
                previous = point.Register;
                continue;
            }

            if (Usage(previous.Value, point.Register, registerDigits) is { } usage)
                usages.Add(usage);

            previous = point.Register;
        }

        return usages;
    }

    public static decimal? RecentHigh(IReadOnlyList<decimal> usages)
    {
        if (usages.Count < MinimumHistory)
            return null;

        var start = Math.Max(0, usages.Count - HistoryWindow);
        decimal high = usages[start];
        for (var i = start + 1; i < usages.Count; i++)
        {
            if (usages[i] > high)
                high = usages[i];
        }

        return high;
    }

    public static ReadingAssessment Assess(
        decimal register,
        decimal? lastRegister,
        int? registerDigits,
        IReadOnlyList<decimal> usages)
    {
        var recentHigh = RecentHigh(usages);
        if (lastRegister is not { } last)
            return new ReadingAssessment(null, false, recentHigh, []);

        if (register < last && !IsRollover(last, register, registerDigits))
        {
            return new ReadingAssessment(
                null,
                false,
                recentHigh,
                [new ReadingWarning("lower", $"Lower than the last reading of {Format(last)}.")]);
        }

        var rollover = register < last;
        var usage = Usage(last, register, registerDigits);
        var warnings = new List<ReadingWarning>();
        if (usage is { } amount && recentHigh is { } high && amount > high * HighMultiple)
        {
            warnings.Add(new ReadingWarning(
                "high",
                $"Usage of {Format(amount)} is much higher than the recent high of {Format(high)}."));
        }

        return new ReadingAssessment(usage, rollover, recentHigh, warnings);
    }

    public static string Format(decimal value)
    {
        var whole = decimal.Truncate(value) == value;
        return value.ToString(whole ? "#,##0" : "#,##0.####", CultureInfo.InvariantCulture);
    }
}
