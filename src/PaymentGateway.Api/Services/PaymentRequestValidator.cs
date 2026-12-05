using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Services;

public class PaymentRequestValidator(TimeProvider timeProvider, ILogger<PaymentRequestValidator> logger)
    : IPaymentRequestValidator
{
    private static readonly HashSet<string> SupportedCurrencies = new(StringComparer.Ordinal)
    {
        "GBP", "EUR", "USD"
    };

    public ValidatedPayment? Parse(PostPaymentRequest request, out IReadOnlyDictionary<string, string> validationErrors)
    {
        var errors = new Dictionary<string, string>();

        var cardNumber = request.CardNumber ?? string.Empty;
        var month = request.ExpiryMonth.GetValueOrDefault();
        var year = request.ExpiryYear.GetValueOrDefault();
        var currency = request.Currency ?? string.Empty;
        var cvv = request.Cvv ?? string.Empty;

        if (!HasDigits(cardNumber, 14, 19))
            errors[nameof(request.CardNumber)] = "Card number must contain 14 to 19 digits.";

        ValidateExpiry(month, year, errors);

        if (!SupportedCurrencies.Contains(currency))
            errors[nameof(request.Currency)] = "Currency must be GBP, EUR, or USD.";

        if (!HasDigits(cvv, 3, 4))
            errors[nameof(request.Cvv)] = "CVV must contain 3 or 4 digits.";

        validationErrors = errors;
        if (request.Amount is not int amount)
            errors[nameof(request.Amount)] = "Amount is required.";
        else if (amount <= 0)
            errors[nameof(request.Amount)] = "Amount must be greater than zero.";
        else if (errors.Count == 0)
            return new ValidatedPayment(cardNumber, month, year, currency, amount, cvv);

        if (logger.IsEnabled(LogLevel.Debug))
            logger.LogDebug("Payment validation failed for fields {InvalidFields}", string.Join(", ", errors.Keys));

        return null;
    }

    private void ValidateExpiry(int month, int year, Dictionary<string, string> errors)
    {
        var validMonth = month is >= 1 and <= 12;
        if (!validMonth)
            errors[nameof(PostPaymentRequest.ExpiryMonth)] = "Expiry month must be between 1 and 12.";

        if (year is not (>= 1 and <= 9999))
        {
            errors[nameof(PostPaymentRequest.ExpiryYear)] = "Expiry year must be between 1 and 9999.";
            return;
        }

        if (!validMonth)
            return;

        var now = timeProvider.GetUtcNow();
        // Cards remain valid through the end of their expiry month.
        if ((year, month).CompareTo((now.Year, now.Month)) < 0)
            errors[nameof(PostPaymentRequest.ExpiryYear)] = "Card has expired.";
    }

    private static bool HasDigits(string value, int minLength, int maxLength)
    {
        return value.Length >= minLength && value.Length <= maxLength
            && value.All(char.IsAsciiDigit);
    }
}
