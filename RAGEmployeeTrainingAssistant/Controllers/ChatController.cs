using Microsoft.AspNetCore.Mvc;
using RAGEmployeeTrainingAssistant.Services;

namespace RAGEmployeeTrainingAssistant.Controllers;

public class ChatController : Controller
{
    public IActionResult Index() => View();

    [HttpPost]
    public async Task<IActionResult> Ask(string question)
    {
        ViewBag.Question = question;
        if (string.IsNullOrWhiteSpace(question))
        {
            ViewBag.Answer = "Please enter a question.";
            return View("Index");
        }
        try
        {
            if (CloudDemoService.Enabled)
            {
                var result = await new CloudDemoService().AskAsync(question);
                ViewBag.Answer = result.Answer;
                ViewBag.Sources = result.Sources;
                return View("Index");
            }
            var chunks = await new SOPCatalog().ChunksAsync(EmbeddingService.ModelName);
            if (chunks.Count == 0)
            {
                ViewBag.Answer = "No current SOPs are available for this embedding model. Please upload a document.";
                return View("Index");
            }
            var vector = await new EmbeddingService().GenerateEmbeddingAsync(question);
            var sources = new VectorSearchService().Search(question, vector, chunks);
            if (sources.Count == 0)
            {
                ViewBag.Answer = "No matching information was found in the current SOPs.";
                return View("Index");
            }
            string context = string.Join("\n\n", sources.Select(c =>
                $"Source: {c.DocumentTitle} | Section: {c.Section} | Date: {c.EffectiveDate:yyyy-MM-dd}\n{c.Content}"));
            ViewBag.Answer = await new OllamaChatService().GenerateAnswerAsync(question, context);
            ViewBag.Sources = sources;
        }
        catch (Exception)
        {
            ViewBag.Answer = "The answer could not be generated. Please try again later.";
        }
        return View("Index");
    }
}
