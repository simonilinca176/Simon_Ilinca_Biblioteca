## 1. Întrebarea

7

## 2. Rezultatele

Copiați aici cifrele afișate de program.

```
C1: 73,3% alegeri corecte · search_books 100% · get_book_details 57,1% · recommend_books 100% · niciunul 37,5% · 44 s
C2: 70% alegeri corecte · search_books 100% · get_book_details 57,1% · recommend_books 100% · niciunul 25% · 38 s
C3: 81,1% alegeri corecte · search_books 100% · get_book_details 100% · recommend_books 100% · niciunul 29,2% · 38 s
```

|Configurația|Rezultate|
|-|-|
|C1|73,3% alegeri corecte (66/90) · search_books 100% · get_book_details 57,1% · recommend_books 100% · niciunul 37,5% · 44 s. Descrierile din server de la Î7.|
|C2|70,0% alegeri corecte (63/90) · search_books 100% · get_book_details 57,1% · recommend_books 100% · niciunul 25,0% · 38 s. Descrieri minimale („Caută cărți.”, „Detaliile unei cărți.”, „Recomandă cărți.”).|
|C3|81,1% alegeri corecte (73/90) · search_books 100% · get_book_details 100% · recommend_books 100% · niciunul 29,2% · 38 s. Descrierile din C1 plus 3 exemple de întrebări pentru fiecare tool.|

Detalii despre evaluare:

- datele: cele 30 de întrebări din `eval_tools.json`, fiecare repetată de 3 ori, deci 90 de alegeri pe configurație;
- modelul: `llama3.2` (Ollama), cu `Temperature = 0`;
- între configurații diferă doar textul descrierii celor 3 tool-uri;
- programul: `Biblioteca.Agent`, opțiunea 5 din meniu („Evaluare descrieri tool-uri”);
- cifrele complete sunt salvate în `Biblioteca.Agent/results/tools-C1.json`, `tools-C2.json` și `tools-C3.json`.

## 3. Concluzia și implementarea

* Configurația aleasă: **C3** (descrieri cu exemple de întrebări) · de ce:
  - Are cel mai mare procent de alegeri corecte: 81,1%, față de 73,3% (C1) și 70,0% (C2), fără timp în plus.
  - Diferența vine din `get_book_details`, care crește de la 57,1% la 100%. În C1 și C2, întrebări ca „Câte pagini are cartea cu ID-ul 12?” sau „Spune-mi tot ce știi despre cartea 9.” ajungeau greșit la `search_books`. Exemplele din descriere îi arată modelului că o întrebare cu ID de carte merge la `get_book_details`.
  - Descrierile minimale (C2) dau cel mai slab rezultat.
  - Limita, în toate cele trei configurații: la întrebările fără legătură cu biblioteca („Ce este un roman?”), modelul cheamă des `search_books` oricum (25–37,5% corect). Descrierea unui tool nu îi spune modelului când să nu folosească tool-uri.
* Unde este implementată în aplicație:
  - **tool-urile MCP din server**, în `Biblioteca/Mcp/LibraryTools.cs`: `search_books`, `get_book_details` și `recommend_books` au descrierile din C3;
  - **tool nou, `books_by_genre`**, descris în același stil (ce face, ce întoarce, exemple de întrebări). Întoarce cărțile unui gen. Este util pentru că `search_books` caută doar în titlu și în autor;
  - **evaluarea**, în `Biblioteca.Agent/Program.cs` (metoda `EvaluareTools`, opțiunea 5), cu întrebările din `Biblioteca.Agent/eval_tools.json`.

## 4. Folosirea AI

* Instrumente folosite: Asistent AI Claude
* La ce pași: redactare raport si in cazul erorilor