# Plan: Skills i MCP — rozszerzenie projektu Skaner Automatyzacji

**Wersja:** 1.0 · **Data:** 2026-07-07 · Czytać razem z `PRD.md` i `CLAUDE.md`.
Ten dokument rozpisuje, jak Agent Skills i Model Context Protocol wchodzą do trylogii: **Miesiąc 1 (API patterns) → Miesiąc 2 (MCP) → Miesiąc 3 (agent + UI)**.

---

## Część I — Agent Skills

### 1. Czym są (stan na lipiec 2026, zweryfikowane w dokumentacji)

Skill = folder z plikiem `SKILL.md` (frontmatter YAML: `name` + `description`, potem instrukcje) plus opcjonalne skrypty, szablony i materiały referencyjne. Działa przez **progressive disclosure**: agent widzi w system promptcie tylko nazwę i opis każdego skilla, a pełną treść ładuje dopiero gdy jest potrzebna — kontekst nie puchnie. Format jest otwartym standardem (agentskills.io).

Skills działają w trzech miejscach i to definiuje nasze dwa poziomy użycia:
- **Claude Code** — skills w repo, ładowane podczas developmentu,
- **Claude.ai** — masz już swój ekosystem (reel-script, cost-log itd.),
- **Claude API** — skills wskazywane w parametrze `container` (do 8 per request), wymagają narzędzia code execution; beta flags: `skills-2025-10-02` + `code-execution-2025-08-25`. Custom skills wgrywa się przez Skills API. Uwaga: Agent Skills w API **nie są objęte ZDR** — dane wykonania podlegają standardowej retencji Anthropic (istotne przy danych klientów! → patrz §4).

### 2. Poziom 1 — Skills dla Claude Code (dev-time), Miesiąc 1

Cel: Claude Code pracujący nad repo ma **Twoją ekspertyzę zakodowaną w skills**, zamiast dostawać ją od nowa w każdym promptcie. To też ćwiczenie z autorstwa skills przed Miesiącem 2.

Struktura w repo:

```
.claude/skills/
  interview-methodology/
    SKILL.md              # metodologia wywiadu: obszary, reguły dopytywania,
                          # sygnały-wyzwalacze, zasada "nie zgaduj liczb"
    references/
      przykladowa-sesja.md  # anotowany zapis dobrej rozmowy discovery
  report-standards/
    SKILL.md              # standardy Mapy Automatyzacji: schemat JSON, zasada
                          # anty-halucynacyjna, macierz effort×impact, ton raportu
    assets/
      report-template.html  # szablon HTML raportu
  dotnet-anthropic-patterns/
    SKILL.md              # wzorce SDK .NET wypracowane w projekcie: streaming,
                          # caching, tool use, obsługa błędów — rośnie z projektem
```

**Kiedy powstają:** `interview-methodology` i `report-standards` w Tygodniu 2 (razem z system promptem — to ta sama wiedza, dwa opakowania). `dotnet-anthropic-patterns` przyrostowo: każdy opanowany wzorzec API → wpis w skillu. Pod koniec Miesiąca 1 ten skill to gotowy publiczny artefakt ("SKILL.md, który uczy Claude Code wzorców Anthropic SDK w C#" — nikt w Polsce czegoś takiego nie opublikował).

**Standardy autorstwa** (z engineeringowego posta Anthropic o skills):
- `description` decyduje o wszystkim — pisz z perspektywy "kiedy agent ma po to sięgnąć", testuj czy skill się wyzwala.
- Gdy SKILL.md puchnie → dziel na pliki referencyjne, ładowane na żądanie.
- Buduj od luki: najpierw obserwuj, gdzie Claude Code się myli przy pracy nad repo, potem pisz skill, który tę lukę łata. Nie pisz skills "na zapas".
- Skrypty w skillu: jasno oznaczaj, czy Claude ma je uruchamiać, czy czytać jako referencję.

### 3. Poziom 2 — Skills w API (runtime), eksperyment v1.1

Po zamknięciu Fazy 4 (raport działa lokalnie) robimy kontrolowany eksperyment: **generowanie PDF-a raportu przez pre-built skill `pdf` w API** zamiast lokalnego renderu HTML→PDF.

```
Request: model + container: { skills: [{ type: "anthropic", skill_id: "pdf" }] }
         + tools: [code_execution] + JSON raportu w prompcie
Response: file_id → pobranie przez Files API
```

Mierzymy i publikujemy:
| Kryterium | Lokalny render | Skill `pdf` w API |
|---|---|---|
| Koszt per raport (tokeny + code execution) | ~0 zł | zmierzyć |
| Jakość typografii/układu | zmierzyć | zmierzyć |
| Czas generowania | zmierzyć | zmierzyć |
| Kontrola nad szablonem | pełna | ograniczona |
| Dane klienta | lokalnie | kontener Anthropic, bez ZDR |

**Hipoteza:** lokalny render wygra dla produkcji (koszt + prywatność), ale eksperyment uczy całego mechanizmu container/code-execution/Files API i daje posta z liczbami ("Wygenerowałem ten sam raport dwoma metodami — oto rachunek"). Jeśli hipoteza się nie potwierdzi — tym lepszy content.

Drugi eksperyment runtime (opcjonalny, jeśli zostanie czas): wgranie `report-standards` jako **custom skill przez Skills API** i użycie go w generowaniu raportu — pełny cykl: autorstwo → upload → wersjonowanie → użycie w request.

### 4. Zasada prywatności dla poziomu 2

Eksperymenty runtime robimy **wyłącznie na danych testowych/syntetycznych** (fikcyjna firma). Prawdziwe sesje klientów nie przechodzą przez code execution do czasu świadomej decyzji — brak ZDR dla Agent Skills to informacja, która musi być w Twojej formułce o danych (PRD §F6), jeśli kiedyś włączysz to produkcyjnie.

---

## Część II — MCP (Miesiąc 2)

### 5. Decyzja: pivot z Northwind na dane discovery

Pierwotny plan Miesiąca 2 zakładał serwer MCP nad bazą Northwind. **Zmieniamy backend, zostawiamy wszystkie cele edukacyjne.** Serwer MCP (`discovery-hub`) serwuje dane z sesji Skanera: firmy, sesje, procesy, raporty. Uzasadnienie:
- Trylogia domyka się naturalnie: output Miesiąca 1 (sesje) → dane Miesiąca 2 (serwer) → narzędzia agenta Miesiąca 3.
- Realne dane własnego produktu > dane-zabawka; każde demo serwera jest jednocześnie demem biznesu.
- SQL Server zostaje (cel: praca z bazą pod MCP), tylko schemat jest Twój: `Companies`, `Sessions`, `Processes`, `AutomationCandidates`, `Reports`.
- Northwind niczego nie uczy, czego nie nauczy własny schemat — a własny schemat wymusza dodatkowo migrację JSON→SQL (praktyczny most między miesiącami, Tydzień 1 Miesiąca 2).

### 6. Architektura serwera `discovery-hub`

Stack: .NET 8, oficjalny pakiet NuGet `ModelContextProtocol`, SQL Server (LocalDB/kontener lokalnie), transport: **streamable HTTP** (cel edukacyjny; stdio tylko jako pierwszy krok w Tygodniu 1).

**Tools** (czasowniki — akcje i zapytania):
| Tool | Opis | Uczy |
|---|---|---|
| `search_processes` | wyszukiwanie procesów po firmie/obszarze/typie automatyzacji/effort/impact | projektowanie parametrów, paginacja, puste wyniki |
| `get_session_summary` | podsumowanie sesji: metadane, procesy, koszt | agregacja, kształt odpowiedzi przyjazny modelowi |
| `compare_companies` | porównanie profili automatyzacyjnych 2+ firm | tool zwracający analizę, nie surowe wiersze |
| `get_pipeline_stats` | statystyki lejka: sesje→kandydaci→follow-upy | agregaty SQL pod MCP |
| `record_follow_up` | dopisanie wyniku follow-upu do procesu | tool z zapisem + walidacja + idempotencja |

**Resources** (rzeczowniki — treści do wczytania w kontekst):
- `discovery://sessions/{id}/transcript` — zapis rozmowy,
- `discovery://reports/{id}` — raport JSON,
- `discovery://methodology` — metodologia wywiadu (ta sama treść co skill z §2 — jeden materiał, trzy opakowania: prompt, skill, resource; dobra lekcja różnic między mechanizmami).

**Prompts** (szablony wywoływane przez użytkownika):
- `analyze-client` — "przeanalizuj firmę X na podstawie jej sesji i zaproponuj ofertę",
- `prepare-follow-up` — "przygotuj listę pytań follow-up dla procesów z flagą RequiresFollowUp".

### 7. Standardy jakości serwera (cele edukacyjne Miesiąca 2)

1. **Tool design:** opisy pisane dla modelu (kiedy użyć, kiedy NIE użyć), ścisłe schematy wejścia, komunikaty błędów, które model umie naprawić ("brak firmy o nazwie X; dostępne: ..."), wyniki zwięzłe — token budget odpowiedzi to decyzja projektowa.
2. **Auth:** klucz/token na streamable HTTP — minimum produkcyjne; serwer odmawia bez uwierzytelnienia.
3. **Ewaluacja:** zestaw ~15 pytań testowych ("które procesy u klientów z branży produkcyjnej to QuickWiny?") + skrypt odpalający Claude z podpiętym serwerem i oceniający odpowiedzi. To jest pomost do Miesięcy 4–6 (harness ewaluacyjny).
4. **Konsument referencyjny:** podpięcie serwera do Claude Desktop / Claude Code jako smoke test każdego tygodnia.

### 8. Harmonogram Miesiąca 2 (rytm bez zmian: 60–90 min/dzień, commit/dzień, post w piątek)

| Tydzień | Zakres | DoD | Post LinkedIn |
|---|---|---|---|
| 1 | Schemat SQL + migracja sesji JSON→DB; szkielet serwera (stdio), pierwszy tool `search_processes` | Claude Desktop odpytuje dane z SQL przez MCP | "Mój pierwszy serwer MCP w C# — od JSON do SQL Server" |
| 2 | Komplet tools + standardy tool design; obsługa błędów | 5 tools działa, opisy przetestowane na modelu | "Jak pisać opisy narzędzi MCP, żeby model ich dobrze używał" |
| 3 | Resources + prompts; przejście na streamable HTTP + auth | Serwer działa po HTTP z tokenem; resources czytelne w kliencie | "Tools vs resources vs prompts — kiedy które (na żywym przykładzie)" |
| 4 | Ewaluacja: 15 pytań + skrypt oceniający; szlif, README z wynikami | Raport ewaluacji w repo, wyniki liczbowe | "Przetestowałem swój serwer MCP 15 pytaniami — wyniki" |

### 9. Most do Miesiąca 3

Agent w Microsoft Agent Framework dostaje `discovery-hub` jako źródło narzędzi (framework wspiera hosted MCP). Workflow dwuagentowy z human-in-the-loop, który planowałeś, ma naturalny scenariusz: **agent-analityk** (czyta sesje przez MCP, proponuje ofertę) → **zatwierdzenie człowieka** → **agent-redaktor** (pisze dokument oferty). Angular UI pokazuje streaming, wywołania narzędzi MCP na żywo i licznik kosztów — wszystko na danych z prawdziwego produktu.

---

## Część III — Zmiany w istniejących dokumentach

- `CLAUDE.md`: dodana sekcja "Skills i MCP" (odsyłacz do tego pliku + zasada: skills dev-time powstają od Tygodnia 2, runtime tylko na danych syntetycznych).
- `PRD.md`: bez zmian w v1 — eksperyment skills runtime to v1.1, MCP to osobny projekt `discovery-hub` (osobne repo lub katalog `src/DiscoveryHub.Mcp/` w tym samym repo; **rekomendacja: to samo repo**, bo historia commitów opowiada wtedy całą trylogię w jednym miejscu).

## Część IV — Pytania otwarte

1. Nazwa serwera: `discovery-hub` vs `skaner-mcp` — do decyzji przed pierwszym commitem Miesiąca 2.
2. Czy ewaluacja z §7.3 ma od razu porównywać dwa modele (Sonnet vs Haiku jako konsument serwera)? Dobry zalążek benchmarkingu z Miesięcy 4–6, koszt: ~1 dodatkowy dzień.
3. Czy `discovery://methodology` jako resource ma być publiczne demo (dane syntetyczne) — kandydat na materiał do wystąpienia konferencyjnego "jeden materiał, trzy mechanizmy: prompt vs skill vs resource".
