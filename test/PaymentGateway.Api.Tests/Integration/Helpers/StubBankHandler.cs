using System.Net;
using System.Net.Http.Json;

namespace PaymentGateway.Api.Tests.Integration.Helpers;

internal sealed class StubBankHandler(HttpStatusCode statusCode, bool authorized = false) : HttpMessageHandler
{
    public int CallCount { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/payments", request.RequestUri!.AbsolutePath);

        return Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = JsonContent.Create(new
            {
                authorized,
                authorization_code = authorized ? "test-authorization-code" : ""
            })
        });
    }
}
