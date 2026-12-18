using DocumentIntelligence.Infrastructure.Health;
using DocumentIntelligence.Infrastructure.Messaging;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DocumentIntelligence.UnitTests.Infrastructure.Health;

public sealed class ProcessingQueueHealthCheckTests
{
    [Fact]
    public async Task Not_ready_until_the_consumer_receives()
    {
        var state = new ProcessingQueueState();

        var result = await Check(state);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task Ready_while_the_consumer_receives_and_not_after_it_stops()
    {
        var state = new ProcessingQueueState();

        state.Started();
        Assert.Equal(HealthStatus.Healthy, (await Check(state)).Status);

        state.Stopped();
        Assert.Equal(HealthStatus.Unhealthy, (await Check(state)).Status);
    }

    private static Task<HealthCheckResult> Check(ProcessingQueueState state)
    {
        var check = new ProcessingQueueHealthCheck(state);
        var context = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(HealthCheckNames.ProcessingQueue, check, HealthStatus.Unhealthy, tags: null),
        };
        return check.CheckHealthAsync(context, TestContext.Current.CancellationToken);
    }
}
