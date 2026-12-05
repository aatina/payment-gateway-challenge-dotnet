using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

using PaymentGateway.Api.Models;

namespace PaymentGateway.Api.Services;

public sealed class BankClient(HttpClient httpClient, ILogger<BankClient> logger) : IBankClient
{
    public async Task<bool> AuthorizeAsync(ValidatedPayment payment, CancellationToken cancellationToken)
    {
        var expiryDate = string.Create(CultureInfo.InvariantCulture, $"{payment.ExpiryMonth:D2}/{payment.ExpiryYear:D4}");
        var bankRequest = new BankPaymentRequest(payment.CardNumber, expiryDate, payment.Currency, payment.Amount, payment.Cvv);

        try
        {
            using var response = await httpClient.PostAsJsonAsync("payments", bankRequest, cancellationToken);
            logger.LogDebug("Bank returned HTTP {UpstreamStatus}", (int)response.StatusCode);
            response.EnsureSuccessStatusCode();

            var outcome = await response.Content.ReadFromJsonAsync<BankAuthorizationResponse>(cancellationToken);
            return outcome?.Authorized ?? throw new JsonException("Bank response did not include an authorization outcome.");
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException ||
                                          (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new BankAuthorizationException(exception);
        }
    }

    private sealed record BankPaymentRequest(
        [property: JsonPropertyName("card_number")] string CardNumber,
        [property: JsonPropertyName("expiry_date")] string ExpiryDate,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("amount")] int Amount,
        [property: JsonPropertyName("cvv")] string Cvv);

    private sealed record BankAuthorizationResponse([property: JsonPropertyName("authorized")] bool? Authorized);
}
