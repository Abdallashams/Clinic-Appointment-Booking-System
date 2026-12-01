using ClinicBookingSystem.ModelVM.ChatVM;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBookingSystem.Controllers
{
    public class AiController : Controller
    {
        private readonly IClinicChatService chatService;

        public AiController(IClinicChatService chatService)
        {
            this.chatService = chatService;
        }
        [HttpGet]
        public IActionResult Chat()
        {
            return View();
        }
        [HttpPost]
        public async Task<IActionResult> ChatSend([FromBody] ChatRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Message))
                return Json(new ChatResponse { Reply = "اكتب سؤالك الأول." });

            var reply = await chatService.AskAsync(
                request.Message.Trim(),
                request.History ?? new List<ChatMessage>());

            return Json(new ChatResponse { Reply = reply });
        }
    }
}
