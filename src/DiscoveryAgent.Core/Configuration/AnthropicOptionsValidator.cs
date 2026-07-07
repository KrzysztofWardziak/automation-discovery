using Microsoft.Extensions.Options;

namespace DiscoveryAgent.Core.Configuration;

public sealed class AnthropicOptionsValidator : IValidateOptions<AnthropicOptions>
{
    public ValidateOptionsResult Validate(string? name, AnthropicOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            return ValidateOptionsResult.Fail(
                "Brak klucza API. Ustaw go przez: dotnet user-secrets set \"Anthropic:ApiKey\" \"<klucz>\" " +
                "--project src/DiscoveryAgent.Console — albo zmienną środowiskową ANTHROPIC_API_KEY.");
        }

        if (string.IsNullOrWhiteSpace(options.Model))
        {
            return ValidateOptionsResult.Fail("Brak nazwy modelu w konfiguracji (Anthropic:Model w appsettings.json).");
        }

        return ValidateOptionsResult.Success;
    }
}
