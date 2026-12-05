using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PaymentGateway.Api.Services;

public sealed class BankClient(HttpClient httpClient, ILogger<BankClient> logger) : IBankClient
{
    public async Task<bool> AuthorizeAsync(
        string cardNumber,
        int expiryMonth,
        int expiryYear,
        string currency,
        int amount,
        string cvv,
        CancellationToken cancellationToken)
    {
        var expiryDate = string.Create(CultureInfo.InvariantCulture, $"{expiryMonth:D2}/{expiryYear:D4}");
        var bankRequest = new BankPaymentRequest(cardNumber, expiryDate, currency, amount, cvv);

        using var response = await httpClient.PostAsJsonAsync("payments", bankRequest, cancellationToken);
        logger.LogDebug("Bank returned HTTP {UpstreamStatus}", (int)response.StatusCode);
        response.EnsureSuccessStatusCode();

        var outcome = await response.Content.ReadFromJsonAsync<BankAuthorizationResponse>(cancellationToken);
        return outcome?.Authorized ?? throw new JsonException("Bank response did not include an authorization outcome.");
    }

    private sealed record BankPaymentRequest(
        [property: JsonPropertyName("card_number")] string CardNumber,
        [property: JsonPropertyName("expiry_date")] string ExpiryDate,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("amount")] int Amount,
        [property: JsonPropertyName("cvv")] string Cvv);

    private sealed record BankAuthorizationResponse([property: JsonPropertyName("authorized")] bool? Authorized);
}
