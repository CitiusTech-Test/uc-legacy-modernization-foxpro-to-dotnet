using HealthFox.Application.Dtos;

namespace HealthFox.Tests.Services;

public class PatientServiceTests
{
    private static CreatePatientRequest Valid(string payer = "OHIP") => new(
        "Doe", "Jane", new DateOnly(1980, 4, 12), "F",
        "416-555-0000", "2 King St", "Toronto", "ON", "M5V 2T6", payer);

    [Fact]
    public async Task Create_assigns_next_mrn_and_persists()
    {
        using var t = new TestDb();
        var result = await t.Patients.CreateAsync(Valid());

        Assert.True(result.Success);
        Assert.Equal("P0000009", result.Value!.Mrn);   // 8 seeded patients
        Assert.Equal(0m, result.Value.Balance);
        Assert.NotNull(await t.Patients.GetByMrnAsync("P0000009"));
    }

    [Fact]
    public async Task Create_rejects_invalid_postal()
    {
        using var t = new TestDb();
        var req = Valid() with { PostalCode = "NOPE" };
        var result = await t.Patients.CreateAsync(req);

        Assert.False(result.Success);
        Assert.Contains("Postal", result.Error);
    }

    [Fact]
    public async Task Create_rejects_unknown_payer()
    {
        using var t = new TestDb();
        var result = await t.Patients.CreateAsync(Valid("ZZZZ"));

        Assert.False(result.Success);
        Assert.Contains("payer", result.Error, StringComparison.OrdinalIgnoreCase);
    }
}
