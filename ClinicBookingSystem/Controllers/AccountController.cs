using ClinicBookingSystem.ModelVM;
using ClinicBookingSystem.ModelVM.User;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ClinicBookingSystem.Controllers
{
    public class AccountController : Controller
    {
        private readonly IUserService userService;
        private readonly IOtpService otpService;

        public AccountController(IUserService userService,IOtpService otpService)
        {
            this.userService = userService;
            this.otpService = otpService;
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterVm user)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await userService.CreateUserAsync(user);

                    
                    var (sent, error) = await otpService.RequestCodeAsync(user.Email);
                    if (!sent)
                    {
                      
                        TempData["OtpInfo"] = error ?? "We couldn't send the email. Check the SMTP settings and try again.";
                    }
                    return RedirectToAction(nameof(VerifyOtp), new { email = user.Email });
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }
            return View(user);
        }
        [HttpGet] 
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginVM user)
        {
            if (!ModelState.IsValid)
                return View(user);

            var result = await userService.LoginAsync(user);

            if (result.Succeeded)
            {
                var (sent, error) = await otpService.RequestCodeAsync(user.Email);
                if (!sent)
                {
                    ModelState.AddModelError("", error ?? "Couldn't send the code. Try again.");
                    return View(user);
                }
                TempData["OtpInfo"] = "We sent a 6-digit code to " + user.Email + ". It expires in 5 minutes.";
                return RedirectToAction(nameof(VerifyOtp), new { email = user.Email });
            }

            if (result.IsLockedOut)
                ModelState.AddModelError(nameof(VerifyOtp), "Your account is locked.");

            else if (result.IsNotAllowed)
                ModelState.AddModelError("", "Login is not allowed.");

            else
                ModelState.AddModelError("", "Invalid email or password.");

            return View(user);
        }
        [HttpGet]
        public IActionResult VerifyOtp(string email)
        {
            return View(new VerifyOtpVM { Email = email ?? "" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyOtp(VerifyOtpVM vm)
        {
            if (!ModelState.IsValid) return View(vm);

            var (ok, error) = await otpService.VerifyCodeAsync(vm.Email, vm.Code);
            if (!ok)
            {
                ModelState.AddModelError(string.Empty, error ?? "Invalid code.");
                return View(vm);
            }

            if (!await userService.SignInAsync(vm.Email))
            {
                ModelState.AddModelError(string.Empty, "Invalid code.");
                return View(vm);
            }

            return RedirectToAction("Index", "Home"); // ← same destination as your Login POST
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendOtp(string email)
        {
            var (sent, error) = await otpService.RequestCodeAsync(email ?? "");
            TempData["OtpInfo"] = sent
                ? "A new code was sent."
                : (error ?? "Couldn't send the code. Try again.");
            return RedirectToAction(nameof(VerifyOtp), new { email });
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await userService.SignOutAsync();

            return RedirectToAction("Login", "Account");
        }
    }
}
