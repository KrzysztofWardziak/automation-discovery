# PRD — Skaner Automatyzacji (Automation Discovery Agent)

**Wersja:** 1.0
**Autor:** Kris
**Data:** 2026-07-07
**Repo:** `automation-discovery-dotnet` (publiczne, GitHub)
**Status:** Draft → do implementacji

---

## 1. Wizja i kontekst

Narzędzie konsolowe (docelowo z lekkim UI), które prowadzi **adaptacyjny wywiad discovery** z przedstawicielem firmy podczas spotkania sprzedażowego. Claude zadaje pytania o procesy w firmie, dopytuje o szczegóły (czas, osoby, systemy), strukturalnie "notuje" wykryte procesy, a na końcu generuje **Mapę Automatyzacji** — raport PDF z listą procesów-kandydatów do automatyzacji, posortowanych według wysiłku i wpływu.

Operatorem narzędzia jest Kris (jedyny użytkownik). Narzędzie **nie zastępuje eksperta** — strukturyzuje rozmowę i przyspiesza pierwszą warstwę lejka: audyt → wdrożenie → szkolenie.

**Podwójny cel projektu:**
1. **Biznesowy:** akcelerator sprzedaży audytów AI — demo kompetencji na żywo + raport jako produkt rozmowy.
2. **Edukacyjny:** anchor project Miesiąca 1 roadmapy technicznej — praktyczne opanowanie Claude API w C# (streaming, tool use, structured outputs, prompt caching, context management, pomiar kosztów).

---

## 2. Problem

- Rozmowy discovery z firmami są nieustrukturyzowane — łatwo pominąć obszary, w których kryją się najprostsze automatyzacje.
- Notatki ze spotkań są chaotyczne; przekształcenie ich w konkretną ofertę zajmuje godziny.
- Firmy nie potrafią same opisać swoich procesów w formularzu — potrzebują dopytywania ("ile faktur miesięcznie? kto to robi? gdzie trafiają dalej?").
- Brak namacalnego artefaktu po spotkaniu = niższa konwersja na płatny audyt.

## 3. Cele

| # | Cel | Metryka sukcesu |
|---|-----|-----------------|
| G1 | Przeprowadzić pełny wywiad discovery (30–60 min) bez utraty kontekstu | Rozmowa 40+ tur działa stabilnie |
| G2 | Wygenerować raport PDF gotowy do wysłania klientowi w < 2 min po rozmowie | Raport nie wymaga ręcznych poprawek strukturalnych |
| G3 | Znać dokładny koszt każdej rozmowy | Koszt per sesja logowany automatycznie (PLN + tokeny, z rozbiciem na cache hit/miss) |
| G4 | Opanować 6 obszarów Claude API z roadmapy Miesiąca 1 | Każdy obszar = działający kod w repo + commit |
| G5 | Publiczny artefakt | Repo publiczne od pierwszego commita; min. 4 posty LinkedIn z budowy |

## 4. Non-goals (świadomie poza zakresem v1)

- ❌ Wersja self-serve dla klienta (multi-tenant, logowanie, hosting) — inna architektura, inny model biznesowy.
- ❌ UI w Angularze — to materiał Miesiąca 3. V1 = konsola, ewentualnie minimalny frontend na końcu.
- ❌ Automatyczna wycena wdrożeń — raport pokazuje widełki i założenia, nie oferty cenowe.
- ❌ Integracja z systemami klienta (CRM, ERP) — wywiad opiera się wyłącznie na rozmowie.
- ❌ Transkrypcja głosu — v1 przyjmuje input tekstowy (Kris przepisuje/parafrazuje odpowiedzi klienta na klawiaturze lub klient odpowiada sam).

## 5. Użytkownik i scenariusz użycia

**Persona:** Kris — operator-ekspert. Siedzi z laptopem obok przedstawiciela firmy (prezes, COO, kierownik operacyjny) w polskim MŚP (10–250 osób).

**Przebieg spotkania (happy path):**
1. Kris uruchamia aplikację, podaje metadane sesji (nazwa firmy, branża, rozmówca, data).
2. Claude otwiera wywiad pytaniem wprowadzającym, potem przechodzi przez obszary metodologii (sekcja 7).
3. Odpowiedzi wpisuje Kris (parafrazując klienta) lub klient bezpośrednio; Claude **adaptacyjnie dopytuje** o liczby i szczegóły.
4. W trakcie rozmowy Claude wywołuje narzędzia (`RecordProcess`, `FlagAutomationCandidate`) — panel boczny/log pokazuje na żywo "notatnik" wykrytych procesów. **Efekt wow:** klient widzi, że rozmowa zamienia się w strukturę.
5. Kris kończy wywiad komendą `/raport`. Aplikacja generuje JSON (structured output) → render do PDF.
6. Na ekranie pojawia się podsumowanie kosztu sesji (tokeny, PLN, oszczędność z cache).
7. Kris wysyła PDF klientowi tego samego dnia z propozycją płatnego audytu.

**Ścieżki alternatywne:**
- Przerwanie rozmowy → sesja zapisywana lokalnie (JSON), możliwość wznowienia (`/wznow <plik>`).
- Rozmówca nie zna szczegółów → Claude oznacza proces flagą `RequiresFollowUp` zamiast zgadywać liczby.

## 6. Wymagania funkcjonalne

### F1. Silnik wywiadu (rdzeń)
- Rozmowa turowa w konsoli, odpowiedzi Claude **streamowane** token po tokenie.
- System prompt zawiera pełną metodologię wywiadu (sekcja 7) — długi, stały → **prompt caching** obowiązkowy.
- Język rozmowy: polski. Prompty systemowe: polski z angielskimi nazwami pól technicznych.
- Komendy operatora: `/raport` (zakończ i generuj), `/pomiń` (pomiń obszar), `/notatka <tekst>` (wtrącenie eksperta poza wywiadem), `/koszt` (bieżący koszt sesji), `/wznow <plik>`.

### F2. Strukturalne notowanie procesów (tool use)
Claude ma zdefiniowane narzędzia:
- `RecordProcess(name, area, description, frequency, timePerOccurrence, peopleInvolved, systemsUsed, painLevel)` — wywoływane, gdy z rozmowy wyłoni się komplet danych o procesie.
- `FlagAutomationCandidate(processName, automationType, estimatedEffort, estimatedImpact, assumptions[], requiresFollowUp)` — klasyfikacja kandydata.
- `RequestFollowUp(processName, missingInfo)` — brakuje danych, nie zgadujemy.
Stan wykrytych procesów trzymany **poza kontekstem rozmowy** (lokalny obiekt sesji, serializowany do JSON) — fundament context managementu.

### F3. Raport — Mapa Automatyzacji (structured output → PDF)
Na `/raport` model generuje ścisły JSON zgodny ze schematem:

```json
{
  "company": { "name": "", "industry": "", "interviewee": "", "date": "" },
  "executiveSummary": "",
  "processes": [
    {
      "name": "",
      "area": "",
      "currentState": "",
      "declaredInputs": { "frequency": "", "timePerOccurrence": "", "peopleInvolved": 0 },
      "automationProposal": "",
      "automationType": "RPA | Integracja | LLM | Hybryda",
      "effort": "S | M | L",
      "impact": "Niski | Średni | Wysoki",
      "estimatedSavings": { "low": "", "high": "", "assumptions": [] },
      "requiresFollowUp": false
    }
  ],
  "priorityMatrix": [ { "processName": "", "quadrant": "QuickWin | Strategiczny | Wypełniacz | Unikaj" } ],
  "recommendedFirstStep": "",
  "disclaimers": []
}
```

**Twarda zasada anty-halucynacyjna:** każda liczba w `estimatedSavings` MUSI wynikać z `declaredInputs` ("sami powiedzieliście, że...") i mieć jawne `assumptions`. Zakaz gołych liczb ROI. To wymóg spójny z marką (radykalna transparentność).

Render: JSON → HTML template → PDF. Sekcje raportu: podsumowanie zarządcze, tabela procesów, macierz priorytetów (effort × impact), rekomendowany pierwszy krok, założenia i zastrzeżenia, stopka z informacją o metodzie i przetwarzaniu danych.

### F4. Pomiar kosztów (`CostCalculator`)
- Zliczanie input/output tokenów per wywołanie API, z rozbiciem na cache write / cache read.
- Przeliczenie na USD → PLN (kurs konfigurowalny w `appsettings.json`).
- Log per sesja: `sessions/{data}-{firma}/cost.json` + podsumowanie na ekranie po `/raport`.
- Format gotowy pod content: "Godzinne discovery kosztowało X,XX zł".

### F5. Context management
- Historia rozmowy przycinana po przekroczeniu progu (konfigurowalny limit tokenów): starsze tury zastępowane streszczeniem, stan procesów zawsze poza kontekstem.
- Sesja w pełni odtwarzalna z pliku JSON.

### F6. Prywatność danych (wymóg sprzedażowy)
- Jednozdaniowa odpowiedź dla klienta wbudowana w raport i README: dane rozmowy przetwarzane przez API Anthropic zgodnie z polityką (dane z API nie służą do trenowania modeli — zweryfikować aktualny stan w dokumentacji przed pierwszym spotkaniem), zapis lokalny u operatora, usunięcie na życzenie.
- Brak wysyłania danych gdziekolwiek poza API Anthropic. Brak telemetrii.

## 7. Metodologia wywiadu (serce system promptu)

Obszary odpytywane sekwencyjnie (Claude może zmieniać kolejność, gdy rozmowa naturalnie skręca):

1. **Obieg dokumentów** — faktury, umowy, zamówienia: kto, skąd, dokąd, ile ręcznego przepisywania.
2. **Komunikacja z klientem** — powtarzalne maile, oferty, statusy zamówień, FAQ.
3. **Przepisywanie danych między systemami** — Excel ↔ ERP ↔ CRM ↔ mail (klasyczne złoto).
4. **Raportowanie** — cykliczne raporty składane ręcznie z wielu źródeł.
5. **Onboarding / HR / administracja** — powtarzalne checklisty, dokumenty pracownicze.
6. **Obsługa wyjątków** — "co się dzieje, gdy coś pójdzie nie tak" (procesy ukryte).

Reguły dopytywania (wbudowane w prompt):
- Każdy zgłoszony proces → dopytaj o: częstotliwość, czas jednostkowy, liczbę osób, używane systemy, poziom bólu (1–5).
- Sygnały-wyzwalacze kandydata: "kopiujemy", "przepisujemy", "ręcznie", "co tydzień to samo", "czekamy aż ktoś...".
- Brak liczb → `RequestFollowUp`, nigdy nie zgaduj.
- Jedno pytanie na turę. Krótkie pytania. Ton: konkretny konsultant, nie ankieter.

## 8. Wymagania niefunkcjonalne

- **Stack:** .NET 8, C#, konsola (Spectre.Console dla czytelnego UI w terminalu), oficjalne SDK Anthropic dla .NET.
- **Model:** `claude-sonnet-4-6` jako domyślny (balans koszt/jakość dla wywiadu); konfigurowalny w `appsettings.json`. Weryfikacja aktualnych modeli i cen w docs.claude.com przed startem.
- **Konfiguracja:** klucz API z user-secrets / zmiennej środowiskowej — NIGDY w repo.
- **Jakość:** standardy Microsoft C#, nullable reference types, async/await, minimalne komentarze, DI od początku.
- **Testy:** jednostkowe dla CostCalculator, serializacji sesji i walidacji schematu raportu.
- **Język kodu:** angielski (nazwy, commity). Język UI i raportu: polski.

## 9. Kamienie milowe (rytm: 60–90 min/dzień, 1 commit/dzień, post LinkedIn w piątki)

| Faza | Zakres | Wynik / Definition of Done | Post LinkedIn |
|------|--------|---------------------------|----------------|
| **Tydzień 1** | Szkielet: solution, DI, konfiguracja, klient API, streaming odpowiedzi w konsoli | Rozmowa turowa ze streamingiem działa | "Buduję publicznie: agent discovery w C# — dzień 1, streaming" |
| **Tydzień 2** | System prompt z metodologią + prompt caching + podstawowy CostCalculator | Pełny wywiad testowy na sobie; widoczna oszczędność cache | "Ile kosztuje godzinna rozmowa z Claude? Liczby z cache i bez" |
| **Tydzień 3** | Tool use: RecordProcess, FlagAutomationCandidate, RequestFollowUp; stan sesji poza kontekstem; zapis/wznowienie | Procesy "notują się" na żywo w panelu | "Claude jako notatnik konsultanta — tool use w praktyce" |
| **Tydzień 4** | Structured output raportu + walidacja schematu + render HTML → PDF; komendy operatora; context trimming | Kompletny raport PDF z rozmowy testowej | "Od rozmowy do Mapy Automatyzacji w 2 minuty — pokazuję raport" |
| **Bufor (tydz. 5)** | Szlif: obsługa błędów API (retry), testy, README z kosztami, sesja generalna z zaprzyjaźnioną firmą | Gotowość na pierwsze prawdziwe spotkanie | Case study z pilotażu |

## 10. Ryzyka i mitygacje

| Ryzyko | Prawdopod. | Mitygacja |
|--------|-----------|-----------|
| GIGO — rozmówca nie zna procesów | Wysokie | Flaga `RequiresFollowUp`; raport jawnie oznacza luki; Kris moderuje na żywo |
| Halucynowane liczby ROI podważają markę | Średnie | Twarda zasada F3: liczby tylko z `declaredInputs` + widełki + założenia; walidacja schematu |
| Obawy klienta o dane | Wysokie | F6: gotowa formułka, zapis lokalny, sekcja w raporcie; punkt styku z serią o AI Act |
| Rozjazd kontekstu w długiej rozmowie | Średnie | F5: stan poza kontekstem, trimming, sesja odtwarzalna |
| Scope creep (UI, hosting, self-serve) | Wysokie | Sekcja Non-goals; Angular dopiero w Miesiącu 3 |
| Awaria API na spotkaniu | Niskie | Retry z backoff; sesja zapisywana po każdej turze — nic nie ginie |

## 11. Metryki po wdrożeniu

- Liczba przeprowadzonych sesji discovery / miesiąc.
- Konwersja sesja → płatny audyt.
- Średni koszt sesji (PLN) — publikowany jako content.
- GitHub: gwiazdki, forki repo.
- LinkedIn: zasięg postów z serii "buduję publicznie", inbound DM.

## 12. Pytania otwarte

1. Czy panel "notatnika na żywo" pokazujemy klientowi (drugi ekran / rzutnik), czy tylko operatorowi? (Rekomendacja: pokazywać — to jest moment wow.)
2. Nazwa produktowa raportu na rynek: "Mapa Automatyzacji" vs inna — do decyzji przed pierwszym spotkaniem.
3. Czy w v1.1 dodać tryb dwujęzyczny raportu (PL + EN) pod klientów międzynarodowych?
