
using Microsoft.AspNetCore.Mvc;
using RAGEmployeeTrainingAssistant.Models;
using RAGEmployeeTrainingAssistant.Services;
using System.Text.Json;

namespace RAGEmployeeTrainingAssistant.Controllers
{
    public class ChatController : Controller
    {
        private readonly EmbeddingService _embeddingService = new();
        private readonly VectorSearchService _vectorSearchService = new();
        private readonly OllamaChatService _chatService = new();

        private readonly string _chunksPath =
            Path.Combine(Directory.GetCurrentDirectory(),
            "App_Data", "sop-chunks.json");

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Ask(string question)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                ViewBag.Answer = "Please enter a question.";
                return View("Index");
            }

            if (CloudDemoService.Enabled)
            {
                ViewBag.Question = question;
                try
                {
                    var result = await new CloudDemoService().AskAsync(question);
                    ViewBag.Answer = result.Answer;
                    ViewBag.Sources = result.Sources;
                }
                catch (Exception)
                {
                    ViewBag.Answer = "The hosted AI is unavailable. Please try again later.";
                }
                return View("Index");
            }
            if (!System.IO.File.Exists(_chunksPath))
            {
                ViewBag.Answer = "No SOP data found. Please upload an SOP first.";
                return View("Index");
            }

            try
            {
                string json = await System.IO.File.ReadAllTextAsync(_chunksPath);

                var chunks = JsonSerializer.Deserialize<List<SOPChunk>>(json)
                             ?? new List<SOPChunk>();

                if (!chunks.Any(c => c.Embedding != null && c.Embedding.Count > 0))
                {
                    ViewBag.Answer = "No embedded SOP chunks found. Please upload your SOP again.";
                    return View("Index");
                }

                var questionEmbedding =
                    await _embeddingService.GenerateEmbeddingAsync(question);

                var relevantChunks = _vectorSearchService.Search(
                    question,
                    questionEmbedding,
                    chunks,
                    3
                );

                if (!relevantChunks.Any())
                {
                    ViewBag.Answer = "No relevant SOP information was found.";
                    return View("Index");
                }

                string context = string.Join("\n\n",
                    relevantChunks.Select(c =>
                        $"Source: {c.DocumentTitle} | Category: {c.Category} | Chunk: {c.ChunkIndex}\n{c.Content}"
                    ));

                string answer = await _chatService.GenerateAnswerAsync(
                    question,
                    context
                );

                ViewBag.Question = question;
                ViewBag.Answer = answer;
                ViewBag.Sources = relevantChunks;

                return View("Index");
            }
            catch (Exception ex)
            {
                ViewBag.Answer = "Error: " + ex.Message;
                return View("Index");
            }
        }
    }
}
