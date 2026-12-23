
using RAGEmployeeTrainingAssistant.Models;

namespace RAGEmployeeTrainingAssistant.Services
{
    public class VectorSearchService
    {
        public List<SOPChunk> Search(
            string question,
            List<float> questionEmbedding,
            List<SOPChunk> chunks,
            int topK = 3)
        {
            return chunks
                .Where(c =>
                    c.Embedding != null &&
                    c.Embedding.Count > 0 &&
                    c.Embedding.Count == questionEmbedding.Count)
                .Select(c => new
                {
                    Chunk = c,
                    Score = CosineSimilarity(
                        questionEmbedding,
                        c.Embedding)
                })
                .Where(x => x.Score >= 0.35)
                .OrderByDescending(x => x.Score)
                .Take(topK)
                .Select(x => x.Chunk)
                .ToList();
        }

        private double CosineSimilarity(
            List<float> a,
            List<float> b)
        {
            double dotProduct = 0;
            double magnitudeA = 0;
            double magnitudeB = 0;

            for (int i = 0; i < a.Count; i++)
            {
                dotProduct += a[i] * b[i];
                magnitudeA += a[i] * a[i];
                magnitudeB += b[i] * b[i];
            }

            if (magnitudeA == 0 || magnitudeB == 0)
                return 0;

            return dotProduct /
                (Math.Sqrt(magnitudeA) * Math.Sqrt(magnitudeB));
        }
    }
}
