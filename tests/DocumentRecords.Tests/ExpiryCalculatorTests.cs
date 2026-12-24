using DocumentRecords.Core.Services;
using DocumentRecords.Core.Models;
using DocumentRecords.Core.Services;

namespace DocumentRecords.Tests;

public class ExpiryCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    [Theory]
    [InlineData(-10, ExpiryStatus.Expired)]
    [InlineData(-1, ExpiryStatus.Expired)]
    [InlineData(0, ExpiryStatus.ExpiringSoon)]
    [InlineData(90, ExpiryStatus.ExpiringSoon)]
    [InlineData(91, ExpiryStatus.Valid)]
    public void Status_follows_days_left(int offset, ExpiryStatus expected) =>
        Assert.Equal(expected, ExpiryCalculator.GetStatus(Today.AddDays(offset), Today, 90));

    [Fact]
    public void No_expiry_date_means_no_expiry() =>
        Assert.Equal(ExpiryStatus.NoExpiry, ExpiryCalculator.GetStatus(null, Today, 90));

    [Theory]
    [InlineData(-5, "Expired 5 days ago")]
    [InlineData(-1, "Expired yesterday")]
    [InlineData(0, "Expires today")]
    [InlineData(1, "Expires tomorrow")]
    [InlineData(30, "30 days left")]
    public void Describe_reads_naturally(int offset, string expected) =>
        Assert.Equal(expected, ExpiryCalculator.Describe(Today.AddDays(offset), Today));

    [Fact]
    public void Passport_gets_longer_reminder() =>
        Assert.Equal(180, ExpiryCalculator.DefaultReminderDays(DocumentType.Passport));
}

public class LongDurationTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    [Theory]
    [InlineData("2031-05-10", "4 yrs 5 mo left")]
    [InlineData("2039-02-01", "12 yrs left")]
    [InlineData("2028-12-06", "2 yrs left")]
    [InlineData("2028-01-10", "1 yr 1 mo left")]
    public void Long_periods_use_years_and_months(string date, string expected) =>
        Assert.Equal(expected, ExpiryCalculator.Describe(DateOnly.Parse(date), Today));

    [Fact]
    public void Urgency_is_full_when_expired_and_grows_inside_window()
    {
        Assert.Equal(1, ExpiryCalculator.Urgency(Today.AddDays(-3), Today, 90));
        Assert.True(ExpiryCalculator.Urgency(Today.AddDays(10), Today, 90) >
                    ExpiryCalculator.Urgency(Today.AddDays(80), Today, 90));
    }
}

public class NumberFormatTests
{
    [Theory]
    [InlineData("35202-1234567-1", true)]
    [InlineData("3520212345671", true)]
    [InlineData("35202-123456-1", false)]
    public void Cnic_format(string number, bool ok) =>
        Assert.Equal(ok, NumberFormats.Check(DocumentType.NationalIdCard, "Pakistan", number));

    [Fact]
    public void Cnic_digits_get_dashes() =>
        Assert.Equal("35202-1234567-1", NumberFormats.Tidy(DocumentType.NationalIdCard, "Pakistan", "3520212345671"));

    [Fact]
    public void Unknown_country_has_no_rule() =>
        Assert.Null(NumberFormats.Check(DocumentType.Passport, "France", "12AB"));
}
