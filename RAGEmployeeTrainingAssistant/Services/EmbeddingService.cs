
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RAGEmployeeTrainingAssistant.Services
{
    public class EmbeddingService
    {
        public static string ModelName =>
            Environment.GetEnvironmentVariable("OLLAMA_EMBEDDING_MODEL") ?? "all-minilm";
        private readonly HttpClient _httpClient;

        public EmbeddingService()
        {
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("http://localhost:11434/")
            };
        }

        public async Task<List<float>> GenerateEmbeddingAsync(
            string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("Text cannot be empty.");

            var request = new
            {
                model = ModelName,
                prompt = text
            };

            HttpResponseMessage response =
                await _httpClient.PostAsJsonAsync(
                    "api/embeddings", request);

            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();

            var result = JsonSerializer.Deserialize<EmbeddingResponse>(
                json);

            if (result?.Embedding == null ||
                result.Embedding.Length == 0)
            {
                throw new Exception("Embedding generation failed.");
            }

            return result.Embedding.ToList();
        }

        private class EmbeddingResponse
        {
            [JsonPropertyName("embedding")]
            public float[]? Embedding { get; set; }
        }
    }
}
