using Microsoft.AspNetCore.Mvc;
using RAGEmployeeTrainingAssistant.Models;
using RAGEmployeeTrainingAssistant.Services;
using System.Diagnostics;

namespace RAGEmployeeTrainingAssistant.Controllers;

public class SOPController : Controller
{
    private readonly SOPCatalog catalog = new();

    public async Task<IActionResult> Index()
    {
        var documents = CloudDemoService.Enabled
            ? CloudDemoService.Documents() : await catalog.DocumentsAsync();
        return View(documents);
    }

    [HttpPost]
    public async Task<IActionResult> Upload(string title, string category, IFormFile file, DateTime? effectiveDate)
    {
        if (CloudDemoService.Enabled) return BadRequest("Uploads are unavailable in the hosted demo.");
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(category) ||
            file == null || file.Length == 0 || !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Message"] = "Enter a title and category and choose a PDF.";
            return RedirectToAction(nameof(Index));
        }

        string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        string pdf = temp + ".pdf";
        string txt = temp + ".txt";
        string name = Guid.NewGuid() + ".pdf";
        string saved = Path.Combine(catalog.FilesFolder, name);
        try
        {
            using (var stream = System.IO.File.Create(pdf)) await file.CopyToAsync(stream);
            var start = new ProcessStartInfo
            {
                FileName = Environment.GetEnvironmentVariable("PDFTOTEXT_PATH") ?? "pdftotext",
                RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
            };
            start.ArgumentList.Add("-layout");
            start.ArgumentList.Add(pdf);
            start.ArgumentList.Add(txt);
            using (var process = Process.Start(start) ?? throw new InvalidOperationException())
            {
                await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                if (process.ExitCode != 0) throw new InvalidOperationException();
            }
            var text = await System.IO.File.ReadAllTextAsync(txt);
            var passages = new TextChunker().SplitSections(text);
            if (passages.Count == 0) throw new InvalidOperationException();
            var embedding = new EmbeddingService();
            var chunks = new List<SOPChunk>();
            foreach (var passage in passages)
            {
                chunks.Add(new SOPChunk
                {
                    Id = chunks.Count + 1, Section = passage.Section, Content = passage.Content,
                    EmbeddingModel = EmbeddingService.ModelName,
                    Embedding = await embedding.GenerateEmbeddingAsync(passage.Content)
                });
            }
            Directory.CreateDirectory(catalog.FilesFolder);
            System.IO.File.Move(pdf, saved);
            await catalog.SaveDocumentAsync(title.Trim(), category.Trim(), name,
                effectiveDate?.Date ?? DateTime.UtcNow.Date, chunks);
            TempData["Message"] = "Document saved. An existing title is replaced by its next version.";
        }
        catch (Exception)
        {
            if (System.IO.File.Exists(saved)) System.IO.File.Delete(saved);
            TempData["Message"] = "The document could not be saved. Check that the PDF has selectable text and that PDF extraction and Ollama are available.";
        }
        finally
        {
            if (System.IO.File.Exists(pdf)) System.IO.File.Delete(pdf);
            if (System.IO.File.Exists(txt)) System.IO.File.Delete(txt);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        if (CloudDemoService.Enabled) return BadRequest("Changes are unavailable in the hosted demo.");
        await catalog.DeleteAsync(id);
        TempData["Message"] = "Document removed from the searchable library.";
        return RedirectToAction(nameof(Index));
    }
}
