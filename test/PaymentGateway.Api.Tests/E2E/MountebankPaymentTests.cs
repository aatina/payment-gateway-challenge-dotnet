using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Tests.E2E;

public class MountebankPaymentTests
{
    [SimulatorFact]
    [Trait("Category", "E2E")]
    public async Task AuthorizesAndRetrievesAPaymentThroughTheBankSimulator()
    {
        using var factory = new WebApplicationFactory<PaymentsController>();
        using var client = factory.CreateClient();
        var request = new
        {
            cardNumber = "2222405343240123", // The simulator authorizes odd final digits.
            expiryMonth = 12,
            expiryYear = DateTime.UtcNow.Year + 1,
            currency = "GBP",
            amount = 1050,
            cvv = "012"
        };

        using var post = await client.PostAsJsonAsync("/api/payments", request);
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);
        var payment = await post.Content.ReadFromJsonAsync<PaymentResponse>();
        Assert.NotNull(payment);
        Assert.Equal(PaymentStatus.Authorized, payment!.Status);
        Assert.Equal("0123", payment.CardNumberLastFour);
        Assert.NotEqual(Guid.Empty, payment.Id);

        using var get = await client.GetAsync($"/api/payments/{payment.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var retrieved = await get.Content.ReadFromJsonAsync<PaymentResponse>();
        Assert.NotNull(retrieved);
        Assert.Equal(payment.Id, retrieved!.Id);
        Assert.Equal(PaymentStatus.Authorized, retrieved.Status);
    }

    private sealed class SimulatorFactAttribute : FactAttribute
    {
        public SimulatorFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("RUN_MOUNTEBANK_E2E") != "1")
                Skip = "Set RUN_MOUNTEBANK_E2E=1 to run against the bank simulator.";
        }
    }
}
