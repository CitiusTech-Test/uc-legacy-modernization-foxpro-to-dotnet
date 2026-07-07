using HealthFox.Domain.Rules;

namespace HealthFox.Tests.Domain;

public class PatientValidatorTests
{
    private static readonly DateOnly Dob = new(1990, 5, 1);

    [Theory]
    [InlineData("M5V 2T6", true)]
    [InlineData("m5v2t6", true)]
    [InlineData("12345", false)]
    [InlineData("ABCDEF", false)]
    [InlineData("", false)]
    public void Postal_code_format(string postal, bool expected)
        => Assert.Equal(expected, PatientValidator.IsValidPostalCode(postal));

    [Theory]
    [InlineData("ON", true)]
    [InlineData("qc", true)]
    [InlineData("ZZ", false)]
    [InlineData("", false)]
    public void Province_code(string province, bool expected)
        => Assert.Equal(expected, PatientValidator.IsValidProvince(province));

    [Fact]
    public void Valid_patient_passes()
        => Assert.True(PatientValidator.Validate("Smith", "John", Dob, "M", "ON", "M5V 2T6").IsValid);

    [Fact]
    public void Missing_name_fails()
        => Assert.False(PatientValidator.Validate("", "John", Dob, "M", "ON", "M5V 2T6").IsValid);

    [Fact]
    public void Future_dob_fails()
    {
        var future = DateOnly.FromDateTime(DateTime.Today).AddDays(1);
        Assert.False(PatientValidator.Validate("Smith", "John", future, "M", "ON", "M5V 2T6").IsValid);
    }

    [Fact]
    public void Bad_sex_fails()
        => Assert.False(PatientValidator.Validate("Smith", "John", Dob, "Q", "ON", "M5V 2T6").IsValid);
}

public class IdGeneratorTests
{
    [Fact]
    public void First_mrn_when_empty()
        => Assert.Equal("P0000001", IdGenerator.NextMrn(Array.Empty<string>()));

    [Fact]
    public void Increments_past_max_even_with_gaps()
        => Assert.Equal("P0000006", IdGenerator.NextMrn(new[] { "P0000001", "P0000005", "P0000003" }));

    [Fact]
    public void BillId_and_ApptId_use_nine_digits()
    {
        Assert.Equal("B000000001", IdGenerator.NextBillId(Array.Empty<string>()));
        Assert.Equal("A000000010", IdGenerator.NextApptId(new[] { "A000000009" }));
    }
}

public class AgingCalculatorTests
{
    private static readonly DateOnly AsOf = new(2026, 4, 1);

    [Theory]
    [InlineData(0, AgingCalculator.Current)]
    [InlineData(30, AgingCalculator.Current)]
    [InlineData(31, AgingCalculator.Days30)]
    [InlineData(60, AgingCalculator.Days30)]
    [InlineData(61, AgingCalculator.Days60)]
    [InlineData(90, AgingCalculator.Days60)]
    [InlineData(91, AgingCalculator.Days90Plus)]
    [InlineData(200, AgingCalculator.Days90Plus)]
    public void Buckets_by_age_in_days(int daysOld, string expected)
        => Assert.Equal(expected, AgingCalculator.Bucket(AsOf.AddDays(-daysOld), AsOf));
}
