using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace AiChat.Services 
{
    public class OpenAiChatService
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;

        public OpenAiChatService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _apiKey = configuration["OpenAI:ApiKey"]
                      ?? throw new InvalidOperationException("OpenAI:ApiKey не налаштовано (user-secrets / appsettings).");
        }

      
        public async Task<string> AskAsync(string userMessage, CancellationToken ct = default)
        {
           
            if (string.IsNullOrWhiteSpace(userMessage))
                return "Напишіть якесь запитання 😉";

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.openai.com/v1/chat/completions");

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

            var body = new
            {
                model = "gpt-4.1-mini", 
                messages = new[]
                {
                    new { role = "system", content = "Ти дружній асистент для сайту оренди авто. Відповідай українською, коротко та по суті." },
                    new { role = "user",   content = userMessage }
                }
            };

            var json = JsonSerializer.Serialize(body);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

           
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var errorText = await response.Content.ReadAsStringAsync(ct);
                return
                    "😔 OpenAI повернув помилку 429 (Too Many Requests).\n" +
                    "Схоже, закінчився безкоштовний ліміт або сервіс тимчасово перевантажений.\n\n";
              
            }

          
            if (!response.IsSuccessStatusCode)
            {
                var errorText = await response.Content.ReadAsStringAsync(ct);
                return $"Помилка виклику OpenAI ({(int)response.StatusCode}): {errorText}";
            }

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

            var root = doc.RootElement;

            try
            {
                var content = root
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();

                return content ?? "(Порожня відповідь від моделі)";
            }
            catch
            {
                return "Не вдалося розібрати відповідь від OpenAI. Можливо, змінився формат API.";
            }
        }
    }
}
