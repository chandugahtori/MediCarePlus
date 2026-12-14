using Healthcare.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Healthcare.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<PreAuthorization> PreAuthorizations => Set<PreAuthorization>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<DoctorProfile> DoctorProfiles => Set<DoctorProfile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---------- Users ----------
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users", t => t.HasCheckConstraint("CK_Users_Role", "[Role] IN ('Admin','Doctor','Patient','FrontDesk')"));
            e.HasKey(u => u.Id);
            e.Property(u => u.Id).UseIdentityColumn();
            e.Property(u => u.FullName).IsRequired().HasMaxLength(120);
            e.Property(u => u.Email).IsRequired().HasMaxLength(256);
            e.Property(u => u.PasswordHash).IsRequired().HasMaxLength(500);
            e.Property(u => u.Role).IsRequired().HasMaxLength(32);
            e.Property(u => u.Phone).HasMaxLength(32);
            e.Property(u => u.IsActive).HasDefaultValue(true);
            e.Property(u => u.CreatedAt).HasDefaultValueSql("GETDATE()");
            e.HasIndex(u => u.Email).IsUnique().HasDatabaseName("IX_Users_Email");
            e.HasIndex(u => u.Role).HasDatabaseName("IX_Users_Role");
        });

        // ---------- Patients ----------
        modelBuilder.Entity<Patient>(e =>
        {
            e.ToTable("Patients", t => t.HasCheckConstraint("CK_Patients_Age", "[Age] >= 0 AND [Age] <= 130"));
            e.HasKey(p => p.PatientId);
            e.Property(p => p.PatientId).UseIdentityColumn(1001, 1);
            e.Property(p => p.MRN).IsRequired().HasMaxLength(20);
            e.Property(p => p.FirstName).IsRequired().HasMaxLength(80);
            e.Property(p => p.LastName).IsRequired().HasMaxLength(80);
            e.Property(p => p.DOB).HasColumnType("date");
            e.Property(p => p.Age);
            e.Property(p => p.Gender).HasConversion<int>();
            e.Property(p => p.BloodGroup).HasMaxLength(8);
            e.Property(p => p.Phone).HasMaxLength(32);
            e.Property(p => p.Email).HasMaxLength(256);
            e.Property(p => p.Address).HasMaxLength(300);
            e.Property(p => p.City).HasMaxLength(80);
            e.Property(p => p.State).HasMaxLength(80);
            e.Property(p => p.Zip).HasMaxLength(16);
            e.Property(p => p.EmergencyContactName).HasMaxLength(120);
            e.Property(p => p.EmergencyContactPhone).HasMaxLength(32);
            e.Property(p => p.InsuranceProvider).HasMaxLength(160);
            e.Property(p => p.InsuranceNumber).HasMaxLength(64);
            e.Property(p => p.RegistrationDate).HasDefaultValueSql("GETDATE()");
            e.Property(p => p.Status).HasConversion<int>();
            e.HasIndex(p => p.MRN).IsUnique().HasDatabaseName("IX_Patients_MRN");
            e.HasIndex(p => p.LastName).HasDatabaseName("IX_Patients_LastName");
            e.HasIndex(p => p.Phone).HasDatabaseName("IX_Patients_Phone");
            e.HasIndex(p => p.RegistrationDate).HasDatabaseName("IX_Patients_RegistrationDate");
            e.HasOne(p => p.RegisteredByUser)
                .WithMany(u => u.RegisteredPatients)
                .HasForeignKey(p => p.RegisteredBy)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // ---------- PreAuthorizations ----------
        modelBuilder.Entity<PreAuthorization>(e =>
        {
            e.ToTable("PreAuthorizations", t =>
            {
                t.HasCheckConstraint("CK_PreAuths_Status", "[Status] IN (0,1,2,3)");
                t.HasCheckConstraint("CK_PreAuths_Cost", "[EstimatedCost] >= 0");
            });
            e.HasKey(p => p.Id);
            e.Property(p => p.Id).UseIdentityColumn();
            e.Property(p => p.InsuranceProvider).IsRequired().HasMaxLength(160);
            e.Property(p => p.PolicyNumber).HasMaxLength(64);
            e.Property(p => p.RequestedProcedure).IsRequired().HasMaxLength(200);
            e.Property(p => p.DiagnosisCode).IsRequired().HasMaxLength(16);
            e.Property(p => p.EstimatedCost).HasColumnType("decimal(12,2)");
            e.Property(p => p.DoctorName).IsRequired().HasMaxLength(160);
            e.Property(p => p.RequestDate).HasDefaultValueSql("GETDATE()");
            e.Property(p => p.Status).HasConversion<int>();
            e.Property(p => p.Notes).HasMaxLength(1000);
            e.Property(p => p.DocumentRefs).HasMaxLength(1000);
            e.Property(p => p.CreatedAt).HasDefaultValueSql("GETDATE()");
            e.Property(p => p.DecidedBy).HasMaxLength(256);
            e.HasOne(p => p.Patient)
                .WithMany(pat => pat.PreAuthorizations)
                .HasForeignKey(p => p.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => p.PatientId).HasDatabaseName("IX_PreAuths_PatientId");
            e.HasIndex(p => p.Status).HasDatabaseName("IX_PreAuths_Status");
            e.HasIndex(p => p.RequestDate).HasDatabaseName("IX_PreAuths_RequestDate");
        });

        // ---------- Appointments ----------
        modelBuilder.Entity<Appointment>(e =>
        {
            e.ToTable("Appointments", t => t.HasCheckConstraint("CK_Appointments_Status", "[Status] IN (0,1,2,3)"));
            e.HasKey(a => a.Id);
            e.Property(a => a.Id).UseIdentityColumn();
            e.Property(a => a.TimeSlot).IsRequired().HasMaxLength(20);
            e.Property(a => a.Reason).HasMaxLength(500);
            e.Property(a => a.Status).HasConversion<int>();
            e.Property(a => a.CreatedAt).HasDefaultValueSql("GETDATE()");
            e.Property(a => a.Date).HasColumnType("date");
            e.HasOne(a => a.Patient)
                .WithMany(p => p.Appointments)
                .HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Doctor)
                .WithMany()
                .HasForeignKey(a => a.DoctorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(a => a.PatientId).HasDatabaseName("IX_Appointments_PatientId");
            e.HasIndex(a => new { a.DoctorId, a.Date }).HasDatabaseName("IX_Appointments_Doctor_Date");
        });

        // ---------- DoctorProfiles ----------
        modelBuilder.Entity<DoctorProfile>(e =>
        {
            e.ToTable("DoctorProfiles", t => t.HasCheckConstraint("CK_DoctorProfiles_Fee", "[ConsultationFee] >= 0"));
            e.HasKey(d => d.Id);
            e.Property(d => d.Id).UseIdentityColumn();
            e.Property(d => d.Specialty).IsRequired().HasMaxLength(120);
            e.Property(d => d.LicenseNumber).IsRequired().HasMaxLength(64);
            e.Property(d => d.ConsultationFee).HasColumnType("decimal(10,2)");
            e.HasOne(d => d.User)
                .WithOne(u => u.DoctorProfile)
                .HasForeignKey<DoctorProfile>(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(d => d.UserId).IsUnique().HasDatabaseName("IX_DoctorProfiles_UserId");
            e.HasIndex(d => d.LicenseNumber).IsUnique().HasDatabaseName("IX_DoctorProfiles_License");
        });
    }
}
