using System.Text.Json;
using RAGEmployeeTrainingAssistant.Models;

namespace RAGEmployeeTrainingAssistant.Services;

public class SOPCatalog
{
    private class Entry
    {
        public SOPDocument Document { get; set; } = new();
        public List<SOPChunk> Chunks { get; set; } = new();
    }

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly string folder = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "catalog");
    private string CatalogPath => Path.Combine(folder, "catalog.json");
    public string FilesFolder => Path.Combine(folder, "files");

    private async Task<List<Entry>> ReadAsync()
    {
        if (!File.Exists(CatalogPath)) return new();
        using var stream = File.OpenRead(CatalogPath);
        return await JsonSerializer.DeserializeAsync<List<Entry>>(stream) ?? new();
    }

    private async Task SaveAsync(List<Entry> entries)
    {
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, Guid.NewGuid() + ".tmp");
        try
        {
            using (var stream = File.Create(temporary))
                await JsonSerializer.SerializeAsync(stream, entries, new JsonSerializerOptions { WriteIndented = true });
            File.Move(temporary, CatalogPath, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public async Task<List<SOPDocument>> DocumentsAsync()
    {
        await Gate.WaitAsync();
        try { return (await ReadAsync()).Select(e => e.Document).ToList(); }
        finally { Gate.Release(); }
    }

    public async Task<List<SOPChunk>> ChunksAsync(string model)
    {
        await Gate.WaitAsync();
        try
        {
            return (await ReadAsync()).SelectMany(e => e.Chunks)
                .Where(c => c.EmbeddingModel == model).ToList();
        }
        finally { Gate.Release(); }
    }

    public async Task SaveDocumentAsync(string title, string category, string fileName,
        DateTime effectiveDate, List<SOPChunk> chunks)
    {
        await Gate.WaitAsync();
        try
        {
            var entries = await ReadAsync();
            var previous = entries.FirstOrDefault(e =>
                string.Equals(e.Document.Title, title, StringComparison.OrdinalIgnoreCase));
            int id = previous?.Document.Id ?? (entries.Count == 0 ? 1 : entries.Max(e => e.Document.Id) + 1);
            int version = (previous?.Document.Version ?? 0) + 1;
            if (previous != null) entries.Remove(previous);
            var document = new SOPDocument
            {
                Id = id, Title = title, Category = category, FileName = fileName,
                FilePath = Path.Combine(FilesFolder, fileName), UploadedAt = DateTime.UtcNow,
                EffectiveDate = effectiveDate, Version = version, UploadedBy = "Local user"
            };
            for (int i = 0; i < chunks.Count; i++)
            {
                chunks[i].DocumentId = id;
                chunks[i].DocumentTitle = title;
                chunks[i].Category = category;
                chunks[i].ChunkIndex = i;
                chunks[i].EffectiveDate = effectiveDate;
            }
            entries.Add(new Entry { Document = document, Chunks = chunks });
            await SaveAsync(entries);
        }
        finally { Gate.Release(); }
    }

    public async Task DeleteAsync(int id)
    {
        await Gate.WaitAsync();
        try
        {
            var entries = await ReadAsync();
            entries.RemoveAll(e => e.Document.Id == id);
            await SaveAsync(entries);
        }
        finally { Gate.Release(); }
    }
}
