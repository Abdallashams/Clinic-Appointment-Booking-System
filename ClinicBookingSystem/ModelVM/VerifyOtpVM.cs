namespace ClinicBookingSystem.ModelVM
{
    public class VerifyOtpVM
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Enter the 6-digit code.")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "The code must be 6 digits.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "The code must be 6 digits.")]
        public string Code { get; set; } = "";

    }
}
