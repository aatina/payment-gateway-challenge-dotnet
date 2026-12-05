namespace PaymentGateway.Api.Services;

public interface IBankClient
{
    Task<bool> AuthorizeAsync(
        string cardNumber,
        int expiryMonth,
        int expiryYear,
        string currency,
        int amount,
        string cvv,
        CancellationToken cancellationToken);
}
