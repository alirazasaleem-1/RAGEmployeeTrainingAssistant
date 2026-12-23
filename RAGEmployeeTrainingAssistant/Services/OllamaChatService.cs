
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RAGEmployeeTrainingAssistant.Services
{
    public class OllamaChatService
    {
        private readonly HttpClient _httpClient;

        public OllamaChatService()
        {
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("http://localhost:11434/"),
                Timeout = TimeSpan.FromMinutes(5)
            };
        }

        public async Task<string> GenerateAnswerAsync(
            string question,
            string context)
        {
            var request = new
            {
                model = Environment.GetEnvironmentVariable("OLLAMA_CHAT_MODEL") ?? "qwen2.5:1.5b",
                stream = false,
                options = new { temperature = 0, seed = 42 },
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = @"You are an employee training assistant.
Answer questions using ONLY the provided context.
If the answer is not available in the context,
clearly say that the information was not found.
Do not invent policies or information."
                    },
                    new
                    {
                        role = "user",
                        content = $@"Context:
{context}

Question:
{question}

Provide a clear and concise answer based on the context."
                    }
                }
            };

            var response = await _httpClient.PostAsJsonAsync(
                "api/chat", request);

            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();

            var result = JsonSerializer.Deserialize<ChatResponse>(json);

            return result?.Message?.Content
                ?? "Unable to generate an answer.";
        }

        private class ChatResponse
        {
            [JsonPropertyName("message")]
            public ChatMessage? Message { get; set; }
        }

        private class ChatMessage
        {
            [JsonPropertyName("content")]
            public string? Content { get; set; }
        }
    }
}
