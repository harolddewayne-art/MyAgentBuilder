using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.AgentFramework
{
    public static class AgentClient
    {
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(120) };
        private static readonly JsonSerializerOptions _jsonOpts = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static string ApiKey { get; set; } = string.Empty;
        public static string Model { get; set; } = "claude-sonnet-4-6";

        public static async Task<string> SendPromptAsync(
            string agentType,
            string userContent,
            string? systemPrompt = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(ApiKey))
                return $"[{agentType}]: No API key configured. Enter your Anthropic API key and re-launch.";

            var payload = new AnthropicRequest
            {
                Model = Model,
                MaxTokens = 4096,
                System = string.IsNullOrWhiteSpace(systemPrompt) ? null : systemPrompt,
                Messages = new[] { new Message { Role = "user", Content = userContent } }
            };

            var json = JsonSerializer.Serialize(payload, _jsonOpts);

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
            req.Headers.Add("x-api-key", ApiKey);
            req.Headers.Add("anthropic-version", "2023-06-01");
            req.Content = new StringContent(json, Encoding.UTF8, "application/json");

            using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
                return $"[{agentType}] API error {(int)resp.StatusCode}: {body}";

            using var doc = JsonDocument.Parse(body);
            return doc.RootElement
                .GetProperty("content")[0]
                .GetProperty("text")
                .GetString() ?? string.Empty;
        }

        private sealed class AnthropicRequest
        {
            [JsonPropertyName("model")]      public string    Model     { get; set; } = string.Empty;
            [JsonPropertyName("max_tokens")] public int       MaxTokens { get; set; }
            [JsonPropertyName("system")]     public string?   System    { get; set; }
            [JsonPropertyName("messages")]   public Message[] Messages  { get; set; } = Array.Empty<Message>();
        }

        private sealed class Message
        {
            [JsonPropertyName("role")]    public string Role    { get; set; } = string.Empty;
            [JsonPropertyName("content")] public string Content { get; set; } = string.Empty;
        }
    }
}
