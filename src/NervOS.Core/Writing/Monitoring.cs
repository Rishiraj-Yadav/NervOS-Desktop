using System.Text;

namespace NervOS.Core.Writing;

public sealed record Limits(int Capacity = 4, int Seconds = 0, int DailyCalls = 0,
    decimal DailyUsd = 0, decimal MonthlyUsd = 0, decimal InputRate = 0, decimal OutputRate = 0,
    int WarnAt = 90, bool SavePower = false, bool PauseOnBattery = false)
{
    public bool Valid => Capacity is >= 1 and <= 4 && Seconds is >= 0 and <= 86400 &&
        DailyCalls is >= 0 and <= 1000000 && WarnAt is >= 0 and <= 100 &&
        new[] { DailyUsd, MonthlyUsd, InputRate, OutputRate }.All(x => x is >= 0 and <= 1000000) &&
        (DailyUsd + MonthlyUsd == 0 || Priced);
    public bool Priced => InputRate > 0 && OutputRate > 0;
    public decimal Estimate(long input, long output) => (input * InputRate + output * OutputRate) / 1000000m;

    public Failure Check(Review review, Usage today, Usage month)
    {
        if (DailyCalls > 0 && today.Calls >= DailyCalls) return Failure.CallLimit;
        if (review.Connection.Target.Local || DailyUsd + MonthlyUsd == 0) return Failure.None;
        if (!Priced) return Failure.Budget;
        // Conservative planning allowance in bytes, including a margin for message framing.
        var input = Encoding.UTF8.GetByteCount(review.Prompt) + Encoding.UTF8.GetByteCount(review.Text) + 256;
        var allowance = Estimate(input, Review.MaxOutputTokens);
        bool Blocks(decimal cap, Usage used) => cap > 0 && (used.UnknownCost > 0 || used.Usd + allowance > cap);
        return Blocks(DailyUsd, today) || Blocks(MonthlyUsd, month) ? Failure.Budget : Failure.None;
    }
}

public sealed record Tokens(int? Input, int? Output);
public sealed record Usage(DateOnly Day, string Agent, int Calls = 0, long Input = 0, long Output = 0,
    int MissingInput = 0, int MissingOutput = 0, decimal Usd = 0, int UnknownCost = 0)
{
    public Usage Start(bool local) => this with
    {
        Calls = Calls + 1,
        MissingInput = MissingInput + 1,
        MissingOutput = MissingOutput + 1,
        UnknownCost = UnknownCost + (local ? 0 : 1)
    };

    public Usage Finish(bool local, Limits rates, Tokens tokens)
    {
        var priced = !local && rates.Priced && tokens is { Input: >= 0, Output: >= 0 };
        return this with
        {
            Input = Input + (tokens.Input ?? 0),
            Output = Output + (tokens.Output ?? 0),
            MissingInput = MissingInput - (tokens.Input.HasValue ? 1 : 0),
            MissingOutput = MissingOutput - (tokens.Output.HasValue ? 1 : 0),
            UnknownCost = UnknownCost - (priced ? 1 : 0),
            Usd = Usd + (priced ? rates.Estimate(tokens.Input!.Value, tokens.Output!.Value) : 0)
        };
    }

    public static Usage Sum(IEnumerable<Usage> rows) => rows.Aggregate(new Usage(default, ""), (a, b) =>
        new(default, "", a.Calls + b.Calls, a.Input + b.Input, a.Output + b.Output,
            a.MissingInput + b.MissingInput, a.MissingOutput + b.MissingOutput, a.Usd + b.Usd, a.UnknownCost + b.UnknownCost));
}
