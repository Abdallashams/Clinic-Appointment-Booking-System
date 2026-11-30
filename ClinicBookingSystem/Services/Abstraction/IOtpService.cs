namespace ClinicBookingSystem.Services.Abstraction
{
    public interface IOtpService
    {
        Task<(bool Sent, string? Error)> RequestCodeAsync(string email);
        Task<(bool Ok, string? Error)> VerifyCodeAsync(string email, string code);

    }
}
