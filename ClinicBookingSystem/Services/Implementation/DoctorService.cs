using FinalProject.BLL.Helper;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;


namespace ClinicBookingSystem.Services.Implementation
{
    public class DoctorService : IDoctorService
    {
        private readonly ClinicDbContext clinicDbContext;
        private readonly UserManager<ApplicationUser> userManager;

        public DoctorService(ClinicDbContext clinicDbContext,UserManager<ApplicationUser> userManager)
        {
            this.clinicDbContext = clinicDbContext;
            this.userManager = userManager;
        }

        public async Task<bool> DeleteDoctor(int id)
        {
            var doctor = await clinicDbContext.Doctors.FirstOrDefaultAsync(d => d.Id == id);
            if (doctor == null)
                return false;
            clinicDbContext.Doctors.Remove(doctor);
            clinicDbContext.SaveChanges();
            return true;
        }

        #region GetAll Without Filter
        //public async Task<List<GetAllDoctorVM>> GetAll()
        //{
        //    var result = await clinicDbContext.Doctors.Select(d => new GetAllDoctorVM
        //    {
        //        Id = d.Id,
        //        FullName = d.FullName,
        //        Email = d.Email,
        //        PhoneNumber = d.PhoneNumber,
        //        Bio = d.Bio,
        //        ProfileImageUrl = d.ProfileImageUrl,
        //        ConsultationDurationMinutes = d.ConsultationDurationMinutes,
        //        IsActive = d.IsActive,
        //        SpecialtyName = d.Specialty.Name,
        //        SpecialtyDescription=d.Specialty.Description
        //    }).ToListAsync();

        //  return result;
        //}
        #endregion

        public async Task<List<GetAllDoctorVM>> GetAll(string? searchName = null, int? specialtyId = null)
        {
            var query = clinicDbContext.Doctors.AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchName))
            {
                var term = searchName.Trim();
                query = query.Where(d => d.FullName != null && EF.Functions.Like(d.FullName, $"%{term}%"));
            }

            if (specialtyId.HasValue && specialtyId.Value > 0)
            {
                query = query.Where(d => d.SpecialtyId == specialtyId.Value);
            }

            var result = await query.Select(d => new GetAllDoctorVM
            {
                Id = d.Id,
                FullName = d.FullName,
                Email = d.Email,
                PhoneNumber = d.PhoneNumber,
                Bio = d.Bio,
                ProfileImageUrl = d.ProfileImageUrl,
                ConsultationDurationMinutes = d.ConsultationDurationMinutes,
                IsActive = d.IsActive,
                SpecialtyId = d.SpecialtyId,
                SpecialtyName = d.Specialty.Name,
                SpecialtyDescription = d.Specialty.Description
            }).ToListAsync();

            return result;
        }



        public async Task<GetAllDoctorVM?> GetById(int id)
        {
            var doctor = await clinicDbContext.Doctors.Include(d => d.Specialty).FirstOrDefaultAsync(d => d.Id == id);
            if (doctor == null)
                return null;
            return new GetAllDoctorVM
            {
                Id = doctor.Id,
                FullName = doctor.FullName,
                Email = doctor.Email,
                PhoneNumber = doctor.PhoneNumber,
                Bio = doctor.Bio,
                ProfileImageUrl = doctor.ProfileImageUrl,
                ConsultationDurationMinutes = doctor.ConsultationDurationMinutes,
                IsActive = doctor.IsActive,
                SpecialtyName = doctor.Specialty?.Name
            };
        }

        public async Task<GetAllDoctorVM?> GetByUserId(string userId)
        {
            var doctor = await clinicDbContext.Doctors.Include(d => d.Specialty).FirstOrDefaultAsync(d => d.ApplicationUserId == userId);
            if (doctor == null)
                return null;
            return new GetAllDoctorVM
            {
                Id = doctor.Id,
                FullName = doctor.FullName,
                Email = doctor.Email,
                PhoneNumber = doctor.PhoneNumber,
                Bio = doctor.Bio,
                ProfileImageUrl = doctor.ProfileImageUrl,
                ConsultationDurationMinutes = doctor.ConsultationDurationMinutes,
                IsActive = doctor.IsActive,
                SpecialtyName = doctor.Specialty?.Name
            };
        }

        #region MakeDoctor Method (Old Version)
        //public async Task<bool> MakeDoctor(CreateDoctorVM createDoctorVM)
        //{
        //    var user = await clinicDbContext.Users
        //        .FirstOrDefaultAsync(u => u.Email == createDoctorVM.Email);

        //    var Doctor = new Doctor
        //    {
        //        FullName = createDoctorVM.FullName,
        //        Email = createDoctorVM.Email,
        //        PhoneNumber = createDoctorVM.PhoneNumber,
        //        Bio = createDoctorVM.Bio,
        //        ConsultationDurationMinutes = createDoctorVM.ConsultationDurationMinutes,
        //        SpecialtyId = createDoctorVM.SpecialtyId,
        //        ProfileImageUrl = Upload.UploadFile("Files", createDoctorVM.ProfileImage),
        //        ApplicationUserId = user?.Id
        //    };

        //    var result = await clinicDbContext.Doctors.AddAsync(Doctor);
        //    if (result != null)
        //    {
        //        await clinicDbContext.SaveChangesAsync();

        //        if (user != null)
        //        {
        //            await userManager.AddToRoleAsync(user, "Doctor");
        //        }
        //        return true;
        //    }
        //    return false;
        //}
        #endregion


        public async Task<bool> MakeDoctor(CreateDoctorVM createDoctorVM)
        {
            var user = !string.IsNullOrWhiteSpace(createDoctorVM.ApplicationUserId)
                ? await clinicDbContext.Users.FirstOrDefaultAsync(u => u.Id == createDoctorVM.ApplicationUserId)
                : await clinicDbContext.Users.FirstOrDefaultAsync(u => u.Email == createDoctorVM.Email);

            if (user == null)
                return false;

            var doctor = new Doctor
            {
                FullName = createDoctorVM.FullName,
                Email = createDoctorVM.Email,
                PhoneNumber = createDoctorVM.PhoneNumber,
                Bio = createDoctorVM.Bio,
                ConsultationDurationMinutes = createDoctorVM.ConsultationDurationMinutes > 0
                    ? createDoctorVM.ConsultationDurationMinutes
                    : 30,
                SpecialtyId = createDoctorVM.SpecialtyId,
                ProfileImageUrl = createDoctorVM.ProfileImage != null
                    ? Upload.UploadFile("Files", createDoctorVM.ProfileImage)
                    : string.Empty,
                ApplicationUserId = user.Id,
                IsActive = true
            };

            await clinicDbContext.Doctors.AddAsync(doctor);
            var saved = await clinicDbContext.SaveChangesAsync();

            if (saved > 0)
            {
                await userManager.AddToRoleAsync(user, "Doctor");
                return true;
            }

            return false;
        }


        public async Task<bool> ToggleActive(int id)
        {
            var doctor = await clinicDbContext.Doctors.FirstOrDefaultAsync(d => d.Id == id);
            if (doctor == null)
                return false;
            doctor.IsActive = !doctor.IsActive;
            clinicDbContext.SaveChanges();
            return true;
        }

        public async  Task<bool> UpdateDoctor(UpdateDoctorVM doctor)
        {
            var existingDoctor = await clinicDbContext.Doctors.FirstOrDefaultAsync(d => d.Id == doctor.Id);
            if (existingDoctor == null)
                return false;
            existingDoctor.FullName = doctor.FullName;
            existingDoctor.Email = doctor.Email;
            existingDoctor.PhoneNumber = doctor.PhoneNumber;
            existingDoctor.Bio = doctor.Bio;
            existingDoctor.ConsultationDurationMinutes = doctor.ConsultationDurationMinutes;
            existingDoctor.SpecialtyId = doctor.SpecialtyId;
            if (doctor.ProfileImage != null)
            {
                existingDoctor.ProfileImageUrl = Upload.UploadFile("Files", doctor.ProfileImage);
            }
            clinicDbContext.SaveChanges();
            return true;
        }
    }
}
