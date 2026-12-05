using System.Diagnostics;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services;

public sealed class PaymentService(IBankClient bankClient, IPaymentsRepository repository, ILogger<PaymentService> logger)
    : IPaymentService
{
    public async Task<PostPaymentResponse> ProcessAsync(ValidatedPayment payment, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        bool authorized;
        try
        {
            authorized = await bankClient.AuthorizeAsync(payment, cancellationToken);
        }
        catch (BankAuthorizationException exception)
        {
            logger.LogWarning(
                "Bank authorization failed. TraceId={TraceId} Reason={Reason} BankDurationMs={BankDurationMs}",
                Activity.Current?.Id, exception.Reason, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            throw;
        }

        var bankDurationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var processed = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            Status = authorized ? PaymentStatus.Authorized : PaymentStatus.Declined,
            CardNumberLastFour = payment.CardNumber[^4..],
            ExpiryMonth = payment.ExpiryMonth,
            ExpiryYear = payment.ExpiryYear,
            Currency = payment.Currency,
            Amount = payment.Amount
        };

        repository.Add(processed);
        logger.LogInformation(
            "Payment processed. TraceId={TraceId} PaymentId={PaymentId} Outcome={Outcome} BankDurationMs={BankDurationMs}",
            Activity.Current?.Id, processed.Id, processed.Status, bankDurationMs);
        return processed;
    }

    public PostPaymentResponse? Get(Guid id) => repository.Get(id);
}
