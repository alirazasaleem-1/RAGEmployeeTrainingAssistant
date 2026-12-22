
namespace RAGEmployeeTrainingAssistant.Services
{
    public class TextChunker
    {
        public List<string> SplitText(
            string text,
            int chunkSize = 1000,
            int overlap = 150)
        {
            List<string> chunks = new List<string>();

            if (string.IsNullOrWhiteSpace(text))
                return chunks;

            if (overlap < 0 || overlap >= chunkSize)
                throw new ArgumentException("Invalid overlap.");

            int start = 0;

            while (start < text.Length)
            {
                int length = Math.Min(
                    chunkSize,
                    text.Length - start);

                string chunk = text.Substring(start, length).Trim();

                if (!string.IsNullOrWhiteSpace(chunk))
                    chunks.Add(chunk);

                start += chunkSize - overlap;
            }

            return chunks;
        }
    }
}
