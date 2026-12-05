using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Services;

public interface IPaymentRequestValidator
{
    ValidatedPayment? Parse(PostPaymentRequest request, out IReadOnlyDictionary<string, string> validationErrors);
}
