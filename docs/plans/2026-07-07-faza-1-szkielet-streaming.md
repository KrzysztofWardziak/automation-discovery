# Plan implementacji — Faza 1: szkielet + streaming

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Cel:** Turowa rozmowa z Claude w konsoli ze streamowaną odpowiedzią token po tokenie, klucz z user-secrets, DI od pierwszego dnia (DoD Fazy 1 z PRD §9).

**Architektura:** `DiscoveryAgent.Console` (entry point, pętla rozmowy, UI terminala) → `DiscoveryAgent.Core` (klient API i historia w `Conversation/`, konfiguracja w `Configuration/`) + `DiscoveryAgent.Core.Tests`. Historia rozmowy żyje w pamięci — trimming to Faza 5, zapis sesji na dysk to Faza 3.

**Stack:** .NET 8, C# 12, oficjalne SDK `Anthropic` (NuGet), Microsoft.Extensions.Hosting/Options, Spectre.Console, xUnit + FluentAssertions **7.x** (wersja 8.x zmieniła licencję na płatną komercyjnie — pinujemy 7).

## Ograniczenia globalne (obowiązują w każdym zadaniu)

- `dotnet build` bez warningów (`TreatWarningsAsErrors=true`), `dotnet test` zielone przed każdym commitem.
- Klucz API nigdy w repo: user-secrets `Anthropic:ApiKey`, fallback env `ANTHROPIC_API_KEY`; brak klucza = czytelny polski komunikat i exit code 1.
- Model nigdy hardkodowany: `appsettings.json` → `Anthropic:Model` = `claude-sonnet-4-6`.
- Kod, nazwy, commity: angielski (Conventional Commits). UI konsoli: polski.
- Zero funkcji z późniejszych faz: bez tool use, cachingu, CostCalculatora, zapisu sesji, raportu, retry. Jedyny ukłon w stronę Fazy 2: logujemy surowe liczby tokenów z eventu `message_delta`.
- Nazwy typów SDK zweryfikowane w dokumentacji na 2026-07-07: `AnthropicClient`, `Anthropic.Models.Messages.{MessageCreateParams, MessageParam, Role, TextBlock, RawMessageStreamEvent}`, `client.Messages.Create(...)` / `client.Messages.CreateStreaming(...)`, `TryPickContentBlockDelta` / `TryPickText` / `TryPickDelta`. Jeśli kompilator odrzuci nazwę składowej — poprawiamy wg błędu kompilatora, nie zgadujemy dalej.
- Rytm: 1 zadanie = 1 commit = 1 dzień (60–90 min).
- Zadania 3–6 wykonują prawdziwe wywołania API (koszt: grosze; model Sonnet 4.6).

---

### Zadanie 1: Szkielet solution

**Pliki:**
- Utwórz: `DiscoveryAgent.sln`, `src/DiscoveryAgent.Console/` (console), `src/DiscoveryAgent.Core/` (classlib), `src/DiscoveryAgent.Core.Tests/` (xunit)
- Utwórz: `Directory.Build.props`, `.gitignore`, `.editorconfig`, `README.md`
- Test: `src/DiscoveryAgent.Core.Tests/SmokeTests.cs`

**Interfejsy:** brak — zadanie tworzy strukturę, na której budują wszystkie kolejne.

- [ ] **Krok 1: Wygeneruj solution i projekty**

```bash
dotnet new sln -n DiscoveryAgent
dotnet new console -n DiscoveryAgent.Console -o src/DiscoveryAgent.Console -f net8.0
dotnet new classlib  -n DiscoveryAgent.Core -o src/DiscoveryAgent.Core -f net8.0
dotnet new xunit    -n DiscoveryAgent.Core.Tests -o src/DiscoveryAgent.Core.Tests -f net8.0
dotnet sln add src/DiscoveryAgent.Console src/DiscoveryAgent.Core src/DiscoveryAgent.Core.Tests
dotnet add src/DiscoveryAgent.Console reference src/DiscoveryAgent.Core
dotnet add src/DiscoveryAgent.Core.Tests reference src/DiscoveryAgent.Core
dotnet add src/DiscoveryAgent.Core.Tests package FluentAssertions --version 7.2.0
rm src/DiscoveryAgent.Core/Class1.cs src/DiscoveryAgent.Core.Tests/UnitTest1.cs
dotnet new gitignore
```

- [ ] **Krok 2: `Directory.Build.props` (wspólne ustawienia jakości)**

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

- [ ] **Krok 3: Dopisz do `.gitignore` katalog runtime**

```
# Runtime output — dane klientów zostają lokalnie (CLAUDE.md, zasada 6)
sessions/
```

- [ ] **Krok 4: `SmokeTests.cs` — weryfikacja pipeline'u testowego**

```csharp
using FluentAssertions;

namespace DiscoveryAgent.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void TestPipelineRuns() => true.Should().BeTrue();
}
```

(Placeholder — do usunięcia w Zadaniu 2, gdy pojawią się pierwsze prawdziwe testy.)

- [ ] **Krok 5: `README.md` stub + `.editorconfig`** — README: czym jest projekt (2 zdania), status "Faza 1 w toku", komendy `dotnet build/test/run`, instrukcja klucza API, odsyłacze do PRD.md/CLAUDE.md.

- [ ] **Krok 6: Weryfikacja**

Uruchom: `dotnet build && dotnet test`
Oczekiwane: build bez warningów, 1 test zielony.

- [ ] **Krok 7: Commit**

```bash
git add -A
git commit -m "chore: scaffold solution with Console, Core and Tests projects"
```

---

### Zadanie 2: Generic Host + DI + konfiguracja z user-secrets

**Pliki:**
- Utwórz: `src/DiscoveryAgent.Core/Configuration/AnthropicOptions.cs`
- Utwórz: `src/DiscoveryAgent.Core/Configuration/AnthropicOptionsValidator.cs`
- Utwórz: `src/DiscoveryAgent.Console/appsettings.json`
- Zmień: `src/DiscoveryAgent.Console/Program.cs`, `src/DiscoveryAgent.Console/DiscoveryAgent.Console.csproj`
- Test: `src/DiscoveryAgent.Core.Tests/Configuration/AnthropicOptionsValidatorTests.cs` (usuń `SmokeTests.cs`)

**Interfejsy:**
- Produkuje: `AnthropicOptions { string? ApiKey; string Model; int MaxTokens }` z `const string SectionName = "Anthropic"` — konsumowane przez wszystkie kolejne zadania.

- [ ] **Krok 1: Pakiety**

```bash
dotnet add src/DiscoveryAgent.Console package Microsoft.Extensions.Hosting
dotnet add src/DiscoveryAgent.Core package Microsoft.Extensions.Options
dotnet user-secrets init --project src/DiscoveryAgent.Console
```

- [ ] **Krok 2: Napisz failujące testy walidatora**

```csharp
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
```

- [ ] **Krok 3: Uruchom testy — mają NIE kompilować się** (`error CS0246: AnthropicOptions not found`). To jest "red".

- [ ] **Krok 4: Implementacja opcji i walidatora**

`AnthropicOptions.cs`:

```csharp
namespace DiscoveryAgent.Core.Configuration;

public sealed class AnthropicOptions
{
    public const string SectionName = "Anthropic";
    public const string ApiKeyEnvironmentVariable = "ANTHROPIC_API_KEY";

    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-sonnet-4-6";
    public int MaxTokens { get; set; } = 4096;
}
```

`AnthropicOptionsValidator.cs`:

```csharp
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
```

- [ ] **Krok 5: Uruchom testy — zielone.**

- [ ] **Krok 6: `appsettings.json` + kopiowanie do outputu**

```json
{
  "Anthropic": {
    "Model": "claude-sonnet-4-6",
    "MaxTokens": 4096
  }
}
```

W `DiscoveryAgent.Console.csproj`:

```xml
<ItemGroup>
  <None Update="appsettings.json" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

- [ ] **Krok 7: `Program.cs` — host, bindowanie, walidacja przy starcie**

```csharp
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
```

- [ ] **Krok 8: Weryfikacja ręczna**

Uruchom: `dotnet run --project src/DiscoveryAgent.Console` **bez** ustawionego klucza → polski komunikat o braku klucza, exit code 1. Potem `dotnet user-secrets set "Anthropic:ApiKey" "<klucz>" --project src/DiscoveryAgent.Console` → "Konfiguracja OK. Model: claude-sonnet-4-6".

- [ ] **Krok 9: `dotnet build && dotnet test` → zielone. Commit**

```bash
git add -A
git commit -m "feat: add generic host with configuration and api key validation"
```

---

### Zadanie 3: SDK Anthropic — pierwsze (nie-streamowane) wywołanie

Najprostsza działająca wersja przed streamingiem: jeden dzień na poznanie kształtu request/response SDK.

**Pliki:**
- Utwórz: `src/DiscoveryAgent.Core/Conversation/IConversationClient.cs`
- Utwórz: `src/DiscoveryAgent.Core/Conversation/AnthropicConversationClient.cs`
- Zmień: `src/DiscoveryAgent.Console/Program.cs`

**Interfejsy:**
- Produkuje: `IConversationClient.SendAsync(string, CancellationToken) → Task<string>` (sygnatura ewoluuje w Zadaniach 4 i 5 — to celowe).

- [ ] **Krok 1: `dotnet add src/DiscoveryAgent.Core package Anthropic`** (oficjalne SDK; przed użyciem sprawdź changelog wersji na NuGet).

- [ ] **Krok 2: Interfejs**

```csharp
namespace DiscoveryAgent.Core.Conversation;

public interface IConversationClient
{
    Task<string> SendAsync(string userMessage, CancellationToken cancellationToken = default);
}
```

- [ ] **Krok 3: Implementacja**

```csharp
using Anthropic;
using Anthropic.Models.Messages;
using DiscoveryAgent.Core.Configuration;
using Microsoft.Extensions.Options;

namespace DiscoveryAgent.Core.Conversation;

public sealed class AnthropicConversationClient(
    AnthropicClient client,
    IOptions<AnthropicOptions> options) : IConversationClient
{
    private readonly AnthropicOptions _options = options.Value;

    public async Task<string> SendAsync(string userMessage, CancellationToken cancellationToken = default)
    {
        var response = await client.Messages.Create(new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = _options.MaxTokens,
            Messages = [new() { Role = Role.User, Content = userMessage }],
        });

        return string.Concat(response.Content
            .Select(block => block.Value)
            .OfType<TextBlock>()
            .Select(text => text.Text));
    }
}
```

(Jeśli `Model = _options.Model` nie skompiluje się przez typ unii — kompilator wskaże właściwą konwersję; nie zgaduj, czytaj błąd.)

- [ ] **Krok 4: Rejestracja w DI (`Program.cs`)**

```csharp
builder.Services.AddSingleton(provider =>
{
    var anthropicOptions = provider.GetRequiredService<IOptions<AnthropicOptions>>().Value;
    return new AnthropicClient { ApiKey = anthropicOptions.ApiKey };
});
builder.Services.AddSingleton<IConversationClient, AnthropicConversationClient>();
```

Oraz w miejscu "Konfiguracja OK":

```csharp
var conversation = host.Services.GetRequiredService<IConversationClient>();
Console.Write("Ty: ");
var input = Console.ReadLine();
if (!string.IsNullOrWhiteSpace(input))
{
    var reply = await conversation.SendAsync(input);
    Console.WriteLine($"Claude: {reply}");
}
```

- [ ] **Krok 5: Weryfikacja ręczna** — `dotnet run --project src/DiscoveryAgent.Console`, wpisz "Przedstaw się w jednym zdaniu." → pełna odpowiedź drukowana naraz. Brak testu jednostkowego w tym zadaniu (integracja z API; logika czysta pojawia się w Zadaniu 5).

- [ ] **Krok 6: `dotnet build && dotnet test` → zielone. Commit**

```bash
git add -A
git commit -m "feat: connect anthropic sdk with a single message call"
```

---

### Zadanie 4: Streaming odpowiedzi token po tokenie

**Pliki:**
- Zmień: `IConversationClient.cs`, `AnthropicConversationClient.cs`, `Program.cs`

**Interfejsy:**
- Produkuje: `IConversationClient.StreamAsync(string, CancellationToken) → IAsyncEnumerable<string>` (delty tekstu). Zastępuje `SendAsync`.

- [ ] **Krok 1: `dotnet add src/DiscoveryAgent.Core package Microsoft.Extensions.Logging.Abstractions`**

- [ ] **Krok 2: Nowy interfejs**

```csharp
namespace DiscoveryAgent.Core.Conversation;

public interface IConversationClient
{
    IAsyncEnumerable<string> StreamAsync(string userMessage, CancellationToken cancellationToken = default);
}
```

- [ ] **Krok 3: Implementacja streamingu**

```csharp
using System.Runtime.CompilerServices;
using Anthropic;
using Anthropic.Models.Messages;
using DiscoveryAgent.Core.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DiscoveryAgent.Core.Conversation;

public sealed class AnthropicConversationClient(
    AnthropicClient client,
    IOptions<AnthropicOptions> options,
    ILogger<AnthropicConversationClient> logger) : IConversationClient
{
    private readonly AnthropicOptions _options = options.Value;

    public async IAsyncEnumerable<string> StreamAsync(
        string userMessage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var parameters = new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = _options.MaxTokens,
            Messages = [new() { Role = Role.User, Content = userMessage }],
        };

        await foreach (var streamEvent in client.Messages.CreateStreaming(parameters)
                           .WithCancellation(cancellationToken))
        {
            if (streamEvent.TryPickContentBlockDelta(out var deltaEvent) &&
                deltaEvent.Delta.TryPickText(out var text))
            {
                yield return text.Text;
            }
            else if (streamEvent.TryPickDelta(out var messageDelta))
            {
                // Surowy log tokenów — zalążek pod CostCalculator (Faza 2)
                logger.LogInformation("Output tokens: {OutputTokens}", messageDelta.Usage.OutputTokens);
            }
        }
    }
}
```

- [ ] **Krok 4: Pętla w `Program.cs`**

```csharp
Console.Write("Claude: ");
await foreach (var chunk in conversation.StreamAsync(input))
{
    Console.Write(chunk);
}
Console.WriteLine();
```

- [ ] **Krok 5: Weryfikacja ręczna** — odpowiedź pojawia się przyrostowo (poproś o 3 zdania, żeby było widać). Log z liczbą output tokens na końcu tury.

- [ ] **Krok 6: `dotnet build && dotnet test` → zielone. Commit**

```bash
git add -A
git commit -m "feat: stream assistant response to console"
```

---

### Zadanie 5: Rozmowa wielo-turowa z historią w pamięci

**Pliki:**
- Utwórz: `src/DiscoveryAgent.Core/Conversation/ConversationHistory.cs`
- Zmień: `IConversationClient.cs`, `AnthropicConversationClient.cs`, `Program.cs`
- Test: `src/DiscoveryAgent.Core.Tests/Conversation/ConversationHistoryTests.cs`

**Interfejsy:**
- Produkuje: `ConversationHistory { AddUserMessage(string); AddAssistantMessage(string); IReadOnlyList<MessageParam> Messages }`
- Produkuje: `IConversationClient.StreamReplyAsync(ConversationHistory, CancellationToken) → IAsyncEnumerable<string>` (zastępuje `StreamAsync`).

- [ ] **Krok 1: Failujące testy historii**

```csharp
using Anthropic.Models.Messages;
using DiscoveryAgent.Core.Conversation;
using FluentAssertions;

namespace DiscoveryAgent.Core.Tests.Conversation;

public class ConversationHistoryTests
{
    [Fact]
    public void NewHistory_IsEmpty()
    {
        new ConversationHistory().Messages.Should().BeEmpty();
    }

    [Fact]
    public void Messages_PreserveOrderAndRoles()
    {
        var history = new ConversationHistory();

        history.AddUserMessage("pytanie");
        history.AddAssistantMessage("odpowiedź");
        history.AddUserMessage("doprecyzowanie");

        history.Messages.Should().HaveCount(3);
        history.Messages[0].Role.Should().Be(Role.User);
        history.Messages[1].Role.Should().Be(Role.Assistant);
        history.Messages[2].Role.Should().Be(Role.User);
    }
}
```

- [ ] **Krok 2: Uruchom — red (brak typu).**

- [ ] **Krok 3: Implementacja historii**

```csharp
using Anthropic.Models.Messages;

namespace DiscoveryAgent.Core.Conversation;

public sealed class ConversationHistory
{
    private readonly List<MessageParam> _messages = [];

    public IReadOnlyList<MessageParam> Messages => _messages;

    public void AddUserMessage(string content) =>
        _messages.Add(new MessageParam { Role = Role.User, Content = content });

    public void AddAssistantMessage(string content) =>
        _messages.Add(new MessageParam { Role = Role.Assistant, Content = content });
}
```

- [ ] **Krok 4: Uruchom testy — zielone.**

- [ ] **Krok 5: Klient przyjmuje historię** — w `IConversationClient` i implementacji zamień `StreamAsync(string ...)` na:

```csharp
IAsyncEnumerable<string> StreamReplyAsync(ConversationHistory history, CancellationToken cancellationToken = default);
```

W implementacji jedyna zmiana w parametrach żądania: `Messages = [.. history.Messages]`.

- [ ] **Krok 6: Pętla rozmowy w `Program.cs`**

```csharp
using System.Text;

var history = new ConversationHistory();
Console.WriteLine("Rozmowa z Claude. Zakończ komendą /koniec.");

while (true)
{
    Console.Write("\nTy: ");
    var input = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(input)) continue;
    if (input.Trim() == "/koniec") break;

    history.AddUserMessage(input);

    Console.Write("Claude: ");
    var reply = new StringBuilder();
    await foreach (var chunk in conversation.StreamReplyAsync(history))
    {
        Console.Write(chunk);
        reply.Append(chunk);
    }
    Console.WriteLine();

    history.AddAssistantMessage(reply.ToString());
}
```

- [ ] **Krok 7: Weryfikacja ręczna** — test pamięci kontekstu: "Mam na imię Kris" → "Jak mam na imię?" → model odpowiada "Kris". To jest DoD Fazy 1.

- [ ] **Krok 8: `dotnet build && dotnet test` → zielone. Commit**

```bash
git add -A
git commit -m "feat: multi-turn conversation with in-memory history"
```

---

### Zadanie 6: Spectre.Console UI + notatka zamykająca fazę

**Pliki:**
- Zmień: `src/DiscoveryAgent.Console/Program.cs`, `DiscoveryAgent.Console.csproj`
- Utwórz: `docs/faza-1.md`

- [ ] **Krok 1: `dotnet add src/DiscoveryAgent.Console package Spectre.Console`**

- [ ] **Krok 2: UI**

```csharp
using Spectre.Console;

AnsiConsole.Write(new Panel($"Model: {options.Model}\nMax tokens: {options.MaxTokens}\nZakończ: /koniec")
    .Header("Skaner Automatyzacji — Faza 1")
    .Border(BoxBorder.Rounded));
```

W pętli: `var input = AnsiConsole.Ask<string>("[bold green]Ty:[/]");` a delty streamu drukuj przez `AnsiConsole.Write(new Text(chunk));` — **nie** `Markup(chunk)`, bo odpowiedź modelu może zawierać `[` i wywali parser markupu. Po turze wypisz liczbę tokenów z logu jako szarą stopkę (`[grey]tokens out: ...[/]`) — wymaga zwrócenia usage z klienta albo pozostawienia w logu; wybierz prostsze, nie buduj abstrakcji pod Fazę 2.

- [ ] **Krok 3: `docs/faza-1.md`** — notatka "buduję publicznie" (wypełnij realnymi liczbami z sesji testowych): co działa (DoD Fazy 1), ile tur/tokenów kosztowały testy, czego nauczył streaming (eventy SSE → TryPick*), co dalej (Faza 2: metodologia + caching + koszty). Surowiec pod post LinkedIn "dzień 1, streaming".

- [ ] **Krok 4: Weryfikacja ręczna** — pełna rozmowa 4+ tur w panelu, `/koniec` kończy czysto.

- [ ] **Krok 5: `dotnet build && dotnet test` → zielone. Commit (zamyka fazę)**

```bash
git add -A
git commit -m "feat: add spectre console ui and close phase 1"
```

---

## Samokontrola po każdym zadaniu

1. `dotnet build` bez warningów, `dotnet test` zielone.
2. `git diff --cached` — żadnych sekretów, żadnych plików z `sessions/`.
3. Czy commit nie wnosi niczego z późniejszych faz?
