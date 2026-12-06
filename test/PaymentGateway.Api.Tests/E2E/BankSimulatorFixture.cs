using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

using Microsoft.AspNetCore.Mvc.Testing;

using PaymentGateway.Api.Controllers;

namespace PaymentGateway.Api.Tests.E2E;

/// <summary>
/// Starts the bank simulator in Docker and hosts the payment gateway, pointed at the simulator.
/// </summary>
public sealed class BankSimulatorFixture : IAsyncLifetime
{
    private const int ImposterPort = 8080;
    private const int AdminPort = 2525;

    private readonly IContainer _bankSimulator = new ContainerBuilder()
        .WithImage("bbyars/mountebank:2.8.1")
        .WithPortBinding(ImposterPort, assignRandomHostPort: true)
        .WithPortBinding(AdminPort, assignRandomHostPort: true)
        .WithResourceMapping(
            new FileInfo(Path.Combine(AppContext.BaseDirectory, "imposters", "bank_simulator.ejs")),
            "/imposters/")
        .WithCommand("--configfile", "/imposters/bank_simulator.ejs", "--allowInjection")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request
            .ForPort(AdminPort)
            .ForPath($"/imposters/{ImposterPort}")))
        .Build();

    private WebApplicationFactory<PaymentsController>? _gateway;

    public HttpClient CreateGatewayClient() =>
        (_gateway ?? throw new InvalidOperationException("Fixture not initialised.")).CreateClient();

    public async Task InitializeAsync()
    {
        await _bankSimulator.StartAsync();

        var bankUrl = $"http://{_bankSimulator.Hostname}:{_bankSimulator.GetMappedPublicPort(ImposterPort)}";
        _gateway = new WebApplicationFactory<PaymentsController>()
            .WithWebHostBuilder(builder => builder.UseSetting("BankClient:BaseUrl", bankUrl));
    }

    public async Task DisposeAsync()
    {
        _gateway?.Dispose();
        await _bankSimulator.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class BankSimulatorCollection : ICollectionFixture<BankSimulatorFixture>
{
    public const string Name = "Bank simulator";
}
