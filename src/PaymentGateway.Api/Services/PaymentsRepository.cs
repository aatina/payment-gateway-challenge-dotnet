using PaymentGateway.Api.Models.Responses;

using System.Collections.Concurrent;

namespace PaymentGateway.Api.Services;

public class PaymentsRepository : IPaymentsRepository
{
    private readonly ConcurrentDictionary<Guid, PaymentResponse> _payments = new();

    public void Add(PaymentResponse payment)
    {
        _payments.TryAdd(payment.Id, payment);
    }

    public PaymentResponse? Get(Guid id)
    {
        return _payments.GetValueOrDefault(id);
    }
}
