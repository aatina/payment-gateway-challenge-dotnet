using PaymentGateway.Api.Models.Responses;

using System.Collections.Concurrent;

namespace PaymentGateway.Api.Services;

public class PaymentsRepository
{
    private readonly ConcurrentDictionary<Guid, PostPaymentResponse> _payments = new();

    public IEnumerable<PostPaymentResponse> Payments => _payments.Values;
    
    public void Add(PostPaymentResponse payment)
    {
        _payments.TryAdd(payment.Id, payment);
    }

    public PostPaymentResponse? Get(Guid id)
    {
        return _payments.GetValueOrDefault(id);
    }
}
