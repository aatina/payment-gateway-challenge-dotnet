using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services;

public interface IPaymentService
{
    Task<PaymentResponse> ProcessAsync(ValidatedPayment payment, CancellationToken cancellationToken);
    PaymentResponse? Get(Guid id);
}
