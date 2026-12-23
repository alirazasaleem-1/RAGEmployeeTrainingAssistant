
namespace RAGEmployeeTrainingAssistant.Models
{
    public class SOPChunk
    {
        public int Id { get; set; }

        public int DocumentId { get; set; }

        public string DocumentTitle { get; set; } = "";

        public string Category { get; set; } = "";

        public int ChunkIndex { get; set; }

        public string Content { get; set; } = "";
        public string Section { get; set; } = "Document";
        public DateTime EffectiveDate { get; set; }
        public string EmbeddingModel { get; set; } = "";

        // AI-generated numerical vector
        public List<float> Embedding { get; set; } = new List<float>();
    }
}
