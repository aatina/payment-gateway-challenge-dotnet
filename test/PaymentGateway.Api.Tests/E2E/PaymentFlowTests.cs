using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Tests.E2E;

/// <summary>
/// Runs payments through the gateway against the real bank simulator.
/// </summary>
[Collection(BankSimulatorCollection.Name)]
[Trait("Category", "E2E")]
public class PaymentFlowTests(BankSimulatorFixture fixture)
{
    [Theory]
    [InlineData("2222405343248877", "Authorized")]
    [InlineData("2222405343248878", "Declined")]
    public async Task ProcessesPaymentThroughTheBankAndRetrievesIt(string cardNumber, string expectedStatus)
    {
        using var client = fixture.CreateGatewayClient();
        var request = CreatePaymentRequest(cardNumber);

        using var postResponse = await client.PostAsJsonAsync("/api/payments", request);

        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);
        var payment = await postResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = payment.GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(expectedStatus, payment.GetProperty("status").GetString());
        Assert.Equal(cardNumber[^4..], payment.GetProperty("cardNumberLastFour").GetString());
        Assert.Equal(request.ExpiryMonth, payment.GetProperty("expiryMonth").GetInt32());
        Assert.Equal(request.ExpiryYear, payment.GetProperty("expiryYear").GetInt32());
        Assert.Equal(request.Currency, payment.GetProperty("currency").GetString());
        Assert.Equal(request.Amount, payment.GetProperty("amount").GetInt32());

        using var getResponse = await client.GetAsync($"/api/payments/{id}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var retrieved = await getResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(payment.GetRawText(), retrieved.GetRawText());
    }

    [Fact]
    public async Task EachAuthorizedPaymentGetsItsOwnId()
    {
        using var client = fixture.CreateGatewayClient();
        var request = CreatePaymentRequest("2222405343248877");

        using var first = await client.PostAsJsonAsync("/api/payments", request);
        using var second = await client.PostAsJsonAsync("/api/payments", request);

        var firstId = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.NotEqual(firstId, secondId);
    }

    [Fact]
    public async Task ReturnsBadGatewayWhenTheBankIsUnavailable()
    {
        using var client = fixture.CreateGatewayClient();

        using var response = await client.PostAsJsonAsync("/api/payments", CreatePaymentRequest("2222405343248870"));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("The payment could not be processed by the bank.", problem?.Title);
    }

    private static PostPaymentRequest CreatePaymentRequest(string cardNumber)
    {
        var expiry = DateTimeOffset.UtcNow.AddYears(1);
        return new PostPaymentRequest
        {
            CardNumber = cardNumber,
            ExpiryMonth = expiry.Month,
            ExpiryYear = expiry.Year,
            Currency = "GBP",
            Amount = 1050,
            Cvv = "123"
        };
    }
}
