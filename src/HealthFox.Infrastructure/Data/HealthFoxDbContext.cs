using HealthFox.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HealthFox.Infrastructure.Data;

/// <summary>
/// EF Core relational model replacing the legacy free DBF tables. The schema is
/// normalized: PATIENT/PROVIDER reference PAYTYPE/SVCCODE via foreign keys and
/// natural-key unique indexes preserve the legacy identifiers (MRN, NPI, etc.).
/// </summary>
public class HealthFoxDbContext : DbContext
{
    public HealthFoxDbContext(DbContextOptions<HealthFoxDbContext> options) : base(options) { }

    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Provider> Providers => Set<Provider>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<BillingCharge> Charges => Set<BillingCharge>();
    public DbSet<ServiceCode> ServiceCodes => Set<ServiceCode>();
    public DbSet<Payer> Payers => Set<Payer>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Payer>(e =>
        {
            e.ToTable("payers");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(4).IsRequired();
            e.Property(x => x.InsurancePercent).HasPrecision(6, 2);
        });

        b.Entity<ServiceCode>(e =>
        {
            e.ToTable("service_codes");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(6).IsRequired();
            e.Property(x => x.BaseFee).HasPrecision(10, 2);
        });

        b.Entity<Provider>(e =>
        {
            e.ToTable("providers");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Npi).IsUnique();
            e.Property(x => x.Npi).HasMaxLength(10).IsRequired();
        });

        b.Entity<Patient>(e =>
        {
            e.ToTable("patients");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Mrn).IsUnique();
            e.Property(x => x.Mrn).HasMaxLength(8).IsRequired();
            e.Property(x => x.Balance).HasPrecision(10, 2);
            e.Property(x => x.Sex).HasConversion<string>().HasMaxLength(10);
            e.HasOne(x => x.Payer)
                .WithMany()
                .HasPrincipalKey(p => p.Code)
                .HasForeignKey(x => x.PayerCode)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Appointment>(e =>
        {
            e.ToTable("appointments");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ApptId).IsUnique();
            e.HasIndex(x => new { x.ProviderNpi, x.Date });
            e.Property(x => x.ApptId).HasMaxLength(10).IsRequired();
            e.Property(x => x.Time).HasMaxLength(5).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.HasOne(x => x.Patient)
                .WithMany(p => p.Appointments)
                .HasPrincipalKey(p => p.Mrn)
                .HasForeignKey(x => x.PatientMrn)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Provider)
                .WithMany()
                .HasPrincipalKey(p => p.Npi)
                .HasForeignKey(x => x.ProviderNpi)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<BillingCharge>(e =>
        {
            e.ToTable("charges");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.BillId).IsUnique();
            e.HasIndex(x => x.PatientMrn);
            e.Property(x => x.BillId).HasMaxLength(10).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(8);
            e.Property(x => x.BaseFee).HasPrecision(10, 2);
            e.Property(x => x.InsuranceAdjustment).HasPrecision(10, 2);
            e.Property(x => x.InsurancePaid).HasPrecision(10, 2);
            e.Property(x => x.Tax).HasPrecision(10, 2);
            e.Property(x => x.PatientResponsibility).HasPrecision(10, 2);
            e.HasOne(x => x.Patient)
                .WithMany(p => p.Charges)
                .HasPrincipalKey(p => p.Mrn)
                .HasForeignKey(x => x.PatientMrn)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
