using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    [Fact]
    public async Task RegistryKeepsIdentityAndHistorySeparateFromReadiness()
    {
        var vm = new WritingViewModel(session);
        await vm.InitializeAsync();
        await vm.ConnectAsync("synthetic", false);
        var original = session.Agents.SaveProfile(null, "Original", "", "Write", Model);
        var removed = session.Agents.SaveProfile(null, "Reviewer", "", "Review", Model);
        var first = Submit("one", original);
        (await cloud.Next()).Response.SetResult(new(Failure.None, "Old result", usage: new(20, 10)));
        await first;
        var second = Submit("two", removed);
        (await cloud.Next()).Finish();
        await second;
        session.Agents.Remove(removed);
        var replacement = session.Agents.SaveProfile(null, "Reviewer", "", "New", Model);
        var renamed = session.Agents.SaveProfile(original, "Renamed", "", "Write", Model);
        var failed = Submit("three", renamed);
        (await cloud.Next()).Response.SetResult(new(Failure.Network));
        await failed;
        Assert.True(session.Tools.SetPermission(new ToolAgent(Template.Writing, renamed.Id, renamed.Version),
            ToolRegistry.Statistics, ToolPermission.Denied));
        await vm.Reload();
        var rows = vm.Managed().ToArray();
        Assert.Equal(6, rows.Length);
        Assert.Equal(vm.Choices.Select(WritingViewModel.Key), rows.Where(r => !r.Organizer).Select(r => r.Id));
        Assert.Null(vm.ResolveAgent(removed.Id.ToString()));
        Assert.Equal(2, vm.Cards("", 2, 4).Count());
        Assert.Single(rows, r => r.Organizer);
        Assert.Empty(rows.Single(r => r.Id == replacement.Id.ToString()).Tasks);
        var row = rows.Single(r => r.Id == original.Id.ToString());
        Assert.Equal("Renamed", row.Name);
        Assert.Equal("Ready", row.Readiness);
        Assert.Equal("Idle", row.State);
        Assert.Equal(Stage.Interrupted, row.Latest!.Stage);
        Assert.Equal(2, row.Today.Calls);
        Assert.Equal("Original", Assert.Single(row.Outputs).AgentName);
        Assert.Equal("Old result", session.ReadResult(row.Outputs[0].Id));
        Assert.Contains("Denied", row.Access);
        Assert.Equal(2, vm.Results.Count());
        Assert.Equal(3, cloud.Submissions);
        Assert.Equal(1, vm.AttentionCount);
        Assert.Equal(2, vm.CompletedToday);
        Assert.Equal("Last task interrupted", row.LastIssue);
        session.Models.Disconnect();
        Assert.Equal("Needs setup", vm.Managed().Single(r => r.Id == row.Id).Readiness);
        Assert.Equal(3, cloud.Submissions);
    }

    [Fact]
    public async Task HeldWorkHasAReasonAndNoDispatchPosition()
    {
        await Connect();
        session.Tasks.PauseAgent(AgentKeys.Writing, true);
        var held = Submit("wait");
        var profile = session.Agents.SaveProfile(null, "Runner", "", "Summarize", Model);
        var ready = Submit("run", profile);
        var running = await cloud.Next();
        var queued = Submit("third", profile);
        var rows = session.History();
        var first = rows.Single(e => e.InstanceKey == AgentKeys.Writing);
        Assert.Contains("Paused", first.Status);
        Assert.Equal(0, first.Position);
        Assert.Equal(1, rows.Single(e => e.AgentId == profile.Id && e.Stage == Stage.Queued).Position);
        session.Tasks.PauseAgent(AgentKeys.Writing, false);
        Assert.Equal(1, session.History().Single(e => e.Id == first.Id).Position);
        session.Tasks.Cancel(first.Id);
        Assert.Equal(Failure.Cancelled, (await held).Failure);
        running.Finish();
        await ready;
        (await cloud.Next()).Finish();
        await queued;
        Assert.Equal(2, cloud.Submissions);
    }
}
