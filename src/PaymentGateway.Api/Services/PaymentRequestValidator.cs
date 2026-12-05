using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Services;

public class PaymentRequestValidator(TimeProvider timeProvider, ILogger<PaymentRequestValidator> logger)
{
    private static readonly HashSet<string> SupportedCurrencies = new(StringComparer.Ordinal)
    {
        "GBP", "EUR", "USD"
    };

    public IReadOnlyDictionary<string, string> Validate(PostPaymentRequest request)
    {
        var errors = new Dictionary<string, string>();

        if (!HasDigits(request.CardNumber, 14, 19))
            errors[nameof(request.CardNumber)] = "Card number must contain 14 to 19 digits.";

        ValidateExpiry(request, errors);

        if (request.Currency is null || !SupportedCurrencies.Contains(request.Currency))
            errors[nameof(request.Currency)] = "Currency must be GBP, EUR, or USD.";

        if (request.Amount is null)
            errors[nameof(request.Amount)] = "Amount is required.";

        if (!HasDigits(request.Cvv, 3, 4))
            errors[nameof(request.Cvv)] = "CVV must contain 3 or 4 digits.";

        if (errors.Count > 0 && logger.IsEnabled(LogLevel.Debug))
            logger.LogDebug("Payment validation failed for fields {InvalidFields}", string.Join(", ", errors.Keys));

        return errors;
    }

    private void ValidateExpiry(PostPaymentRequest request, Dictionary<string, string> errors)
    {
        var month = request.ExpiryMonth.GetValueOrDefault();
        var year = request.ExpiryYear;

        var validMonth = month is >= 1 and <= 12;
        if (!validMonth)
            errors[nameof(request.ExpiryMonth)] = "Expiry month must be between 1 and 12.";

        if (year is not (>= 1 and <= 9999))
        {
            errors[nameof(request.ExpiryYear)] = "Expiry year must be between 1 and 9999.";
            return;
        }

        if (!validMonth)
            return;

        var now = timeProvider.GetUtcNow();
        // Cards remain valid through the end of their expiry month.
        if ((year.Value, month).CompareTo((now.Year, now.Month)) < 0)
            errors[nameof(request.ExpiryYear)] = "Card has expired.";
    }

    private static bool HasDigits(string? value, int minLength, int maxLength)
    {
        return value is not null && value.Length >= minLength && value.Length <= maxLength
            && value.All(char.IsAsciiDigit);
    }
}
