
using Microsoft.AspNetCore.Mvc;
using RAGEmployeeTrainingAssistant.Models;
using RAGEmployeeTrainingAssistant.Services;
using System.Diagnostics;
using System.Text.Json;

namespace RAGEmployeeTrainingAssistant.Controllers
{
    public class SOPController : Controller
    {
        private readonly string uploadFolder;
        private readonly string dataFile;
        private readonly string textFolder;
        private readonly string chunksFile;

        private readonly TextChunker _chunker;
        private readonly EmbeddingService _embeddingService;

        public SOPController()
        {
            uploadFolder = Path.Combine(
                Directory.GetCurrentDirectory(), "wwwroot", "uploads");

            dataFile = Path.Combine(
                Directory.GetCurrentDirectory(), "App_Data", "sop-documents.json");

            textFolder = Path.Combine(
                Directory.GetCurrentDirectory(), "App_Data", "ExtractedText");

            chunksFile = Path.Combine(
                Directory.GetCurrentDirectory(), "App_Data", "sop-chunks.json");

            Directory.CreateDirectory(uploadFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(dataFile)!);
            Directory.CreateDirectory(textFolder);

            _chunker = new TextChunker();
            _embeddingService = new EmbeddingService();
        }

        public IActionResult Index()
        {
            var documents = CloudDemoService.Enabled ? CloudDemoService.Documents() : LoadDocuments();

            return View(documents);
        }

        [HttpPost]
        public async Task<IActionResult> Upload(
            string title, string category, IFormFile file)
        {
            if (CloudDemoService.Enabled)
                return BadRequest("Uploads are unavailable in the hosted demo.");

            if (file == null || file.Length == 0 ||
                Path.GetExtension(file.FileName).ToLower() != ".pdf")
            {
                return BadRequest("Please upload a valid PDF.");
            }

            string fileName = Guid.NewGuid() + ".pdf";
            string pdfPath = Path.Combine(uploadFolder, fileName);
            string txtPath = Path.Combine(
                textFolder, Path.GetFileNameWithoutExtension(fileName) + ".txt");

            try
            {
                using (var stream = new FileStream(pdfPath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                var startInfo = new ProcessStartInfo
                {
                    FileName = "pdftotext",
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                startInfo.ArgumentList.Add("-layout");
                startInfo.ArgumentList.Add(pdfPath);
                startInfo.ArgumentList.Add(txtPath);

                using (var process = Process.Start(startInfo))
                {
                    if (process == null)
                        throw new Exception("Could not start PDF text extraction.");

                    string error = await process.StandardError.ReadToEndAsync();
                    await process.WaitForExitAsync();

                    if (process.ExitCode != 0)
                        throw new Exception("PDF extraction failed: " + error);
                }

                string extractedText = await System.IO.File.ReadAllTextAsync(txtPath);

                if (string.IsNullOrWhiteSpace(extractedText))
                    throw new Exception("No readable text found in this PDF.");

                var documents = CloudDemoService.Enabled ? CloudDemoService.Documents() : LoadDocuments();

                int documentId = documents.Count == 0
                    ? 1
                    : documents.Max(d => d.Id) + 1;

                var textParts = _chunker.SplitText(extractedText);

                var allChunks = LoadChunks();

                int nextChunkId = allChunks.Count == 0
                    ? 1
                    : allChunks.Max(c => c.Id) + 1;

                for (int i = 0; i < textParts.Count; i++)
                {
                    var embedding =
                        await _embeddingService.GenerateEmbeddingAsync(textParts[i]);

                    allChunks.Add(new SOPChunk
                    {
                        Id = nextChunkId++,
                        DocumentId = documentId,
                        DocumentTitle = title,
                        Category = category,
                        ChunkIndex = i,
                        Content = textParts[i],
                        Embedding = embedding
                    });
                }

                documents.Add(new SOPDocument
                {
                    Id = documentId,
                    Title = title,
                    Category = category,
                    FileName = fileName,
                    UploadedAt = DateTime.Now,
                    UploadedBy = "Admin"
                });

                SaveChunks(allChunks);
                SaveDocuments(documents);

                TempData["Success"] =
                    "PDF uploaded, extracted, chunked and embedded successfully!";

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                if (System.IO.File.Exists(pdfPath))
                    System.IO.File.Delete(pdfPath);

                if (System.IO.File.Exists(txtPath))
                    System.IO.File.Delete(txtPath);

                return BadRequest("Upload failed: " + ex.Message);
            }
        }

        private List<SOPDocument> LoadDocuments()
        {
            if (!System.IO.File.Exists(dataFile))
                return new List<SOPDocument>();

            string json = System.IO.File.ReadAllText(dataFile);

            return JsonSerializer.Deserialize<List<SOPDocument>>(json)
                   ?? new List<SOPDocument>();
        }

        private void SaveDocuments(List<SOPDocument> documents)
        {
            string json = JsonSerializer.Serialize(
                documents, new JsonSerializerOptions { WriteIndented = true });

            System.IO.File.WriteAllText(dataFile, json);
        }

        private List<SOPChunk> LoadChunks()
        {
            if (!System.IO.File.Exists(chunksFile))
                return new List<SOPChunk>();

            string json = System.IO.File.ReadAllText(chunksFile);

            return JsonSerializer.Deserialize<List<SOPChunk>>(json)
                   ?? new List<SOPChunk>();
        }

        private void SaveChunks(List<SOPChunk> chunks)
        {
            string json = JsonSerializer.Serialize(
                chunks, new JsonSerializerOptions { WriteIndented = true });

            System.IO.File.WriteAllText(chunksFile, json);
        }
    }
}
