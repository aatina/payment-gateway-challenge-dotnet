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
            Assert.Equal($"04/{DateTime.UtcNow.Year + 1:D4}", fields.GetProperty("expiry_date").GetString());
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
    [InlineData(HttpStatusCode.BadRequest, BankFailure.UnsuccessfulResponse)]
    [InlineData(HttpStatusCode.ServiceUnavailable, BankFailure.Unavailable)]
    public async Task ClassifiesUnsuccessfulBankResponses(HttpStatusCode bankStatus, BankFailure expected)
    {
        using var httpClient = CreateHttpClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(bankStatus)));

        var error = await Assert.ThrowsAsync<BankAuthorizationException>(() => AuthorizeAsync(new BankClient(httpClient, _logger)));

        Assert.Equal(expected, error.Reason);
        var log = Assert.Single(_logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Debug, log.Level);
        Assert.Equal($"Bank returned HTTP {(int)bankStatus}", log.Message);
    }

    [Fact]
    public async Task RejectsASuccessResponseWithoutAnAuthorizationOutcome()
    {
        using var httpClient = CreateHttpClient((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") }));

        var error = await Assert.ThrowsAsync<BankAuthorizationException>(() => AuthorizeAsync(new BankClient(httpClient, _logger)));
        Assert.Equal(BankFailure.InvalidResponse, error.Reason);
    }

    [Fact]
    public async Task RejectsASuccessResponseWithMalformedJson()
    {
        using var httpClient = CreateHttpClient((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"authorized\":") }));

        var error = await Assert.ThrowsAsync<BankAuthorizationException>(() => AuthorizeAsync(new BankClient(httpClient, _logger)));
        Assert.Equal(BankFailure.InvalidResponse, error.Reason);
    }

    [Fact]
    public async Task ClassifiesAConnectionFailureAsUnavailable()
    {
        using var client = CreateHttpClient((_, _) => throw new HttpRequestException());
        var error = await Assert.ThrowsAsync<BankAuthorizationException>(() => AuthorizeAsync(new BankClient(client, _logger)));
        Assert.Equal(BankFailure.Unavailable, error.Reason);
    }

    [Fact]
    public async Task ClassifiesABankTimeout()
    {
        using var client = CreateHttpClient((_, _) => throw new TaskCanceledException());
        var error = await Assert.ThrowsAsync<BankAuthorizationException>(() => AuthorizeAsync(new BankClient(client, _logger)));
        Assert.Equal(BankFailure.Timeout, error.Reason);
    }

    [Fact]
    public async Task PropagatesCallerCancellation()
    {
        using var source = new CancellationTokenSource();
        using var client = CreateHttpClient((_, token) =>
        {
            source.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var bank = new BankClient(client, _logger);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => bank.AuthorizeAsync(TestPayments.Create(), source.Token));
    }

    private static Task<bool> AuthorizeAsync(BankClient bankClient) =>
        bankClient.AuthorizeAsync(TestPayments.Create(), CancellationToken.None);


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
