using ClinicBookingSystem.ModelVM;
using ClinicBookingSystem.ModelVM.User;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;


namespace ClinicBookingSystem.Controllers
{
    public class AccountController : Controller
    {
        private readonly IUserService userService;
        private readonly IOtpService otpService;
        private readonly IDoctorService doctorService;
        private readonly ISpecialtyService specialtyService;

        public AccountController(IUserService userService,IOtpService otpService, IDoctorService doctorService, ISpecialtyService specialtyService)
        {
            this.userService = userService;
            this.otpService = otpService;
            this.doctorService = doctorService;
            this.specialtyService = specialtyService;
        }

        #region Old Registration Code (Commented Out)
        //[HttpGet]
        //public IActionResult Register()
        //{
        //    return View();
        //}
        //[HttpPost]
        //public async Task<IActionResult> Register(RegisterVm user)
        //{
        //    if (ModelState.IsValid)
        //    {
        //        try
        //        {
        //            await userService.CreateUserAsync(user);
        //            return RedirectToAction("Index", "Home");
        //        }
        //        catch (Exception ex)
        //        {
        //            ModelState.AddModelError(string.Empty, ex.Message);
        //        }
        //    }
        //    return View(user);
        //}

        #endregion



        // Start New Registration Code

        private async Task LoadSpecialtiesAsync(RegisterVm vm)
        {
            var items = await specialtyService.GetAllAsync();
            vm.Specialties = items.Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = s.Name
            });
        }

        [HttpGet]
        public async Task<IActionResult> Register()
        {
            var vm = new RegisterVm();
            await LoadSpecialtiesAsync(vm);
            return View(vm);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterVm vm)
        {
            vm.Role = vm.Role == "Doctor" ? "Doctor" : "Patient";
            if (vm.Role == "Patient")
                vm.SpecialtyId = null;

            if (vm.Role == "Doctor" && !vm.SpecialtyId.HasValue)
                ModelState.AddModelError(nameof(vm.SpecialtyId), "Please select a specialty.");

            if (!ModelState.IsValid)
            {
                await LoadSpecialtiesAsync(vm);
                return View(vm);
            }

            try
            {
                var (succeeded, userId, errors) = await userService.CreateRegisterUserAsync(vm);
                if (!succeeded || string.IsNullOrEmpty(userId))
                {
                    foreach (var err in errors)
                        ModelState.AddModelError(string.Empty, err);

                    await LoadSpecialtiesAsync(vm);
                    return View(vm);
                }

                if (vm.Role == "Doctor")
                {
                    var doctorVm = new CreateDoctorVM
                    {
                        FullName = vm.FullName,
                        Email = vm.Email.Trim(),
                        PhoneNumber = vm.PhoneNumber,
                        SpecialtyId = vm.SpecialtyId!.Value,
                        ConsultationDurationMinutes = 30,
                        ApplicationUserId = userId
                    };

                    var doctorCreated = await doctorService.MakeDoctor(doctorVm);
                    if (!doctorCreated)
                    {
                        await userService.DeleteUserAsync(userId);
                        ModelState.AddModelError(string.Empty, "Could not complete doctor registration.");
                        await LoadSpecialtiesAsync(vm);
                        return View(vm);
                    }
                }

                // الـ OTP بدل الدخول المباشر: الحساب اتعمل (والبروفايل لو دكتور)،
                // والدخول بيحصل في VerifyOtp بعد ما الكود يتأكد.
                var (sent, error) = await otpService.RequestCodeAsync(vm.Email.Trim());
                if (!sent)
                {
                    TempData["OtpError"] = error ?? "We couldn't send the email. Check the SMTP settings and try again.";
                }
                return RedirectToAction(nameof(VerifyOtp), new { email = vm.Email.Trim() });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            await LoadSpecialtiesAsync(vm);
            return View(vm);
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
