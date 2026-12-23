using NervOS.Core.Writing;

namespace NervOS.Core.Agents;

public enum ProfileIcon { Person, Pencil, Book, Document, Star, Calendar }

[Flags]
public enum BlockedTools { None = 0, Statistics = 1, FileDetails = 2, Extract = 4, External = 8 }

public readonly record struct AgentOptions(ProfileIcon Icon = default, BlockedTools Blocked = default,
    int DailyCalls = 0, int Seconds = 0, decimal DailyUsd = 0, decimal MonthlyUsd = 0)
{
    public bool Valid => Enum.IsDefined(Icon) && (int)Blocked is >= 0 and <= 15 &&
        DailyCalls is >= 0 and <= 1000000 && Seconds is >= 0 and <= 86400 &&
        ValidAmount(DailyUsd) && ValidAmount(MonthlyUsd);

    private static bool ValidAmount(decimal amount) =>
        amount is >= 0 and <= 1000000 && decimal.Round(amount, 6) == amount;

    public int Deadline(int shared) => Seconds == 0 ? shared : shared == 0 ? Seconds : Math.Min(shared, Seconds);

    public Failure Check(Review review, Limits shared, Usage today, Usage month)
    {
        if (!Valid) return Failure.Stale;
        var limits = shared with { DailyCalls = DailyCalls, DailyUsd = DailyUsd, MonthlyUsd = MonthlyUsd };
        return limits.Check(review, today, month);
    }
}
