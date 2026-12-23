
namespace RAGEmployeeTrainingAssistant.Models
{
    public class SOPDocument
    {
        public int Id { get; set; }

        public string Title { get; set; } = "";

        public string Category { get; set; } = "";

        public string FileName { get; set; } = "";

        public DateTime UploadedAt { get; set; }

        public string UploadedBy { get; set; } = "";

        public string FilePath { get; set; } = "";
        public int Version { get; set; } = 1;
        public DateTime EffectiveDate { get; set; }
    }
}
