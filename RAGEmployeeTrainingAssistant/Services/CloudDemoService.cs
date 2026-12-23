using System.Net.Http.Json;
using System.Text.Json;
using RAGEmployeeTrainingAssistant.Models;

namespace RAGEmployeeTrainingAssistant.Services;

// The hosted demo uses only fictional, read-only SOPs. Local mode remains unchanged.
public class CloudDemoService
{
    public static bool Enabled =>
        string.Equals(Environment.GetEnvironmentVariable("CLOUD_DEMO"), "true", StringComparison.OrdinalIgnoreCase);

    public static List<SOPDocument> Documents() => Passages().Select((p, i) => new SOPDocument
    {
        Id = i + 1, Title = p.Title, Category = p.Category,
        FileName = "Fictional demo", UploadedBy = "Demo", EffectiveDate = new DateTime(2026, 1, 1), Version = 2
    }).ToList();

    private static (string Title, string Category, string Content)[] Passages() =>
    [
        ("Leave policy", "HR", "Employees request annual leave in the HR portal at least five working days in advance. Employees with fewer than five years of service receive 20 days of annual leave. Employees with five or more years of service receive 25 days."),
        ("New employee onboarding", "Training", "On the first day, new employees meet their supervisor, complete the orientation checklist, and review the employee handbook."),
        ("Expense reimbursement", "Finance", "Submit an expense claim in the finance portal with itemized receipts. The finance team reviews claims within ten working days.")
    ];

    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(90) };
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static List<SOPChunk>? cachedChunks;

    public async Task<(string Answer, List<SOPChunk> Sources)> AskAsync(string question)
    {
        var key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (question.Length > 1000)
            throw new ArgumentException("Please keep the question under 1,000 characters.");

        if (string.IsNullOrWhiteSpace(key))
        {
            var words = question.ToLowerInvariant().Split(
                new[] { ' ', '?', '.', ',', '!' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 3).ToHashSet();
            var matches = Passages().Select((p, i) => new
            {
                Passage = p, Index = i,
                Score = words.Count(w => (p.Title + " " + p.Content).ToLowerInvariant().Contains(w))
            }).Where(p => p.Score > 0).OrderByDescending(p => p.Score).ToList();
            var excerpts = matches.Select(m => new SOPChunk
            {
                Id = m.Index + 1, DocumentId = m.Index + 1,
                DocumentTitle = m.Passage.Title, Category = m.Passage.Category,
                Content = m.Passage.Content, Section = m.Passage.Title, EffectiveDate = new DateTime(2026, 1, 1)
            }).ToList();
            return (excerpts.FirstOrDefault()?.Content ?? "No matching demo passage was found.", excerpts);
        }

        await Gate.WaitAsync();
        try
        {
            if (cachedChunks == null)
            {
                var chunks = new List<SOPChunk>();
                foreach (var (title, category, content) in Passages())
                {
                    chunks.Add(new SOPChunk
                    {
                        Id = chunks.Count + 1, DocumentId = chunks.Count + 1,
                        DocumentTitle = title, Category = category, Content = content,
                        Section = title, EffectiveDate = new DateTime(2026, 1, 1),
                        Embedding = await EmbedAsync(content, "RETRIEVAL_DOCUMENT", key)
                    });
                }
                cachedChunks = chunks;
            }
            var vector = await EmbedAsync(question, "RETRIEVAL_QUERY", key);
            var sources = new VectorSearchService().Search(question, vector, cachedChunks, 3);
            if (sources.Count == 0) return ("No matching information was found in the demo SOPs.", sources);
            var context = string.Join("\n\n", sources.Select(s => $"{s.DocumentTitle}: {s.Content}"));
            var result = await PostAsync("gemini-3.5-flash-lite:generateContent", new
            {
                systemInstruction = new { parts = new[] { new { text = "Answer using only the fictional SOP context. If the information is absent, say so." } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = $"Context:\n{context}\n\nQuestion: {question}" } } } },
                generationConfig = new { maxOutputTokens = 512 }
            }, key);
            var answer = result.GetProperty("candidates")[0].GetProperty("content")
                .GetProperty("parts").EnumerateArray()
                .Where(p => p.TryGetProperty("text", out _) && !p.TryGetProperty("thought", out _))
                .Select(p => p.GetProperty("text").GetString()).FirstOrDefault();
            return (answer ?? "No answer was generated.", sources);
        }
        finally { Gate.Release(); }
    }

    private static async Task<List<float>> EmbedAsync(string text, string task, string key)
    {
        var result = await PostAsync("gemini-embedding-001:embedContent", new
        {
            model = "models/gemini-embedding-001",
            content = new { parts = new[] { new { text } } },
            taskType = task
        }, key);
        return result.GetProperty("embedding").GetProperty("values").EnumerateArray()
            .Select(v => v.GetSingle()).ToList();
    }

    private static async Task<JsonElement> PostAsync(string operation, object body, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post,
            "https://generativelanguage.googleapis.com/v1beta/models/" + operation);
        request.Headers.Add("x-goog-api-key", key);
        request.Content = JsonContent.Create(body);
        using var response = await Client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("The hosted AI service is temporarily unavailable or its quota has been reached.");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }
}
