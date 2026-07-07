using DiscoveryAgent.Core.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

// ContentRoot = katalog binarki, żeby appsettings.json ładował się niezależnie od cwd
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});
builder.Configuration.AddUserSecrets<Program>();

builder.Services
    .AddOptions<AnthropicOptions>()
    .Bind(builder.Configuration.GetSection(AnthropicOptions.SectionName))
    .PostConfigure(options => options.ApiKey ??=
        Environment.GetEnvironmentVariable(AnthropicOptions.ApiKeyEnvironmentVariable));

builder.Services.AddSingleton<IValidateOptions<AnthropicOptions>, AnthropicOptionsValidator>();

using var host = builder.Build();

try
{
    var options = host.Services.GetRequiredService<IOptions<AnthropicOptions>>().Value;
    Console.WriteLine($"Konfiguracja OK. Model: {options.Model}");
}
catch (OptionsValidationException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

return 0;
