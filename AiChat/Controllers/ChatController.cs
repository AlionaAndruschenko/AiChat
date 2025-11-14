using System.Text;
using System.Text.Json;
using AiChat.Services;
using Microsoft.AspNetCore.Mvc;

namespace AiChat.Controllers   
{
    public class ChatController : Controller
    {
        private readonly OpenAiChatService _chatService;

        public ChatController(OpenAiChatService chatService)
        {
            _chatService = chatService;
        }

        // GET: /Chat
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet("/chat/stream")]
        public async Task Stream(string? prompt, CancellationToken ct)
        {
        
            Response.Headers["Content-Type"] = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["X-Accel-Buffering"] = "no";

            await Response.Body.FlushAsync(ct);

           
            await SendEventAsync(new
            {
                type = "status",
                role = "assistant",
                content = "ШІ думає над відповіддю…"
            }, ct);

            try
            {
              
                var answer = await _chatService.AskAsync(prompt ?? string.Empty, ct);

                
                const int chunkSize = 40;
                for (int i = 0; i < answer.Length; i += chunkSize)
                {
                    var part = answer.Substring(i, Math.Min(chunkSize, answer.Length - i));

                    await SendEventAsync(new
                    {
                        type = "chunk",
                        role = "assistant",
                        content = part
                    }, ct);
                }

            
                await SendEventAsync(new
                {
                    type = "end"
                }, ct);
            }
            catch (Exception ex)
            {
               
                var errorText = BuildFriendlyError(ex);

                await SendEventAsync(new
                {
                    type = "final",
                    role = "assistant",
                    content = errorText
                }, ct);

                await SendEventAsync(new
                {
                    type = "end"
                }, ct);
            }
        }

    
        private string BuildFriendlyError(Exception ex)
        {
            var msg = ex.Message ?? string.Empty;

            if (msg.Contains("429") || msg.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase)
                                     || msg.Contains("insufficient_quota", StringComparison.OrdinalIgnoreCase))
            {
                return "😔 OpenAI повернув помилку 429 (Too Many Requests). " +
                       "Схоже, закінчився безкоштовний ліміт або сервіс тимчасово перевантажений.";
            }

           
            return "😔 Виникла помилка під час звернення до ШІ-моделі. " +
                   "Інтеграція з API реалізована, але відповідь зараз не може бути отримана.";
        }

        private async Task SendEventAsync(object payload, CancellationToken ct)
        {
            var json = JsonSerializer.Serialize(payload);
            var data = $"data: {json}\n\n";

            var bytes = Encoding.UTF8.GetBytes(data);
            await Response.Body.WriteAsync(bytes, 0, bytes.Length, ct);
            await Response.Body.FlushAsync(ct);
        }
    }
}
