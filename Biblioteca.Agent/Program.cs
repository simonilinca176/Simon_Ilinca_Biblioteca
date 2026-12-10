using System.Text.Json;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using OpenAI;
using System.ClientModel;

const string McpEndpoint = "https://localhost:7293/mcp";
const string OllamaEndpoint = "http://localhost:11434/v1";
const string Model = "llama3.2";

var transport = new HttpClientTransport(new HttpClientTransportOptions
{
    Endpoint = new Uri(McpEndpoint)
});
await using McpClient mcp = await McpClient.CreateAsync(transport);
IList<McpClientTool> tools = await mcp.ListToolsAsync();

Console.Write("1 Inspector; 2 Agent; 3 Căutare în documente; 4 Evaluare; 5 Evaluare descrieri tool-uri > ");
switch (Console.ReadLine())
{
    case "1": await Inspector(); break;
    case "3": await CautareDocumente(); break;
    case "4": await Evaluare(); break;
    case "5": await EvaluareTools(); break;
    default: await Agent(); break;
}

async Task CautareDocumente()
{
    while (true)
    {
        Console.Write("\nÎntrebare (Enter = ieșire): ");
        var query = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(query)) break;
        Console.Write("Sursa (regulament / carte / Enter = ambele): ");
        var source = Console.ReadLine();
        Console.Write("Câte fragmente (1–8, Enter = 3): ");
        int top = int.TryParse(Console.ReadLine(), out var k) ? k : 3;

        CallToolResult result = await mcp.CallToolAsync("search_documents",
            new Dictionary<string, object?> { ["query"] = query, ["source"] = source, ["top"] = top });

        if (result.IsError == true)
        {
            foreach (var b in result.Content.OfType<TextContentBlock>()) Console.WriteLine($"Eroare: {b.Text}");
            continue;
        }
        foreach (var block in result.Content.OfType<TextContentBlock>())
        {
            using var doc = JsonDocument.Parse(block.Text);
            int i = 1;
            foreach (var hit in doc.RootElement.EnumerateArray())
            {
                Console.WriteLine($"\n{i++}. [{Camp(hit, "score").GetDouble():F3}] " +
                                  $"{Camp(hit, "source")} · {Camp(hit, "title")}");
                Console.WriteLine($"   {Camp(hit, "text")}");
            }
        }
    }
}

static JsonElement Camp(JsonElement e, string name) =>
    e.EnumerateObject().First(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;

async Task Evaluare()
{
    Console.Write("Numele configurației (de ex. C1-sectiuni): ");
    var config = (Console.ReadLine() ?? "").Trim();
    if (config.Length == 0) config = "fara-nume";
    foreach (var c in Path.GetInvalidFileNameChars()) config = config.Replace(c, '-');

    var items = JsonSerializer.Deserialize<List<EvalItem>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "eval.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

    var rows = new List<EvalRow>();
    foreach (var it in items)
    {
        CallToolResult r = await mcp.CallToolAsync("search_documents",
            new Dictionary<string, object?> { ["query"] = it.Question, ["source"] = it.Source, ["top"] = 5 });
        if (r.IsError == true)
        {
            Console.WriteLine($"Evaluarea s-a oprit la întrebarea: {it.Question}");
            foreach (var block in r.Content.OfType<TextContentBlock>())
                Console.WriteLine(block.Text);
            return;
        }

        int place = 0;
        double firstScore = 0;
        int i = 0;
        foreach (var block in r.Content.OfType<TextContentBlock>())
        {
            using var doc = JsonDocument.Parse(block.Text);
            foreach (var hit in doc.RootElement.EnumerateArray())
            {
                i++;
                if (i == 1) firstScore = Camp(hit, "score").GetDouble();
                var title = Camp(hit, "title").GetString() ?? "";
                if (place == 0 && title.StartsWith(it.Expected, StringComparison.OrdinalIgnoreCase)) place = i;
            }
        }
        rows.Add(new EvalRow(it.Question, it.Expected, place, Math.Round(firstScore, 3)));
        Console.WriteLine($"{(place == 0 ? "negăsit" : "locul " + place),-9} [{firstScore:F3}] {it.Question}");
    }

    double Recall(int k) => rows.Count == 0 ? 0 : Math.Round(rows.Count(x => x.Place > 0 && x.Place <= k) / (double)rows.Count, 3);
    var summary = new
    {
        configuration = config,
        timestampUtc = DateTime.UtcNow.ToString("o"),
        machine = Environment.MachineName,
        commit = GitCommit(),
        questions = rows.Count,
        recallAt1 = Recall(1), recallAt3 = Recall(3), recallAt5 = Recall(5),
        rows
    };
    Console.WriteLine($"\nrecall@1 = {summary.recallAt1} · recall@3 = {summary.recallAt3} · recall@5 = {summary.recallAt5}");

    Directory.CreateDirectory("results");
    var path = Path.Combine("results", $"{config}.json");
    File.WriteAllText(path, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Rezultatele au fost scrise în {Path.GetFullPath(path)}. Copiați fișierul în repository și comiteți-l.");
}

static string GitCommit()
{
    try
    {
        var psi = new System.Diagnostics.ProcessStartInfo("git", "rev-parse --short HEAD")
        { RedirectStandardOutput = true, UseShellExecute = false };
        using var p = System.Diagnostics.Process.Start(psi)!;
        var s = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit();
        return s.Length > 0 ? s : "necunoscut";
    }
    catch { return "necunoscut"; }
}


async Task Inspector()
{
    foreach (var t in tools)
    {
        Console.WriteLine($"\n== {t.Name}\n{t.Description}");
        Console.WriteLine(JsonSerializer.Serialize(t.JsonSchema,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    Console.Write("\nCăutați în catalog (search_books): ");
    var query = Console.ReadLine() ?? "";
    CallToolResult result = await mcp.CallToolAsync("search_books",
        new Dictionary<string, object?> { ["query"] = query });

    Console.WriteLine($"IsError: {result.IsError}");
    foreach (var block in result.Content.OfType<TextContentBlock>())
        Console.WriteLine(block.Text);
}

async Task Agent()
{
    IChatClient chat = new ChatClientBuilder(
            new OpenAIClient(new ApiKeyCredential("ollama"),
                             new OpenAIClientOptions { Endpoint = new Uri(OllamaEndpoint) })
                .GetChatClient(Model)
                .AsIChatClient())
        .UseFunctionInvocation()
        .Build();

    List<ChatMessage> messages =
    [
        new(ChatRole.System,
            "Ești asistentul Bibliotecii FSEGA. Răspunzi în limba română. " +
            "Pentru orice informație despre cărți, cititori sau recomandări folosește tool-urile. " +
            "Nu inventa titluri, prețuri sau autori: dacă tool-urile nu întorc informația, spune că nu o ai. " +
            "Pentru reguli ale bibliotecii (împrumut, termene, penalități, program) folosește search_documents " +
            "și răspunde doar din fragmentele găsite, menționând secțiunea din regulament. " +
            "Dacă fragmentele nu conțin răspunsul, spune că regulamentul nu precizează.")
    ];
    var options = new ChatOptions { Tools = [.. tools] };

    Console.WriteLine($"Tool-uri disponibile: {string.Join(", ", tools.Select(t => t.Name))}");
    while (true)
    {
        Console.Write("\nTu: ");
        var question = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(question)) break;

        messages.Add(new(ChatRole.User, question));
        ChatResponse response = await chat.GetResponseAsync(messages, options);
        messages.AddMessages(response);

        foreach (var call in response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>())
        {
            var args = string.Join(", ", (call.Arguments ?? new Dictionary<string, object?>())
                .Select(a => $"{a.Key}={a.Value}"));
            Console.WriteLine($"  [tool] {call.Name}({args})");
        }
        Console.WriteLine($"Asistent: {response.Text}");
    }
}

// Proiect · Întrebarea 7: cum influențează descrierea unui tool MCP alegerea corectă?
// Aceleași 30 de întrebări (eval_tools.json), același model, același prompt de sistem;
// diferă DOAR textul descrierii celor 3 tool-uri. Măsura: % alegeri corecte.
// Alegerea = primul tool cerut de model (fără să-l executăm); niciun tool = „niciunul”.
static Dictionary<string, Dictionary<string, string>> ConfiguratiiDescrieri() => new()
{
    // C1 · referința: descrierile inițiale din server (Î7)
    ["C1"] = new()
    {
        ["search_books"] =
            "Cauta carti in catalogul Bibliotecii dupa un cuvant din titlu sau din numele autorului. " +
            "Intoarce cel mult 10 carti, cu ID, titlu, autor, gen, an si pret.",
        ["get_book_details"] =
            "Intoarce detaliile unei carti dupa ID: autor, gen, an, pret, descriere si numarul de comenzi. " +
            "Daca nu stii ID-ul, cauta intai cartea cu search_books.",
        ["recommend_books"] =
            "Recomandă carti unui cititor, dupa evaluarile lui (modelul ML.NET al Bibliotecii). " +
            "Pentru un cititor fara evaluari intoarce cele mai bine evaluate carti (Fallback = true)."
    },

    // C2 · descrieri minimale
    ["C2"] = new()
    {
        ["search_books"] = "Caută cărți.",
        ["get_book_details"] = "Detaliile unei cărți.",
        ["recommend_books"] = "Recomandă cărți."
    },

    // C3 · descrierile din C1 + exemple de întrebări (altele decât cele din eval_tools.json)
    //      câștigătoarea: acum sunt și descrierile din server (Mcp/LibraryTools.cs)
    ["C3"] = new()
    {
        ["search_books"] =
            "Cauta carti in catalogul Bibliotecii dupa un cuvant din titlu sau din numele autorului. " +
            "Intoarce cel mult 10 carti, cu ID, titlu, autor, gen, an si pret. " +
            "Exemple de întrebări: „Aveți «Moromeții»?”, „Ce titluri de Camil Petrescu sunt în catalog?”, " +
            "„Căutați-mi ceva de Tolkien.”",
        ["get_book_details"] =
            "Intoarce detaliile unei carti dupa ID: autor, gen, an, pret, descriere si numarul de comenzi. " +
            "Daca nu stii ID-ul, cauta intai cartea cu search_books. " +
            "Exemple de întrebări: „Ce preț are cartea 14?”, „Despre ce este cartea cu ID-ul 20?”, " +
            "„De câte ori a fost comandată cartea 5?”",
        ["recommend_books"] =
            "Recomandă carti unui cititor, dupa evaluarile lui (modelul ML.NET al Bibliotecii). " +
            "Pentru un cititor fara evaluari intoarce cele mai bine evaluate carti (Fallback = true). " +
            "Exemple de întrebări: „Sunt cititorul 88, ce-mi recomanzi?”, „Ce cărți i s-ar potrivi cititorului 150?”, " +
            "„Am ID-ul de cititor 12 și nu știu ce să citesc.”"
    }
};

async Task EvaluareTools()
{
    string[] evaluate = ["search_books", "get_book_details", "recommend_books"];
    var items = JsonSerializer.Deserialize<List<ToolEvalItem>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "eval_tools.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

    Console.Write("Configurația (C1 / C2 / C3, Enter = toate): ");
    var ales = (Console.ReadLine() ?? "").Trim().ToUpperInvariant();
    Console.Write("De câte ori se repetă fiecare întrebare (Enter = 3): ");
    int repetari = int.TryParse(Console.ReadLine(), out var r) && r > 0 ? r : 3;

    IChatClient chat = new OpenAIClient(new ApiKeyCredential("ollama"),
            new OpenAIClientOptions { Endpoint = new Uri(OllamaEndpoint) })
        .GetChatClient(Model)
        .AsIChatClient();            // fără UseFunctionInvocation: ne interesează doar ce tool alege modelul

    var configuratii = ConfiguratiiDescrieri();
    var rezumat = new List<object>();
    foreach (var (nume, descrieri) in configuratii)
    {
        if (ales.Length > 0 && ales != nume) continue;

        var toolsConfig = tools.Where(t => evaluate.Contains(t.Name))
            .Select(t => descrieri.TryGetValue(t.Name, out var d) ? t.WithDescription(d) : t)
            .Cast<AITool>()
            .ToList();
        var options = new ChatOptions { Tools = toolsConfig, Temperature = 0 };

        var rows = new List<ToolEvalRow>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Console.WriteLine($"\n== {nume} ==");
        foreach (var it in items)
        {
            var alegeri = new List<string>();
            for (int k = 0; k < repetari; k++)
            {
                List<ChatMessage> messages =
                [
                    new(ChatRole.System,
                        "Ești asistentul Bibliotecii FSEGA. Răspunzi în limba română. " +
                        "Pentru informații despre cărți, cititori sau recomandări folosește tool-urile. " +
                        "Dacă întrebarea nu are legătură cu biblioteca, răspunde direct, fără tool-uri."),
                    new(ChatRole.User, it.Question)
                ];
                var resp = await chat.GetResponseAsync(messages, options);
                var call = resp.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().FirstOrDefault();
                alegeri.Add(call?.Name ?? "niciunul");
            }
            int corecte = alegeri.Count(a => a == it.ExpectedTool);
            rows.Add(new ToolEvalRow(it.Question, it.ExpectedTool, alegeri, corecte, repetari));
            Console.WriteLine($"{corecte}/{repetari}  {it.ExpectedTool,-17} ← {string.Join(", ", alegeri.Distinct()),-30} {it.Question}");
        }
        sw.Stop();

        double Procent(IEnumerable<ToolEvalRow> rs) =>
            Math.Round(100.0 * rs.Sum(x => x.Correct) / Math.Max(1, rs.Sum(x => x.Runs)), 1);
        var peTool = rows.GroupBy(x => x.Expected).ToDictionary(g => g.Key, g => Procent(g));
        var total = Procent(rows);
        Console.WriteLine($"{nume}: {total}% alegeri corecte · " +
                          string.Join(" · ", peTool.Select(p => $"{p.Key} {p.Value}%")) +
                          $" · {sw.Elapsed.TotalSeconds:F0} s");

        var rezultat = new
        {
            configuration = nume, model = Model, questions = rows.Count, runsPerQuestion = repetari,
            percentCorrect = total, perTool = peTool, seconds = Math.Round(sw.Elapsed.TotalSeconds, 1),
            timestampUtc = DateTime.UtcNow.ToString("o"), descriptions = toolsConfig.Select(t => new { t.Name, t.Description }),
            rows
        };
        Directory.CreateDirectory("results");
        File.WriteAllText(Path.Combine("results", $"tools-{nume}.json"),
            JsonSerializer.Serialize(rezultat, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }));
        rezumat.Add(new { nume, total, peTool });
    }

    Console.WriteLine("\nRezumat:");
    foreach (var x in rezumat) Console.WriteLine(JsonSerializer.Serialize(x,
        new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
}

record EvalItem(string Question, string? Source, string Expected);
record EvalRow(string Question, string Expected, int Place, double FirstScore);
record ToolEvalItem(string Question, [property: System.Text.Json.Serialization.JsonPropertyName("expected_tool")] string ExpectedTool);
record ToolEvalRow(string Question, string Expected, List<string> Choices, int Correct, int Runs);
