# Skaner Automatyzacji (automation-discovery)

Konsolowy agent discovery w .NET 8 — prowadzi po polsku adaptacyjny wywiad o procesach firmy, strukturalnie notuje wykryte procesy (tool use) i generuje raport „Mapa Automatyzacji” (PDF) wraz z dokładnym kosztem sesji. Projekt budowany publicznie: cel biznesowy (akcelerator sprzedaży audytów AI) + edukacyjny (praktyczne opanowanie Claude API w C#: streaming, tool use, structured outputs, prompt caching, context management, koszty).

**Status:** Faza 1 — szkielet + streaming (w toku). Plan: [docs/plans/2026-07-07-faza-1-szkielet-streaming.md](docs/plans/2026-07-07-faza-1-szkielet-streaming.md)

## Uruchomienie

```bash
dotnet build
dotnet test
dotnet run --project src/DiscoveryAgent.Console
```

Klucz API (nigdy w repo — od Zadania 2 Fazy 1):

```bash
dotnet user-secrets set "Anthropic:ApiKey" "<klucz>" --project src/DiscoveryAgent.Console
```

albo zmienna środowiskowa `ANTHROPIC_API_KEY`.

## Dokumenty

- [PRD.md](PRD.md) — co budujemy
- [CLAUDE.md](CLAUDE.md) — jak pracujemy
- [PLAN-SKILLS-MCP.md](PLAN-SKILLS-MCP.md) — skills i MCP (Miesiąc 1–2)
- [docs/](docs/) — notatki „buduję publicznie”
