using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HealthFox.Infrastructure.Data;

/// <summary>
/// Seeds the modern database with the same SYNTHETIC demo data the legacy
/// GENDATA.PRG produces, so the API/Blazor app is runnable without first
/// running the DBF migrator. Charges for completed visits are computed with the
/// real <see cref="ChargeCalculator"/> so the seed stays consistent with BR-06..BR-10.
/// </summary>
public static class DataSeeder
{
    public static async Task SeedAsync(HealthFoxDbContext db, CancellationToken ct = default)
    {
        if (await db.Payers.AnyAsync(ct))
            return; // already seeded / migrated

        var today = DateOnly.FromDateTime(DateTime.Today);

        var payers = new List<Payer>
        {
            new() { Code = "OHIP", Name = "Ontario Health Insurance Plan", InsurancePercent = 100, IsProvincial = true },
            new() { Code = "RAMQ", Name = "Regie assurance maladie Quebec", InsurancePercent = 100, IsProvincial = true },
            new() { Code = "SUNL", Name = "Sun Life Private Plan", InsurancePercent = 80, IsProvincial = false },
            new() { Code = "MANU", Name = "Manulife Extended Health", InsurancePercent = 70, IsProvincial = false },
            new() { Code = "SELF", Name = "Self-Pay / Uninsured", InsurancePercent = 0, IsProvincial = false },
        };
        db.Payers.AddRange(payers);

        var services = new List<ServiceCode>
        {
            new() { Code = "OFFICE", Description = "Office Visit - General", BaseFee = 85, Taxable = false, Specialty = "Family Medicine" },
            new() { Code = "CONSUL", Description = "Specialist Consultation", BaseFee = 220, Taxable = false, Specialty = "Cardiology" },
            new() { Code = "XRAY", Description = "Diagnostic X-Ray", BaseFee = 140, Taxable = true, Specialty = "Radiology" },
            new() { Code = "PHYSIO", Description = "Physiotherapy Session", BaseFee = 95, Taxable = true, Specialty = "Physiotherapy" },
            new() { Code = "DERMA", Description = "Cosmetic Dermatology", BaseFee = 300, Taxable = true, Specialty = "Cosmetic" },
            new() { Code = "BLOOD", Description = "Blood Panel", BaseFee = 60, Taxable = false, Specialty = "Laboratory" },
        };
        db.ServiceCodes.AddRange(services);

        var providers = new List<Provider>
        {
            new() { Npi = "1000000001", LastName = "Tremblay", FirstName = "Marie", Specialty = "Family Medicine", Active = true, HireDate = new DateOnly(2010, 6, 1) },
            new() { Npi = "1000000002", LastName = "Nguyen", FirstName = "David", Specialty = "Cardiology", Active = true, HireDate = new DateOnly(2013, 9, 15) },
            new() { Npi = "1000000003", LastName = "Patel", FirstName = "Anita", Specialty = "Radiology", Active = true, HireDate = new DateOnly(2016, 1, 20) },
            new() { Npi = "1000000004", LastName = "Okafor", FirstName = "Samuel", Specialty = "Physiotherapy", Active = true, HireDate = new DateOnly(2018, 3, 10) },
            new() { Npi = "1000000005", LastName = "Roy", FirstName = "Claire", Specialty = "Cosmetic", Active = false, HireDate = new DateOnly(2009, 11, 5) },
        };
        db.Providers.AddRange(providers);

        var seedPatients = new (string Last, string First, DateOnly Dob, Sex Sex, string Pay)[]
        {
            ("Smith", "John", new(1948, 2, 11), Sex.Male, "OHIP"),
            ("Gagnon", "Lucie", new(1972, 7, 30), Sex.Female, "RAMQ"),
            ("Brown", "Michael", new(1990, 12, 5), Sex.Male, "SUNL"),
            ("Wilson", "Emma", new(1985, 5, 22), Sex.Female, "MANU"),
            ("Chen", "Wei", new(2001, 9, 14), Sex.Other, "SELF"),
            ("Martin", "Robert", new(1955, 3, 3), Sex.Male, "OHIP"),
            ("Leblanc", "Sophie", new(1968, 11, 27), Sex.Female, "RAMQ"),
            ("Kim", "Grace", new(1995, 8, 8), Sex.Female, "SUNL"),
        };
        var patients = new List<Patient>();
        for (var i = 0; i < seedPatients.Length; i++)
        {
            var s = seedPatients[i];
            patients.Add(new Patient
            {
                Mrn = "P" + (i + 1).ToString().PadLeft(7, '0'),
                LastName = s.Last, FirstName = s.First, DateOfBirth = s.Dob, Sex = s.Sex,
                Phone = "416-555-0100", Address1 = "1 Main St", City = "Toronto",
                Province = "ON", PostalCode = "M5V 2T6", PayerCode = s.Pay,
                Balance = 0m, Active = true, Created = today
            });
        }
        db.Patients.AddRange(patients);

        var now = DateTime.Now;
        Appointment Appt(int n, string mrn, string npi, DateOnly date, string time, int dur, string svc, AppointmentStatus status)
            => new()
            {
                ApptId = "A" + n.ToString().PadLeft(9, '0'),
                PatientMrn = mrn, ProviderNpi = npi, Date = date, Time = time,
                DurationMinutes = dur, ServiceCode = svc, Status = status,
                Notes = string.Empty, Created = now, Updated = now
            };

        var appts = new List<Appointment>
        {
            Appt(1, "P0000001", "1000000001", today.AddDays(1), "09:00", 20, "OFFICE", AppointmentStatus.Scheduled),
            Appt(2, "P0000002", "1000000002", today.AddDays(1), "10:30", 30, "CONSUL", AppointmentStatus.Scheduled),
            Appt(3, "P0000003", "1000000003", today.AddDays(2), "14:00", 15, "XRAY", AppointmentStatus.Scheduled),
            Appt(4, "P0000006", "1000000001", today.AddDays(-40), "11:00", 20, "OFFICE", AppointmentStatus.Completed),
            Appt(5, "P0000003", "1000000004", today.AddDays(-70), "13:00", 45, "PHYSIO", AppointmentStatus.Completed),
        };
        db.Appointments.AddRange(appts);

        // Completed visits -> post charges with the real calculator (BR-06..BR-12).
        var charges = new List<BillingCharge>();
        var billSeq = 1;
        void Post(string mrn, string apptId, string svcCode, DateOnly billDate)
        {
            var patient = patients.Single(p => p.Mrn == mrn);
            var payer = payers.Single(p => p.Code == patient.PayerCode);
            var svc = services.Single(s => s.Code == svcCode);
            var b = ChargeCalculator.Calculate(patient, payer, svc);
            charges.Add(new BillingCharge
            {
                BillId = "B" + (billSeq++).ToString().PadLeft(9, '0'),
                PatientMrn = mrn, ApptId = apptId, ServiceCode = svcCode, BillDate = billDate,
                BaseFee = b.BaseFee, InsuranceAdjustment = b.InsuranceAdjustment,
                InsurancePaid = b.InsurancePaid, Tax = b.Tax,
                PatientResponsibility = b.PatientResponsibility,
                Status = ChargeStatus.Open, Posted = true
            });
            patient.Balance += b.PatientResponsibility;
        }
        Post("P0000006", "A000000004", "OFFICE", today.AddDays(-40));
        Post("P0000003", "A000000005", "PHYSIO", today.AddDays(-70));
        db.Charges.AddRange(charges);

        await db.SaveChangesAsync(ct);
    }
}
