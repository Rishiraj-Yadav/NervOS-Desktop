using NervOS.Application.Engine;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using Xunit;

namespace NervOS.UnitTests;

public class ExecutionPolicyTests
{
    [Fact]
    public void OnlyTheSameEnabledProfileMayDispatchADocument()
    {
        var connection = new Connection(Guid.NewGuid(), Destination.Supported[0], false);
        var original = new AgentProfile(Guid.NewGuid(), "Reader", "", "Review", connection.Target, true, 1,
            DateTime.UtcNow, DateTime.UtcNow, true);
        var review = new Review(connection, "synthetic", original, sourceName: "sample.txt");
        Assert.True(ExecutionPolicy.AllowsDispatch(review, original));
        Assert.False(ExecutionPolicy.AllowsDispatch(review, null));
        Assert.False(ExecutionPolicy.AllowsDispatch(review, original with { Id = Guid.NewGuid() }));
        Assert.False(ExecutionPolicy.AllowsDispatch(review, original with { Enabled = false }));
        Assert.False(ExecutionPolicy.AllowsDispatch(review, original with { AllowDocuments = false }));
    }

    [Fact]
    public void LiveEventContractHasNoContentOrCredentials()
    {
        Assert.Equal([typeof(Guid), typeof(Stage?), typeof(Failure), typeof(int)],
            typeof(EngineEvent).GetProperties().Select(p => p.PropertyType));
    }

    [Fact]
    public void EveryOutcomeIsTerminalAndAllowedAfterDispatch()
    {
        foreach (var failure in Enum.GetValues<Failure>())
        {
            var stage = ExecutionPolicy.Outcome(failure);
            Assert.True(Transition.Allows(Stage.Running, stage));
            Assert.Equal(failure == Failure.None, stage == Stage.Completed);
            Assert.DoesNotContain(Enum.GetValues<Stage>(), next => Transition.Allows(stage, next));
        }
    }
}
