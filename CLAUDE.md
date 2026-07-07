# CLAUDE.md — Skaner Automatyzacji (automation-discovery-dotnet)

Instrukcje dla Claude podczas pracy nad tym repozytorium. Czytaj razem z `PRD.md` — PRD definiuje CO budujemy, ten plik definiuje JAK pracujemy.

## Czym jest ten projekt

Konsolowy agent discovery w .NET 8 / C#. Prowadzi adaptacyjny wywiad z firmą (po polsku), strukturalnie notuje procesy przez tool use, generuje raport "Mapa Automatyzacji" (structured output → PDF) i loguje dokładny koszt każdej sesji. Jeden użytkownik: operator-ekspert. Zero multi-tenancy, zero logowania, zero hostingu.

Projekt ma DWA cele naraz — biznesowy (akcelerator sprzedaży audytów) i edukacyjny (nauka Claude API: streaming, tool use, structured outputs, prompt caching, context management, koszty). Przy każdej decyzji technicznej preferuj rozwiązanie, które **uczy wzorca API w czystej postaci**, nawet jeśli istnieje sprytniejszy skrót.

## Stack i wersje

- .NET 8, C# 12
- Oficjalne SDK Anthropic dla .NET (NuGet) — przed użyciem nowej funkcji SDK sprawdź aktualną dokumentację na https://docs.claude.com (docs map: https://docs.claude.com/en/docs_site_map.md); nie polegaj na pamięci co do nazw metod i parametrów
- Model domyślny: `claude-sonnet-4-6` (konfigurowalny w `appsettings.json`, nigdy hardkodowany)
- Spectre.Console — UI terminala (panele, tabele, spinner, live display)
- Microsoft.Extensions.Hosting / DependencyInjection / Configuration — DI i konfiguracja od pierwszego dnia
- xUnit + FluentAssertions — testy
- Render PDF: HTML template → PDF (biblioteka do wyboru przy implementacji F3; preferuj coś bez zależności od Chromium, jeśli jakość wystarczy)

## Struktura rozwiązania

```
src/
  DiscoveryAgent.Console/        # entry point, pętla rozmowy, komendy operatora, UI terminala
  DiscoveryAgent.Core/           # domena: sesja, procesy, metodologia, orkiestracja rozmowy
    Conversation/                # klient API, streaming, historia, trimming
    Tools/                       # definicje narzędzi (RecordProcess, FlagAutomationCandidate, RequestFollowUp) + handlery
    Session/                     # stan sesji, serializacja, zapis/wznowienie
    Costs/                       # CostCalculator, cennik, log kosztów
    Reporting/                   # schemat raportu, walidacja, generowanie JSON → HTML → PDF
  DiscoveryAgent.Core.Tests/
prompts/
  system-interview.md            # metodologia wywiadu (PL) — źródło prawdy, ładowane do system promptu
  report-generation.md           # instrukcja generowania raportu (structured output)
sessions/                        # runtime output (gitignore)
docs/                            # notatki "buduję publicznie", zrzuty kosztów
PRD.md
CLAUDE.md
```

## Konwencje kodu

- Standardy Microsoft C#: PascalCase (publiczne), camelCase (parametry/lokalne), nullable reference types włączone, `async`/`await` wszędzie gdzie IO
- Kod, nazwy, commity: **angielski**. UI konsoli, prompty, raport: **polski**
- Minimalne komentarze — kod ma być samoopisujący; komentarz tylko tam, gdzie decyzja jest nieoczywista (np. dlaczego trimming działa tak, a nie inaczej)
- Rekordy dla DTO i modeli raportu; klasy tylko tam, gdzie jest zachowanie
- Jedna odpowiedzialność per klasa; serwisy przez interfejsy, rejestrowane w DI
- Commity: Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`), małe, jeden temat — rytm to 1 commit/dzień, więc każdy commit ma opowiadać krok historii

## Twarde zasady projektu (nie do negocjacji)

1. **Klucz API nigdy w repo.** `dotnet user-secrets` lokalnie, zmienna środowiskowa `ANTHROPIC_API_KEY` jako fallback. Sprawdzaj przy starcie i failuj z czytelnym komunikatem.
2. **Zero halucynowanych liczb w raporcie.** Każda wartość w `estimatedSavings` musi wynikać z `declaredInputs` i mieć jawne `assumptions`. Jeśli brakuje danych — `requiresFollowUp: true`, nie zgadujemy. Walidator schematu ma to egzekwować.
3. **Koszt jest obywatelem pierwszej kategorii.** Każde wywołanie API przechodzi przez `CostCalculator` (input/output/cache write/cache read). Bez wyjątków, także w testach integracyjnych.
4. **Stan sesji poza kontekstem rozmowy.** Wykryte procesy żyją w obiekcie sesji (JSON na dysku po każdej turze), nie w historii wiadomości. Historia jest przycinana; sesja musi być w pełni odtwarzalna z pliku.
5. **Prompty w plikach, nie w kodzie.** `prompts/*.md` to źródło prawdy; kod tylko je ładuje i skleja. Zmiana metodologii wywiadu = zmiana pliku, nie rekompilacja logiki.
6. **Dane klienta zostają lokalnie.** Żadnej telemetrii, żadnych zewnętrznych wywołań poza API Anthropic. Katalog `sessions/` w `.gitignore`.

## Wzorce Claude API — jak implementować

- **Streaming:** zawsze streamuj odpowiedzi wywiadu do konsoli (Spectre live display). Obsłuż eventy delta tekstu i tool use w jednym strumieniu.
- **Prompt caching:** system prompt (metodologia + definicje narzędzi) oznaczaj do cache. Loguj cache hit/miss w CostCalculator — różnica kosztów to materiał na content.
- **Tool use:** definicje narzędzi z precyzyjnymi opisami PO POLSKU (model rozmawia po polsku — opisy pól w języku rozmowy działają lepiej dla tego use case'u); handlery czyste, testowalne, bez logiki UI.
- **Structured outputs:** raport generuj wymuszając ścisły JSON zgodny ze schematem z PRD §F3. Waliduj po stronie C# (deserializacja do rekordów + walidator); przy błędzie walidacji jedna próba naprawcza z komunikatem o błędzie, potem fail z zapisem surowej odpowiedzi do `sessions/`.
- **Context management:** limit tokenów historii w konfiguracji; po przekroczeniu starsze tury zastępuj streszczeniem generowanym tanio (rozważ `claude-haiku-4-5` do streszczeń — decyzja przy implementacji F5, z pomiarem kosztu obu wariantów).
- **Retry:** wywołania API opakowane w retry z exponential backoff (429/5xx). Sesja zapisana po każdej turze, więc awaria nie gubi rozmowy.

## Komendy

```bash
dotnet build
dotnet test
dotnet run --project src/DiscoveryAgent.Console            # nowa sesja
dotnet run --project src/DiscoveryAgent.Console -- --resume sessions/<plik>.json
```

Komendy operatora w trakcie sesji: `/raport`, `/pomiń`, `/notatka <tekst>`, `/koszt`, `/wznow <plik>`.

## Plan pracy (fazy = tygodnie z PRD §9)

Pracujemy fazami, w tej kolejności, bez wyprzedzania:
1. **Faza 1 — szkielet + streaming.** DoD: rozmowa turowa ze streamowaną odpowiedzią w konsoli, klucz z user-secrets, DI działa.
2. **Faza 2 — metodologia + caching + koszty.** DoD: pełny wywiad testowy z promptem z `prompts/system-interview.md`, widoczna oszczędność cache w logu kosztów.
3. **Faza 3 — tool use + sesja.** DoD: procesy notują się na żywo w panelu, sesja zapisuje się po każdej turze i daje się wznowić.
4. **Faza 4 — raport.** DoD: `/raport` produkuje zwalidowany JSON i PDF z rozmowy testowej.
5. **Faza 5 — szlif.** DoD: retry, testy zielone, README z realnymi liczbami kosztów, sesja generalna.

W każdej fazie: najpierw najprostsza działająca wersja, potem refaktor. Nie implementuj funkcji z późniejszych faz "przy okazji". Jeśli zadanie użytkownika wykracza poza bieżącą fazę — zasygnalizuj to zamiast po cichu rozszerzać zakres.

## Definition of Done (każdy commit)

- `dotnet build` bez warningów, `dotnet test` zielone
- Nowa logika w Core ma test (minimum: CostCalculator, serializacja sesji, walidacja raportu)
- Żadnych sekretów w diffie
- Jeśli commit zamyka fazę: krótka notatka do `docs/` (co działa, ile kosztowało w tokenach/PLN — surowiec pod piątkowy post)

## Skills i MCP

Szczegóły w `PLAN-SKILLS-MCP.md`. Skrót zasad obowiązujących w tym repo:

- **Skills dev-time** żyją w `.claude/skills/` (`interview-methodology`, `report-standards`, `dotnet-anthropic-patterns`). Powstają od Fazy 2. Gdy zmienia się metodologia wywiadu, aktualizuj RAZEM: `prompts/system-interview.md` i skill `interview-methodology` — to ta sama wiedza w dwóch opakowaniach, rozjazd = bug.
- **`dotnet-anthropic-patterns` rośnie przyrostowo:** po opanowaniu każdego wzorca API (streaming, caching, tool use, structured outputs...) dopisz go do skilla. To publiczny artefakt, nie notatnik prywatny — pisz tak, żeby obcy dev skorzystał.
- **Skills runtime (API, parametr `container` + code execution)** — dopiero v1.1 (po Fazie 4) i WYŁĄCZNIE na danych syntetycznych. Agent Skills w API nie są objęte ZDR — prawdziwe dane klientów nie wchodzą do code execution bez świadomej decyzji operatora.
- **MCP (`discovery-hub`)** to Miesiąc 2 — nie zaczynaj żadnych elementów serwera MCP podczas Faz 1–5, nawet "przy okazji". Jedyny dozwolony ukłon w stronę Miesiąca 2: projektuj serializację sesji tak, by migracja JSON→SQL była prosta (płaskie rekordy, jawne ID, bez zagnieżdżonych cykli).

## Czego NIE robić

- Nie dodawaj UI webowego, Angulara, hostingu, bazy danych — v1 to konsola + pliki (PRD §4)
- Nie twórz abstrakcji "na przyszłość" (multi-model, multi-tenant) — jeden model, jeden użytkownik
- Nie wstawiaj przykładowych liczb ROI do promptów ani template'u raportu
- Nie zgaduj API SDK z pamięci — sprawdź dokumentację, wersje NuGet potrafiły się zmieniać
