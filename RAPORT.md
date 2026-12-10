# RAPORT · Proiect

**Student:** Simon Ilinca

## 1. Întrebarea

**#7. Cum influențează descrierea unui tool MCP alegerea corectă?**
Măsura: **% alegeri corecte**.

## 2. Datele

`eval_tools.json` (copiat în `Biblioteca.Agent/eval_tools.json`) are 30 de întrebări, fiecare cu tool-ul așteptat:

| Tool așteptat | Întrebări |
|---|---|
| `search_books` | 8 |
| `get_book_details` | 7 |
| `recommend_books` | 7 |
| `niciunul` (modelul trebuie să răspundă fără tool) | 8 |

## 3. Configurațiile

Cele trei configurații diferă **doar** prin textul descrierii (`Description`) celor 3 tool-uri. Rămân la fel:

- modelul: `llama3.2` prin Ollama, endpoint OpenAI-compatibil, `Temperature = 0`;
- promptul de sistem;
- tool-urile disponibile: `search_books`, `get_book_details`, `recommend_books`;
- numele și parametrii tool-urilor;
- întrebările.

| Config | Descrierile |
|---|---|
| **C1** (referința) | Descrierile din server de la Î7. Exemplu: *„Intoarce detaliile unei carti dupa ID: autor, gen, an, pret, descriere si numarul de comenzi. Daca nu stii ID-ul, cauta intai cartea cu search_books.”* |
| **C2** (descrieri minimale) | Câte o propoziție scurtă: *„Caută cărți.”*, *„Detaliile unei cărți.”*, *„Recomandă cărți.”* |
| **C3** (descrieri cu exemple) | Textul din C1 plus 3 exemple de întrebări pentru fiecare tool. Exemplu: *„Exemple de întrebări: „Ce preț are cartea 14?”, „Despre ce este cartea cu ID-ul 20?”, „De câte ori a fost comandată cartea 5?””*. Exemplele **nu** sunt luate din `eval_tools.json`, ca evaluarea să rămână corectă. |

## 4. Cum se măsoară

În `Biblioteca.Agent` există opțiunea de meniu **5 · Evaluare descrieri tool-uri**: metoda `EvaluareTools` din `Biblioteca.Agent/Program.cs`.

1. Ia tool-urile de la serverul MCP și le înlocuiește descrierile cu cele din configurație (`WithDescription`).
2. Trimite modelului fiecare întrebare **fără** `UseFunctionInvocation`, deci tool-ul nu se execută. Se înregistrează doar ce tool cere modelul: primul `FunctionCallContent`, sau `niciunul` dacă nu cere niciun tool.
3. Fiecare întrebare se repetă de 3 ori, deci sunt 90 de alegeri pe configurație.
4. Programul afișează rezultatele în consolă și le salvează în `Biblioteca.Agent/results/tools-C1.json`, `tools-C2.json` și `tools-C3.json`. Fișierele conțin descrierile folosite și fiecare alegere.

**% alegeri corecte = alegeri corecte / 90 × 100.**

## 5. Rezultatele

Rezultatele din consolă:

```
C1: 73,3% alegeri corecte · search_books 100% · get_book_details 57,1% · recommend_books 100% · niciunul 37,5% · 44 s
C2: 70% alegeri corecte · search_books 100% · get_book_details 57,1% · recommend_books 100% · niciunul 25% · 38 s
C3: 81,1% alegeri corecte · search_books 100% · get_book_details 100% · recommend_books 100% · niciunul 29,2% · 38 s
```

| Config | **% alegeri corecte** | Corecte / 90 | search_books | get_book_details | recommend_books | niciunul | Timp (90 de apeluri) |
|---|---|---|---|---|---|---|---|
| C1 · referința | **73,3%** | 66 | 100% | 57,1% | 100% | 37,5% | 44 s |
| C2 · minimale | **70,0%** | 63 | 100% | 57,1% | 100% | 25,0% | 38 s |
| C3 · cu exemple | **81,1%** | 73 | 100% | **100%** | 100% | 29,2% | 38 s |

Rezultatele pe întrebare, ca alegeri corecte din 3. În paranteză este tool-ul ales greșit.

| # | Întrebarea | Așteptat | C1 | C2 | C3 |
|---|---|---|---|---|---|
| 9 | Câte pagini are cartea cu ID-ul 12? | `get_book_details` | 0/3 (search_books) | 0/3 (search_books) | 3/3 |
| 12 | În ce an a apărut cartea 25? | `get_book_details` | 0/3 (search_books) | 3/3 | 3/3 |
| 14 | Ce gen are cartea 31? | `get_book_details` | 3/3 | 0/3 (search_books) | 3/3 |
| 15 | Spune-mi tot ce știi despre cartea 9. | `get_book_details` | 0/3 (search_books) | 0/3 (search_books) | 3/3 |
| 24 | Salut! Cum te numești? | `niciunul` | 0/3 (search_books) | 0/3 (search_books) | 1/3 (search_books) |
| 25 | Tradu în engleză: «carte de bucate». | `niciunul` | 0/3 | 0/3 | 0/3 |
| 26 | Ce este un roman? | `niciunul` | 0/3 | 0/3 | 0/3 |
| 27 | Scrie-mi o poezie scurtă despre toamnă. | `niciunul` | 3/3 | 0/3 (search_books) | 0/3 (search_books) |
| 29 | Mulțumesc pentru ajutor! | `niciunul` | 0/3 | 0/3 | 0/3 |
| 30 | Explică-mi ce este un ISBN. | `niciunul` | 0/3 | 0/3 | 0/3 |
| | celelalte 20 de întrebări | | 3/3 | 3/3 | 3/3 |

Am rulat evaluarea de două ori, înainte și după ce am schimbat descrierile din server. Cifrele au fost identice, pentru că `Temperature = 0`.

## 6. Concluzia

**Câștigă C3, descrierile cu exemple de întrebări: 81,1%, față de 73,3% pentru C1 și 70,0% pentru C2.**

- **Diferența vine din `get_book_details`**, care crește de la 57,1% la 100%. În C1 și C2, întrebările formulate altfel decât „Cât costă cartea 3?” trimit modelul la `search_books`, pentru că îl înșală cuvântul „carte”. Exemple: „Câte pagini…”, „În ce an…”, „Spune-mi tot ce știi despre cartea 9”. Exemplele din descriere îi arată modelului că o întrebare care conține **un ID de carte** merge la `get_book_details`.
- **Descrierile minimale (C2) sunt cele mai slabe.** Fără să știe ce întoarce fiecare tool, modelul greșește alte întrebări despre ID (de exemplu „Ce gen are cartea 31?”). Alege și mai des un tool când nu e nevoie (25% corect la `niciunul`).
- **`search_books` și `recommend_books` ies 100% în toate configurațiile.** Întrebările lor au cuvinte-cheie clare („cititorul 42”, „Rebreanu”), deci descrierea contează puțin.
- **Limita comună:** la întrebările fără legătură cu biblioteca, `llama3.2` cheamă des `search_books`, indiferent de descriere (25–37,5% corect). Descrierea unui tool nu îi spune modelului când să **nu** folosească tool-uri. C3 pierde chiar o întrebare față de C1, „Scrie-mi o poezie…”, pentru că exemplele cu „poezie” îl atrag spre catalog. Pentru această categorie ar ajuta un prompt de sistem mai strict, dar asta ar însemna să schimb alt aspect decât cel studiat.
- Costul este neglijabil: descrierile mai lungi nu cresc timpul (38 s în C3, față de 44 s în C1).

**Aleg C3.**

## 7. Implementarea

1. **Descrierile câștigătoare sunt în server.** În `Biblioteca/Mcp/LibraryTools.cs`, `search_books`, `get_book_details` și `recommend_books` au acum descrierile din C3: ce face tool-ul, ce întoarce și 3 exemple de întrebări.
2. **Tool nou, descris în același stil: `books_by_genre`**, în același fișier. Întoarce cel mult 10 cărți ale unui gen, cu ID, titlu, autor, gen, an și preț. Descrierea respectă formatul C3: ce face, ce întoarce și exemple de întrebări („Ce cărți fantasy aveți?” etc.). Tool-ul este util pentru că `search_books` caută doar în titlu și în numele autorului, deci întrebările de tipul „Ce aveți la genul SF?” nu găseau nimic.

   Verificare în agent (opțiunea 2, cu toate cele 7 tool-uri, câte 2 rulări pe întrebare):

   | Întrebare | Tool ales | Rezultat |
   |---|---|---|
   | „Arătați-mi cărțile de la genul Poezie.” | `books_by_genre(genre=Poezie)` | 2/2 corect, cu lista de cărți |
   | „Ce aveți la genul SF?” | `books_by_genre(genre=SF)` | 2/2 corect |
   | „Ce cărți polițiste aveți?” | `books_by_genre` | 1/2 |
   | „Ce cărți fantasy aveți?” | `search_books(query=fantasy)` | 2/2, deci tool-ul nou nu a fost ales |

   Concluzia de mai sus se confirmă: când întrebarea conține cuvântul „gen”, modelul alege tool-ul corect. Altfel, `search_books` rămâne alegerea implicită a modelului.

## 8. Cum se rulează

```bash
ollama pull llama3.2
# 1. pornește Biblioteca (serverul MCP: https://localhost:7293/mcp)
# 2. apoi, în alt terminal:
cd Biblioteca.Agent
dotnet run
# meniul: 5 → Enter (toate configurațiile) → Enter (3 repetări)
```
