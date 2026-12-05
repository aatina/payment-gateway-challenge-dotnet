using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services;

public interface IPaymentService
{
    Task<PostPaymentResponse> ProcessAsync(ValidatedPayment payment, CancellationToken cancellationToken);
    PostPaymentResponse? Get(Guid id);
}
