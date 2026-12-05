using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;
using PaymentGateway.Api.Tests.Integration.Helpers;

namespace PaymentGateway.Api.Tests.Integration;

public class PaymentTests
{
    [Theory]
    [InlineData(true, "Authorized")]
    [InlineData(false, "Declined")]
    public async Task GetReturnsThePaymentCreatedByPost(bool authorized, string expectedStatus)
    {
        using var bank = new StubBankHandler(HttpStatusCode.OK, authorized);
        using var factory = new WebApplicationFactory<PaymentsController>();
        using var app = WithBankStub(factory, bank);
        using var client = app.CreateClient();
        var request = CreateValidPaymentRequest();
        request.CardNumber = "2222405343240123"; // 0123 as last 4 digits

        using var response = await client.PostAsJsonAsync("/api/payments", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payment = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(payment.TryGetProperty("id", out var paymentId), "Expected the POST response to include a payment ID.");
        var id = paymentId.GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(expectedStatus, payment.GetProperty("status").GetString());
        Assert.Equal("0123", payment.GetProperty("cardNumberLastFour").GetString());
        Assert.Equal(request.ExpiryMonth, payment.GetProperty("expiryMonth").GetInt32());
        Assert.Equal(request.ExpiryYear, payment.GetProperty("expiryYear").GetInt32());
        Assert.Equal(request.Currency, payment.GetProperty("currency").GetString());
        Assert.Equal(request.Amount, payment.GetProperty("amount").GetInt32());
        Assert.Equal(7, payment.EnumerateObject().Count());
        Assert.Equal((HttpMethod.Post, "/payments"), Assert.Single(bank.Requests));

        await AssertGetResponseMatchesAsync(client, id, payment);
    }

    [Fact]
    public async Task Returns404IfPaymentNotFound()
    {
        using var factory = new WebApplicationFactory<PaymentsController>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/payments/{Guid.Empty}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task ReturnsBadGatewayWithoutSavingWhenBankAuthorizationFails(HttpStatusCode bankStatus)
    {
        using var bank = new StubBankHandler(bankStatus);
        await AssertBankFailureResponseAsync(bank);
    }

    [Fact]
    public async Task ReturnsBadGatewayWithoutSavingWhenBankJsonIsMalformed()
    {
        using var bank = new StubBankHandler(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{", System.Text.Encoding.UTF8, "application/json")
        });
        await AssertBankFailureResponseAsync(bank);
    }

    [Fact]
    public async Task ReturnsBadGatewayWithoutSavingWhenTheBankTimesOut()
    {
        using var bank = new StubBankHandler(() => throw new TaskCanceledException("Bank request timed out."));
        await AssertBankFailureResponseAsync(bank);
    }

    private static async Task AssertBankFailureResponseAsync(StubBankHandler bank)
    {
        using var factory = new WebApplicationFactory<PaymentsController>();
        var repository = new RecordingRepository();
        using var app = WithBankStub(factory, bank, repository);
        using var client = app.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/payments", CreateValidPaymentRequest());

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(502, problem!.Status);
        Assert.Equal("The payment could not be processed by the bank.", problem.Title);
        Assert.Null(problem.Detail);
        Assert.Equal((HttpMethod.Post, "/payments"), Assert.Single(bank.Requests));
        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task ReturnsValidationErrorsForAnInvalidPaymentRequest()
    {
        using var bank = new StubBankHandler(HttpStatusCode.OK, authorized: true);
        using var factory = new WebApplicationFactory<PaymentsController>();
        var repository = new RecordingRepository();
        using var app = WithBankStub(factory, bank, repository);
        using var client = app.CreateClient();
        var request = CreateValidPaymentRequest();
        request.CardNumber = "123"; // Too short
        request.Amount = null;

        using var response = await client.PostAsJsonAsync("/api/payments", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Payment rejected.", problem!.Title);
        Assert.Equal("The request contained invalid payment details, so no payment was created.", problem.Detail);
        var errors = problem.Errors;
        Assert.Equal(2, errors.Values.Sum(messages => messages.Length));
        Assert.Equal(
            new[] { nameof(request.Amount), nameof(request.CardNumber) },
            errors.Keys.OrderBy(key => key, StringComparer.Ordinal));
        Assert.Empty(bank.Requests);
        Assert.Equal(0, repository.AddCount);
    }

    private static async Task AssertGetResponseMatchesAsync(
        HttpClient client, Guid paymentId, JsonElement expectedPayment)
    {
        using var response = await client.GetAsync($"/api/payments/{paymentId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var retrievedPayment = await response.Content.ReadFromJsonAsync<JsonElement>();

        var expectedFields = expectedPayment.EnumerateObject()
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => (property.Name, property.Value.GetRawText()));
        var actualFields = retrievedPayment.EnumerateObject()
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => (property.Name, property.Value.GetRawText()));

        Assert.Equal(expectedFields, actualFields);
    }

    private static WebApplicationFactory<PaymentsController> WithBankStub(
        WebApplicationFactory<PaymentsController> factory, StubBankHandler bank, IPaymentsRepository? repository = null)
    {
        return factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => bank));
            if (repository is not null)
                services.AddSingleton(repository);
        }));
    }


    // review: not sure, feels like skirting the line between integration and unit test.
    private sealed class RecordingRepository : IPaymentsRepository
    {
        public int AddCount { get; private set; }
        public void Add(PaymentResponse payment) => AddCount++;
        public PaymentResponse? Get(Guid id) => throw new NotSupportedException();
    }

    private static PostPaymentRequest CreateValidPaymentRequest()
    {
        var expiry = DateTimeOffset.UtcNow.AddYears(1);
        return new PostPaymentRequest
        {
            CardNumber = "2222405343248877",
            ExpiryMonth = expiry.Month,
            ExpiryYear = expiry.Year,
            Currency = "GBP",
            Amount = 1050,
            Cvv = "012"
        };
    }
}
