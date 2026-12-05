using System.Net;
using System.Net.Http.Json;

namespace PaymentGateway.Api.Tests.Integration.Helpers;

internal sealed class StubBankHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
{
    public StubBankHandler(HttpStatusCode statusCode, bool authorized = false)
        : this(() => new HttpResponseMessage(statusCode)
        {
            Content = JsonContent.Create(new
            {
                authorized,
                authorization_code = authorized ? "test-authorization-code" : ""
            })
        }) { }

    public List<(HttpMethod Method, string? Path)> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.Method, request.RequestUri?.AbsolutePath));
        return Task.FromResult(respond());
    }
}
