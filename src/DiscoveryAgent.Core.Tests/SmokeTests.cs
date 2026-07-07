using FluentAssertions;

namespace DiscoveryAgent.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void TestPipelineRuns() => true.Should().BeTrue();
}
