using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests.Unit;

public class PaymentRequestValidatorTests
{
    private readonly PaymentRequestValidator _validator = new(
        new FixedTimeProvider(new DateTimeOffset(2030, 6, 15, 0, 0, 0, TimeSpan.Zero)),
        NullLogger<PaymentRequestValidator>.Instance);

    [Fact]
    public void LogsInvalidFieldNamesWithoutTheirValues()
    {
        var logger = new FakeLogger<PaymentRequestValidator>();
        var validator = new PaymentRequestValidator(
            new FixedTimeProvider(new DateTimeOffset(2030, 6, 15, 0, 0, 0, TimeSpan.Zero)), logger);
        var request = CreateValidRequest();
        request.CardNumber = "222240534324";
        request.Cvv = "01234";

        validator.Parse(request, out _);

        var log = Assert.Single(logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Debug, log.Level);
        Assert.Equal("Payment validation failed for fields CardNumber, Cvv", log.Message);
    }

    [Fact]
    public void ReturnsNoErrorsForAValidPaymentRequest()
    {
        var request = CreateValidRequest();

        var payment = _validator.Parse(request, out var errors);

        Assert.NotNull(payment);
        Assert.Empty(errors);
    }

    [Fact]
    public void ReturnsErrorsForAllInvalidFieldsInOneRequest()
    {
        var request = new PostPaymentRequest();

        var payment = _validator.Parse(request, out var errors);

        Assert.Null(payment);
        Assert.Equal(
            new[]
            {
                nameof(request.Amount),
                nameof(request.CardNumber),
                nameof(request.Currency),
                nameof(request.Cvv),
                nameof(request.ExpiryMonth),
                nameof(request.ExpiryYear)
            },
            errors.Keys.OrderBy(key => key, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("11111111111111")]
    [InlineData("1111111111111111111")]
    public void AcceptsCardNumbersWith14To19AsciiDigits(string value)
    {
        var request = CreateValidRequest();
        request.CardNumber = value;

        _validator.Parse(request, out var errors);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)] // Missing card number
    [InlineData("")] // Empty card number
    [InlineData("1111111111111")] // Too short (13 digits)
    [InlineData("11111111111111111111")] // Too long (20 digits)
    [InlineData("1111111111111a")] // Contains a letter
    [InlineData("1111111111111 ")] // Contains a trailing space
    [InlineData("1111111111111\u0661")] // Contains a non-ASCII digit
    public void RejectsMissingOrMalformedCardNumbers(string? value)
    {
        var request = CreateValidRequest();
        request.CardNumber = value;

        _validator.Parse(request, out var errors);

        Assert.Equal(nameof(request.CardNumber), Assert.Single(errors).Key);
    }

    [Theory]
    [InlineData(null)] // Missing expiry month
    [InlineData(0)] // Below the minimum month (1)
    [InlineData(13)] // Above the maximum month (12)
    public void RejectsMissingOrOutOfRangeExpiryMonths(int? value)
    {
        var request = CreateValidRequest();
        request.ExpiryMonth = value;

        _validator.Parse(request, out var errors);

        Assert.Equal(nameof(request.ExpiryMonth), Assert.Single(errors).Key);
    }

    [Theory]
    [InlineData(null)] // Missing
    [InlineData(0)] // Below min year (1)
    [InlineData(10000)] // Above max year (9999)
    public void RejectsMissingOrOutOfRangeExpiryYears(int? value)
    {
        var request = CreateValidRequest();
        request.ExpiryYear = value;

        _validator.Parse(request, out var errors);

        Assert.Equal(nameof(request.ExpiryYear), Assert.Single(errors).Key);
    }

    [Theory]
    [InlineData(5, 2030)] // Expired last month
    [InlineData(12, 2029)] // Expired in the previous year
    public void RejectsExpiryDatesBeforeTheCurrentMonth(int month, int year)
    {
        var request = CreateValidRequest();
        request.ExpiryMonth = month;
        request.ExpiryYear = year;

        _validator.Parse(request, out var errors);

        Assert.Equal(nameof(request.ExpiryYear), Assert.Single(errors).Key);
    }

    [Theory]
    [InlineData(6, 2030)]
    [InlineData(7, 2030)]
    public void AcceptsExpiryDatesInTheCurrentMonthOrLater(int month, int year)
    {
        var request = CreateValidRequest();
        request.ExpiryMonth = month;
        request.ExpiryYear = year;

        _validator.Parse(request, out var errors);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(12, 2030, 12, 2030, true)]
    [InlineData(12, 2030, 1, 2031, true)]
    [InlineData(1, 2031, 12, 2030, false)] // December expiry has passed by January
    public void ValidatesExpiryAcrossTheDecemberToJanuaryRollover(
        int currentMonth, int currentYear, int expiryMonth, int expiryYear, bool expectedValid)
    {
        var validator = new PaymentRequestValidator(
            new FixedTimeProvider(new DateTimeOffset(currentYear, currentMonth, 1, 0, 0, 0, TimeSpan.Zero)),
            NullLogger<PaymentRequestValidator>.Instance);
        var request = CreateValidRequest();
        request.ExpiryMonth = expiryMonth;
        request.ExpiryYear = expiryYear;

        validator.Parse(request, out var errors);

        Assert.Equal(
            expectedValid ? Array.Empty<string>() : new[] { nameof(request.ExpiryYear) },
            errors.Keys);
    }

    [Theory]
    [InlineData("GBP")]
    [InlineData("EUR")]
    [InlineData("USD")]
    public void AcceptsSupportedCurrencyCodes(string value)
    {
        var request = CreateValidRequest();
        request.Currency = value;

        _validator.Parse(request, out var errors);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)] // Missing currency code
    [InlineData("")] // Empty currency code
    [InlineData("GB")] // Too short (2 characters)
    [InlineData("JPY")] // Unsupported currency code
    [InlineData("gbp")] // Lowercase currency code
    [InlineData(" GBP ")] // Leading and trailing spaces
    [InlineData("GBP ")] // Trailing space
    public void RejectsMissingOrUnsupportedCurrencyCodes(string? value)
    {
        var request = CreateValidRequest();
        request.Currency = value;

        _validator.Parse(request, out var errors);

        Assert.Equal(nameof(request.Currency), Assert.Single(errors).Key);
    }

    [Fact]
    public void RejectsAMissingAmount()
    {
        var request = CreateValidRequest();
        request.Amount = null;

        _validator.Parse(request, out var errors);

        Assert.Equal(nameof(request.Amount), Assert.Single(errors).Key);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public void RejectsNonPositiveAmounts(int amount)
    {
        var request = CreateValidRequest();
        request.Amount = amount;

        var payment = _validator.Parse(request, out var errors);

        Assert.Null(payment);
        Assert.Equal(nameof(request.Amount), Assert.Single(errors).Key);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1050)]
    public void AcceptsAnIntegerAmountInMinorUnits(int value)
    {
        var request = CreateValidRequest();
        request.Amount = value;

        _validator.Parse(request, out var errors);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("012")]
    [InlineData("0123")]
    public void AcceptsThreeOrFourDigitCvvsIncludingLeadingZeros(string value)
    {
        var request = CreateValidRequest();
        request.Cvv = value;

        _validator.Parse(request, out var errors);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")] 
    [InlineData("12")] // Too short 
    [InlineData("12345")] // Too long 
    [InlineData("12a")] // Contains letter
    [InlineData("12 ")] // Contains trailing space
    [InlineData("12\u0661")] // Contains non-ASCII digit
    public void RejectsMissingOrMalformedCvvs(string? value)
    {
        var request = CreateValidRequest();
        request.Cvv = value;

        _validator.Parse(request, out var errors);

        Assert.Equal(nameof(request.Cvv), Assert.Single(errors).Key);
    }

    private static PostPaymentRequest CreateValidRequest()
    {
        return new PostPaymentRequest
        {
            CardNumber = "2222405343248877",
            ExpiryMonth = 7,
            ExpiryYear = 2030,
            Currency = "GBP",
            Amount = 1234,
            Cvv = "012"
        };
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
