using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests.Unit;

public class BankClientTests
{
    private readonly FakeLogger<BankClient> _logger = new();

    [Theory]
    [InlineData("{\"authorized\":true,\"authorization_code\":\"example\"}", true)]
    [InlineData("{\"authorized\":false,\"authorization_code\":\"\"}", false)]
    public async Task SendsTheBankPayloadAndReturnsTheAuthorizationOutcome(string responseBody, bool expected)
    {
        using var httpClient = CreateHttpClient(async (request, cancellationToken) =>
        {
            // Mock response for handler callback
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(new Uri("http://localhost:8080/payments"), request.RequestUri);

            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var fields = body.RootElement;
            Assert.Equal("2222405343240123", fields.GetProperty("card_number").GetString());
            Assert.Equal("04/2030", fields.GetProperty("expiry_date").GetString());
            Assert.Equal("GBP", fields.GetProperty("currency").GetString());
            Assert.Equal(1050, fields.GetProperty("amount").GetInt32());
            Assert.Equal("012", fields.GetProperty("cvv").GetString());
            Assert.Equal(5, fields.EnumerateObject().Count());

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(responseBody) };
        });

        var authorized = await AuthorizeAsync(new BankClient(httpClient, _logger));

        Assert.Equal(expected, authorized);
        var log = Assert.Single(_logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Debug, log.Level);
        Assert.Equal("Bank returned HTTP 200", log.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ReportsUnsuccessfulBankResponsesAsHttpFailures(HttpStatusCode bankStatus)
    {
        using var httpClient = CreateHttpClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(bankStatus)));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => AuthorizeAsync(new BankClient(httpClient, _logger)));

        Assert.Equal(bankStatus, error.StatusCode);
        var log = Assert.Single(_logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Debug, log.Level);
        Assert.Equal($"Bank returned HTTP {(int)bankStatus}", log.Message);
    }

    [Fact]
    public async Task RejectsASuccessResponseWithoutAnAuthorizationOutcome()
    {
        using var httpClient = CreateHttpClient((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") }));

        await Assert.ThrowsAsync<JsonException>(() => AuthorizeAsync(new BankClient(httpClient, _logger)));
    }

    [Fact]
    public async Task RejectsASuccessResponseWithMalformedJson()
    {
        using var httpClient = CreateHttpClient((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"authorized\":") }));

        await Assert.ThrowsAnyAsync<JsonException>(() => AuthorizeAsync(new BankClient(httpClient, _logger)));
    }

    private static Task<bool> AuthorizeAsync(BankClient bankClient) =>
        bankClient.AuthorizeAsync("2222405343240123", 4, 2030, "GBP", 1050, "012", CancellationToken.None);


    /// <summary>
    /// Creates a new http client with a stub handler, to mock a response when sending http requests.
    /// </summary>
    /// <param name="fnRespond"> Callback method to return mock response </param>
    private static HttpClient CreateHttpClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> fnRespond) 
        => new(new StubHandler(fnRespond)) { BaseAddress = new Uri("http://localhost:8080") };

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> fnRespond
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken) 
            => fnRespond(request, cancellationToken);
    }
}
