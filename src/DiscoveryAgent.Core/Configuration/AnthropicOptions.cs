namespace DiscoveryAgent.Core.Configuration;

public sealed class AnthropicOptions
{
    public const string SectionName = "Anthropic";
    public const string ApiKeyEnvironmentVariable = "ANTHROPIC_API_KEY";

    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-sonnet-4-6";
    public int MaxTokens { get; set; } = 4096;
}
