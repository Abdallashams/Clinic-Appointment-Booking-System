
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;




namespace ClinicBookingSystem.Services.Implementation
{
    public class OtpService : IOtpService
    {
        private const int CodeLifetimeMinutes = 5;
        private const int MaxAttempts = 5;
        private const int ResendCooldownSeconds = 60;

        private readonly ClinicDbContext _db;
        private readonly IEmailService _emailService;

        public OtpService(ClinicDbContext db, IEmailService emailService)
        {
            _db = db;
            _emailService = emailService;
        }

        public async Task<(bool Sent, string? Error)> RequestCodeAsync(string email)
        {
            email = email.Trim().ToLowerInvariant();

            var latest = await _db.OtpCodes
                .Where(c => c.Email == email && !c.IsUsed)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync();

            if (latest != null && (DateTime.UtcNow - latest.CreatedAt).TotalSeconds < ResendCooldownSeconds)
                return (false, "Please wait a minute before requesting a new code.");

            // A new code invalidates any previous unused code for this email.
            var old = await _db.OtpCodes.Where(c => c.Email == email && !c.IsUsed).ToListAsync();
            foreach (var c in old) c.IsUsed = true;

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

            var entry = new OtpCode
            {
                Email = email,
                CodeHash = Hash(code),
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddMinutes(CodeLifetimeMinutes),
                IsUsed = false,
                Attempts = 0
            };
            _db.OtpCodes.Add(entry);
            await _db.SaveChangesAsync();

            try
            {
                await _emailService.SendAsync(email, "ClinicCare — your sign-in code",
                    "Your ClinicCare sign-in code is: " + code + "\n" +
                    "It expires in " + CodeLifetimeMinutes + " minutes. " +
                    "If you didn't request it, just ignore this email.");
            }
            catch
            {
                // Email failed: don't leave a code the user can never receive.
                entry.IsUsed = true;
                await _db.SaveChangesAsync();
                return (false, "We couldn't send the email. Check the SMTP settings and try again.");
            }

            return (true, null);
        }

        public async Task<(bool Ok, string? Error)> VerifyCodeAsync(string email, string code)
        {
            email = email.Trim().ToLowerInvariant();
            code = (code ?? "").Trim();

            var entry = await _db.OtpCodes
                .Where(c => c.Email == email && !c.IsUsed)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync();

            if (entry == null)
                return (false, "This code is invalid or has expired. Request a new one.");

            if (DateTime.UtcNow > entry.ExpiresAt)
            {
                entry.IsUsed = true;
                await _db.SaveChangesAsync();
                return (false, "This code has expired. Request a new one.");
            }

            if (!Matches(code, entry.CodeHash))
            {
                entry.Attempts++;
                if (entry.Attempts >= MaxAttempts) entry.IsUsed = true;
                await _db.SaveChangesAsync();
                return (false, entry.Attempts >= MaxAttempts
                    ? "Too many wrong attempts. Request a new code."
                    : "Wrong code. Please try again.");
            }

            entry.IsUsed = true;
            await _db.SaveChangesAsync();
            return (true, null);
        }

        private static string Hash(string code)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(code));
            return Convert.ToHexString(bytes);
        }

        private static bool Matches(string code, string hash)
        {
            var a = SHA256.HashData(Encoding.UTF8.GetBytes(code));
            var b = Convert.FromHexString(hash);
            return CryptographicOperations.FixedTimeEquals(a, b);
        }
    }
}
