using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    private Usage Totals => Usage.Sum(session.Month(DateOnly.FromDateTime(DateTime.Now)));

    [Fact]
    public async Task DispatchRechecksLimitsAndKeepsTotalsAcrossHistoryDeletion()
    {
        await Connect();
        session.SetLimits(new(InputRate: 1, OutputRate: 2));
        var first = Submit("one");
        var sent = await cloud.Next();
        var next = Submit("two");
        session.SetLimits(new(DailyCalls: 1, InputRate: 10, OutputRate: 20));
        sent.Response.SetResult(new(Failure.None, "done", usage: new(1000, 500)));
        var reply = await first;
        Assert.Equal(Failure.CallLimit, (await next).Failure);
        session.Delete(reply.TaskId!.Value, true, true);
        Assert.Equal(.002m, Totals.Usd);
        Assert.Equal(0, Totals.UnknownCost);
        Assert.Equal(1, Totals.Calls);
        Assert.Equal(session.Limits(), store.Limits());
        Assert.Equal(Failure.CallLimit, (await Submit("third")).Failure);
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task UnknownCostsAndInsufficientAllowanceStopCloudBeforeSend()
    {
        await Connect();
        Assert.Throws<ArgumentException>(() => session.SetLimits(new(MonthlyUsd: 2)));
        session.SetLimits(new(InputRate: 1, OutputRate: 1, DailyUsd: .001m));
        Assert.Equal(Failure.Budget, (await Submit("test")).Failure);
        Assert.Equal(0, Totals.Calls);
        session.SetLimits(new(InputRate: 1, OutputRate: 1, MonthlyUsd: 10));
        var first = Submit("one");
        (await cloud.Next()).Finish();
        Assert.Equal(Failure.None, (await first).Failure);
        Assert.Equal(1, Totals.UnknownCost);
        Assert.Equal(Failure.Budget, (await Submit("two")).Failure);
        Assert.Equal(1, cloud.Submissions);
    }

    [Fact]
    public async Task PausedQueueAllowsOtherAgentsAndCancellationWithoutSpend()
    {
        await Connect();
        var key = Template.Writing.Describe().Name;
        session.SetLimits(new(Capacity: 2));
        session.Tasks.PauseAgent(key, true);
        var waiting = Submit("wait");
        var profile = session.Agents.SaveProfile(null, "Notes", "", "Summarize", Model);
        var next = Submit("ready", profile);
        var sent = await cloud.Next();
        Assert.Equal("ready", sent.Input);
        Assert.Equal(Failure.QueueFull, (await Submit("extra")).Failure);
        session.Tasks.Cancel(session.History().Single(t => t.Stage == Stage.Queued).Id);
        Assert.Equal(Failure.Cancelled, (await waiting).Failure);
        sent.Finish();
        await next;
        Assert.Equal(1, Totals.Calls);
        var resume = Submit("next");
        session.Tasks.PauseAgent(key, false);
        (await cloud.Next()).Finish();
        Assert.Equal(Failure.None, (await resume).Failure);
        Assert.Equal(1, cloud.Peak);
    }

    [Fact]
    public async Task GamingOnlyHoldsSelectedAgentsUntilGameEnds()
    {
        var game = 1;
        var engine = new NervOS.Application.Engine.AgentEngine(store,
            new NervOS.Infrastructure.Security.WindowsCredentials(root), cloud, gaming: () => Volatile.Read(ref game) == 1);
        engine.Restore();
        Assert.Equal(Failure.None, await engine.Models.ConnectAsync(Model, "synthetic", false, default));
        engine.Tasks.HoldForGames(Template.Writing.Describe().Name, true);
        var review = engine.Tasks.Prepare("later")!;
        var held = engine.Tasks.SubmitAsync(review, review.Text, true);
        await Task.Delay(200);
        Assert.Equal(0, cloud.Submissions);
        var other = engine.Tasks.Prepare("now", template: Template.Study)!;
        var active = engine.Tasks.SubmitAsync(other, other.Text, true);
        var sent = await cloud.Next();
        Assert.Equal("now", sent.Input);
        sent.Finish();
        await active;
        Volatile.Write(ref game, 0);
        (await cloud.Next()).Finish();
        Assert.Equal(Failure.None, (await held).Failure);
    }

    [Fact]
    public async Task DeadlineDiscardsLateOutputAndDoesNotRetry()
    {
        await Connect();
        session.SetLimits(new(Seconds: 1));
        var task = Submit("deadline");
        var call = await cloud.Next();
        await Task.Delay(TimeSpan.FromSeconds(1.3));
        Assert.True(call.Token.IsCancellationRequested);
        call.Finish();
        Assert.Equal(Failure.Timeout, (await task).Failure);
        Assert.False(Assert.Single(session.History()).HasResult);
        Assert.Equal(1, cloud.Submissions);
        Assert.Equal(1, Totals.UnknownCost);
    }
}
