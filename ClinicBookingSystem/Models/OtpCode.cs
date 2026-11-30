namespace ClinicBookingSystem.Models
{
    public class OtpCode
    {

        public int Id { get; set; }
        public string Email { get; set; } = "";
        public string CodeHash { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsUsed { get; set; }
        public int Attempts { get; set; }

    }
}
