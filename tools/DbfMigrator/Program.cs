using DbfDataReader;
using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DbfMigrator;

/// <summary>
/// DBF → SQL migration utility.
///
/// Reads the legacy Visual FoxPro free tables (PATIENT/PROVIDER/APPOINT/BILLING
/// /SVCCODE/PAYTYPE .dbf) and loads them into the modern EF Core relational
/// schema (SQLite by default), converting the single-character legacy status
/// codes into the modern enums. This is the one-time data lift that runs after
/// the schema is deployed.
///
/// Usage:
///   dotnet run --project tools/DbfMigrator -- [--dbf &lt;dir&gt;] [--db &lt;file&gt;] [--reset]
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var dbfDir = GetArg(args, "--dbf") ?? FindDbfDir();
        var dbPath = GetArg(args, "--db") ?? "healthfox.db";
        var reset = args.Contains("--reset", StringComparer.OrdinalIgnoreCase);

        if (dbfDir is null || !File.Exists(Path.Combine(dbfDir, "patient.dbf")))
        {
            Console.Error.WriteLine(
                "Could not locate the legacy DBF files. Pass --dbf <dir> (the folder " +
                "containing patient.dbf, billing.dbf, ...).");
            return 1;
        }

        Console.WriteLine($"Source DBF directory : {dbfDir}");
        Console.WriteLine($"Target database      : {dbPath}");
        Console.WriteLine();

        var options = new DbContextOptionsBuilder<HealthFoxDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

        await using var db = new HealthFoxDbContext(options);
        if (reset)
            await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();

        if (await db.Payers.AnyAsync())
        {
            Console.Error.WriteLine(
                "Target database already contains data. Re-run with --reset to rebuild it.");
            return 2;
        }

        var report = new MigrationReport();
        MigratePayers(db, dbfDir, report);
        MigrateServiceCodes(db, dbfDir, report);
        MigrateProviders(db, dbfDir, report);
        MigratePatients(db, dbfDir, report);
        MigrateAppointments(db, dbfDir, report);
        MigrateCharges(db, dbfDir, report);

        await db.SaveChangesAsync();

        Console.WriteLine("Migration complete. Rows loaded:");
        foreach (var (table, count) in report.Counts)
            Console.WriteLine($"  {table,-14} {count,5}");

        // Reconciliation: open A/R total lifted from the legacy BILLING table.
        // (Summed client-side: SQLite has no native decimal aggregate.)
        var openCharges = await db.Charges
            .Where(c => c.Status == ChargeStatus.Open)
            .ToListAsync();
        var openTotal = openCharges.Sum(c => c.PatientResponsibility);
        Console.WriteLine($"\nOpen patient A/R migrated: ${openTotal:0.00}");
        return 0;
    }

    // ---- table migrations --------------------------------------------------

    private static void MigratePayers(HealthFoxDbContext db, string dir, MigrationReport report)
    {
        foreach (var r in Rows(dir, "paytype.dbf"))
        {
            db.Payers.Add(new Payer
            {
                Code = r.Str("paycode"),
                Name = r.Str("payname"),
                InsurancePercent = r.Dec("inspct"),
                IsProvincial = r.Bool("isprovince")
            });
            report.Add("payers");
        }
    }

    private static void MigrateServiceCodes(HealthFoxDbContext db, string dir, MigrationReport report)
    {
        foreach (var r in Rows(dir, "svccode.dbf"))
        {
            db.ServiceCodes.Add(new ServiceCode
            {
                Code = r.Str("code"),
                Description = r.Str("descrip"),
                BaseFee = r.Dec("basefee"),
                Taxable = r.Bool("taxable"),
                Specialty = r.Str("specialty")
            });
            report.Add("service_codes");
        }
    }

    private static void MigrateProviders(HealthFoxDbContext db, string dir, MigrationReport report)
    {
        foreach (var r in Rows(dir, "provider.dbf"))
        {
            db.Providers.Add(new Provider
            {
                Npi = r.Str("npi"),
                LastName = r.Str("lastname"),
                FirstName = r.Str("firstname"),
                Specialty = r.Str("specialty"),
                Active = r.Bool("active"),
                HireDate = r.DateOnly("hiredate")
            });
            report.Add("providers");
        }
    }

    private static void MigratePatients(HealthFoxDbContext db, string dir, MigrationReport report)
    {
        foreach (var r in Rows(dir, "patient.dbf"))
        {
            db.Patients.Add(new Patient
            {
                Mrn = r.Str("mrn"),
                LastName = r.Str("lastname"),
                FirstName = r.Str("firstname"),
                DateOfBirth = r.DateOnly("dob"),
                Sex = StatusCodes.SexFromLegacy(r.Str("sex")),
                Phone = r.Str("phone"),
                Address1 = r.Str("addr1"),
                City = r.Str("city"),
                Province = r.Str("prov"),
                PostalCode = r.Str("postal"),
                PayerCode = r.Str("paycode"),
                Balance = r.Dec("balance"),
                Active = r.Bool("active"),
                Created = r.DateOnly("created")
            });
            report.Add("patients");
        }
    }

    private static void MigrateAppointments(HealthFoxDbContext db, string dir, MigrationReport report)
    {
        foreach (var r in Rows(dir, "appoint.dbf"))
        {
            db.Appointments.Add(new Appointment
            {
                ApptId = r.Str("apptid"),
                PatientMrn = r.Str("mrn"),
                ProviderNpi = r.Str("npi"),
                Date = r.DateOnly("apptdate"),
                Time = r.Str("apptime"),
                DurationMinutes = r.Int("duration"),
                ServiceCode = r.Str("svccode"),
                Status = StatusCodes.AppointmentFromLegacy(r.Str("status")),
                Notes = string.Empty,
                Created = r.DateTime("created"),
                Updated = r.DateTime("updated")
            });
            report.Add("appointments");
        }
    }

    private static void MigrateCharges(HealthFoxDbContext db, string dir, MigrationReport report)
    {
        foreach (var r in Rows(dir, "billing.dbf"))
        {
            db.Charges.Add(new BillingCharge
            {
                BillId = r.Str("billid"),
                PatientMrn = r.Str("mrn"),
                ApptId = r.Str("apptid"),
                ServiceCode = r.Str("svccode"),
                BillDate = r.DateOnly("billdate"),
                BaseFee = r.Dec("basefee"),
                InsuranceAdjustment = r.Dec("insadj"),
                InsurancePaid = r.Dec("inspaid"),
                Tax = r.Dec("tax"),
                PatientResponsibility = r.Dec("patresp"),
                Status = StatusCodes.ChargeFromLegacy(r.Str("status")),
                Posted = r.Bool("posted")
            });
            report.Add("charges");
        }
    }

    // ---- DBF reading helpers ----------------------------------------------

    private static IEnumerable<DbfRow> Rows(string dir, string file)
    {
        var path = Path.Combine(dir, file);
        using var reader = new DbfDataReader.DbfDataReader(
            path, new DbfDataReaderOptions { SkipDeletedRecords = true });

        var ordinals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < reader.FieldCount; i++)
            ordinals[reader.GetName(i)] = i;

        while (reader.Read())
            yield return new DbfRow(reader, ordinals);
    }

    private readonly struct DbfRow
    {
        private readonly DbfDataReader.DbfDataReader _r;
        private readonly Dictionary<string, int> _ord;

        public DbfRow(DbfDataReader.DbfDataReader r, Dictionary<string, int> ord)
        {
            _r = r;
            _ord = ord;
        }

        public string Str(string name)
            => _r.IsDBNull(_ord[name]) ? string.Empty : _r.GetString(_ord[name]).Trim();

        public decimal Dec(string name)
            => _r.IsDBNull(_ord[name]) ? 0m : Convert.ToDecimal(_r.GetValue(_ord[name]));

        public int Int(string name)
            => _r.IsDBNull(_ord[name]) ? 0 : Convert.ToInt32(_r.GetValue(_ord[name]));

        public bool Bool(string name)
            => !_r.IsDBNull(_ord[name]) && _r.GetBoolean(_ord[name]);

        public DateOnly DateOnly(string name)
            => _r.IsDBNull(_ord[name])
                ? System.DateOnly.FromDateTime(System.DateTime.Today)
                : System.DateOnly.FromDateTime(_r.GetDateTime(_ord[name]));

        public DateTime DateTime(string name)
            => _r.IsDBNull(_ord[name]) ? System.DateTime.Now : _r.GetDateTime(_ord[name]);
    }

    private sealed class MigrationReport
    {
        public Dictionary<string, int> Counts { get; } = new();
        public void Add(string table) => Counts[table] = Counts.GetValueOrDefault(table) + 1;
    }

    // ---- arg / path helpers ------------------------------------------------

    private static string? GetArg(string[] args, string name)
    {
        var idx = Array.FindIndex(args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
    }

    private static string? FindDbfDir()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "legacy", "data");
            if (File.Exists(Path.Combine(candidate, "patient.dbf")))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
