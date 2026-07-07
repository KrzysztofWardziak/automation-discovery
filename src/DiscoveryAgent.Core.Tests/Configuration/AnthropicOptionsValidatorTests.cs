using DiscoveryAgent.Core.Configuration;
using FluentAssertions;

namespace DiscoveryAgent.Core.Tests.Configuration;

public class AnthropicOptionsValidatorTests
{
    private readonly AnthropicOptionsValidator _validator = new();

    [Fact]
    public void Validate_WithApiKeyAndModel_Succeeds()
    {
        var options = new AnthropicOptions { ApiKey = "sk-test" };

        _validator.Validate(null, options).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Validate_WithoutApiKey_FailsWithGuidance(string? apiKey)
    {
        var options = new AnthropicOptions { ApiKey = apiKey };

        var result = _validator.Validate(null, options);

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("ANTHROPIC_API_KEY");
    }

    [Fact]
    public void Validate_WithoutModel_Fails()
    {
        var options = new AnthropicOptions { ApiKey = "sk-test", Model = "" };

        _validator.Validate(null, options).Failed.Should().BeTrue();
    }
}
