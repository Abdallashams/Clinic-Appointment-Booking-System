using ClinicBookingSystem.ModelVM.ChatVM;

namespace ClinicBookingSystem.Services.Abstraction
{
    public interface IClinicChatService
    {
        Task<string> AskAsync(string message, List<ChatMessage> history);
    }
}
