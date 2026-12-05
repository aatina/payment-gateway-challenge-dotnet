using Microsoft.Extensions.Logging.Abstractions;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests.Unit;

internal static class TestPayments
{
    public static ValidatedPayment Create()
    {
        var validator = new PaymentRequestValidator(TimeProvider.System, NullLogger<PaymentRequestValidator>.Instance);
        var request = new PostPaymentRequest
        {
            CardNumber = "2222405343240123",
            ExpiryMonth = 4,
            ExpiryYear = DateTime.UtcNow.Year + 1,
            Currency = "GBP",
            Amount = 1050,
            Cvv = "012"
        };
        return validator.Parse(request, out _) ?? throw new InvalidOperationException("Invalid test payment.");
    }
}
