using Healthcare.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Healthcare.Api.Data;

/// <summary>
/// Idempotent startup seeder: creates the super-admin, a doctor, a front-desk
/// account, a patient login, sample patients and sample pre-authorizations.
/// Safe to run on every boot — it only inserts when the Users table is empty.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("DbSeeder");
        try
        {
            var context = services.GetRequiredService<AppDbContext>();

            var pending = (await context.Database.GetPendingMigrationsAsync()).ToList();
            var applied = (await context.Database.GetAppliedMigrationsAsync()).ToList();

            if (pending.Count > 0)
            {
                // Migrations exist and have not been applied yet.
                await context.Database.MigrateAsync();
            }
            else if (applied.Count == 0 && pending.Count == 0)
            {
                // Fresh clone: `dotnet ef migrations add` was never run, so there are no
                // migrations to apply. Create the schema directly from the model. (If the
                // database was built with the raw SQL scripts, users already exist and the
                // seed step below detects them and skips.)
                await context.Database.EnsureCreatedAsync();
            }

            if (await context.Users.AnyAsync())
            {
                logger.LogInformation("Seed skipped: users already present.");
                return;
            }

            var admin = new User
            {
                FullName = "System Administrator",
                Email = "admin@medicareplus.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                Role = UserRoles.Admin,
                Phone = "+1-555-0100",
                IsActive = true
            };

            var doctor = new User
            {
                FullName = "Dr. Sarah Chen",
                Email = "doctor@medicareplus.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Doctor@123"),
                Role = UserRoles.Doctor,
                Phone = "+1-555-0111",
                IsActive = true
            };

            var frontDesk = new User
            {
                FullName = "Ravi Kumar",
                Email = "frontdesk@medicareplus.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("FrontDesk@123"),
                Role = UserRoles.FrontDesk,
                Phone = "+1-555-0122",
                IsActive = true
            };

            var patientUser = new User
            {
                FullName = "John Doe",
                Email = "patient@medicareplus.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Patient@123"),
                Role = UserRoles.Patient,
                Phone = "+1-555-0133",
                IsActive = true
            };

            var doctorProfile = new DoctorProfile
            {
                UserId = 0, // will be set after save
                Specialty = "Internal Medicine",
                LicenseNumber = "LIC-MD-44821",
                ConsultationFee = 250.00m
            };

            context.Users.AddRange(admin, doctor, frontDesk, patientUser);
            await context.SaveChangesAsync();

            doctorProfile.UserId = doctor.Id;
            context.DoctorProfiles.Add(doctorProfile);
            await context.SaveChangesAsync();

            var today = DateTime.Now;
            var samplePatients = new List<Patient>
            {
                new()
                {
                    MRN = "MRN000101", FirstName = "John", LastName = "Doe",
                    DOB = new DateTime(1985, 3, 14), Age = 40, Gender = Gender.Male,
                    BloodGroup = "O+", Phone = "+1-555-0201", Email = "johndoe@example.com",
                    Address = "12 Maple Street", City = "Springfield", State = "IL", Zip = "62701",
                    EmergencyContactName = "Jane Doe", EmergencyContactPhone = "+1-555-0202",
                    InsuranceProvider = "BlueCross BlueShield", InsuranceNumber = "BCBS-884211",
                    RegisteredBy = frontDesk.Id, RegistrationDate = today.AddDays(-12),
                    Status = PatientStatus.Active
                },
                new()
                {
                    MRN = "MRN000102", FirstName = "Maria", LastName = "Garcia",
                    DOB = new DateTime(1992, 7, 22), Age = 33, Gender = Gender.Female,
                    BloodGroup = "A-", Phone = "+1-555-0203", Email = "maria.garcia@example.com",
                    Address = "45 Oak Avenue", City = "Springfield", State = "IL", Zip = "62702",
                    EmergencyContactName = "Luis Garcia", EmergencyContactPhone = "+1-555-0204",
                    InsuranceProvider = "Aetna", InsuranceNumber = "AET-552903",
                    RegisteredBy = frontDesk.Id, RegistrationDate = today.AddDays(-5),
                    Status = PatientStatus.Active
                },
                new()
                {
                    MRN = "MRN000103", FirstName = "Amit", LastName = "Sharma",
                    DOB = new DateTime(1978, 11, 3), Age = 47, Gender = Gender.Male,
                    BloodGroup = "B+", Phone = "+1-555-0205",
                    Address = "78 Pine Road", City = "Decatur", State = "IL", Zip = "62521",
                    EmergencyContactName = "Priya Sharma", EmergencyContactPhone = "+1-555-0206",
                    InsuranceProvider = "UnitedHealth", InsuranceNumber = "UHC-117446",
                    RegisteredBy = admin.Id, RegistrationDate = today,
                    Status = PatientStatus.Active
                },
                new()
                {
                    MRN = "MRN000104", FirstName = "Emily", LastName = "Watson",
                    DOB = new DateTime(2001, 1, 30), Age = 24, Gender = Gender.Female,
                    BloodGroup = "AB+", Phone = "+1-555-0207", Email = "emily.watson@example.com",
                    Address = "9 Birch Lane", City = "Chatham", State = "IL", Zip = "62629",
                    EmergencyContactName = "Mark Watson", EmergencyContactPhone = "+1-555-0208",
                    InsuranceProvider = "Cigna", InsuranceNumber = "CIG-990312",
                    RegisteredBy = frontDesk.Id, RegistrationDate = today.AddDays(-2),
                    Status = PatientStatus.Active
                },
                new()
                {
                    MRN = "MRN000105", FirstName = "Robert", LastName = "Osei",
                    DOB = new DateTime(1965, 9, 18), Age = 60, Gender = Gender.Male,
                    BloodGroup = "O-", Phone = "+1-555-0209",
                    Address = "301 Elm Court", City = "Springfield", State = "IL", Zip = "62704",
                    EmergencyContactName = "Grace Osei", EmergencyContactPhone = "+1-555-0210",
                    InsuranceProvider = "BlueCross BlueShield", InsuranceNumber = "BCBS-443017",
                    RegisteredBy = frontDesk.Id, RegistrationDate = today.AddDays(-1),
                    Status = PatientStatus.Active
                }
            };

            context.Patients.AddRange(samplePatients);
            await context.SaveChangesAsync();

            context.PreAuthorizations.AddRange(
                new PreAuthorization
                {
                    PatientId = samplePatients[0].PatientId,
                    InsuranceProvider = "BlueCross BlueShield",
                    PolicyNumber = "BCBS-884211",
                    RequestedProcedure = "MRI - Lumbar Spine",
                    DiagnosisCode = "M54.5",
                    EstimatedCost = 1800.00m,
                    DoctorName = "Dr. Sarah Chen",
                    RequestDate = today.AddDays(-6),
                    Status = PreAuthStatus.Pending,
                    Notes = "Chronic lower back pain, conservative therapy failed.",
                    DocumentRefs = "referral.pdf;mri-order.pdf"
                },
                new PreAuthorization
                {
                    PatientId = samplePatients[1].PatientId,
                    InsuranceProvider = "Aetna",
                    PolicyNumber = "AET-552903",
                    RequestedProcedure = "Appendectomy (Laparoscopic)",
                    DiagnosisCode = "K35.80",
                    EstimatedCost = 9500.00m,
                    DoctorName = "Dr. Sarah Chen",
                    RequestDate = today.AddDays(-3),
                    Status = PreAuthStatus.Approved,
                    Notes = "Urgent — approved same day.",
                    DocumentRefs = "er-report.pdf",
                    DecidedBy = "admin@medicareplus.com",
                    DecidedAt = today.AddDays(-2)
                },
                new PreAuthorization
                {
                    PatientId = samplePatients[4].PatientId,
                    InsuranceProvider = "BlueCross BlueShield",
                    PolicyNumber = "BCBS-443017",
                    RequestedProcedure = "Coronary Angiogram",
                    DiagnosisCode = "I25.10",
                    EstimatedCost = 4200.00m,
                    DoctorName = "Dr. Sarah Chen",
                    RequestDate = today.AddDays(-1),
                    Status = PreAuthStatus.Draft,
                    Notes = "Draft — awaiting cardiology consult notes.",
                    DocumentRefs = "ecg.pdf"
                });

            await context.SaveChangesAsync();
            logger.LogInformation(
                "Seed complete: 4 users, 1 doctor profile, 5 patients, 3 pre-authorizations. " +
                "Logins: admin@medicareplus.com / Admin@123, doctor@medicareplus.com / Doctor@123, " +
                "frontdesk@medicareplus.com / FrontDesk@123, patient@medicareplus.com / Patient@123.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Seeding failed. The API will keep starting, but data may be missing.");
            throw;
        }
    }
}
