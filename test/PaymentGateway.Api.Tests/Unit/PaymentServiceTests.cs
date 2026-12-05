using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests.Unit;

public class PaymentServiceTests
{
    [Theory]
    [InlineData(true, PaymentStatus.Authorized)]
    [InlineData(false, PaymentStatus.Declined)]
    public async Task StoresThePaymentWithTheBankDecision(bool authorized, PaymentStatus expected)
    {
        using var source = new CancellationTokenSource();
        var request = TestPayments.Create();
        var bank = new StubBankClient((payment, token) =>
        {
            Assert.Same(request, payment);
            Assert.Equal(source.Token, token);
            return Task.FromResult(authorized);
        });
        var service = new PaymentService(bank, new PaymentsRepository(), NullLogger<PaymentService>.Instance);

        var result = await service.ProcessAsync(request, source.Token);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(expected, result.Status);
        Assert.Equal("0123", result.CardNumberLastFour);
        Assert.Same(result, service.Get(result.Id));
    }

    [Fact]
    public async Task LogsTheBankExceptionWithoutSavingThePayment()
    {
        var failure = new BankAuthorizationException(new TimeoutException());
        var bank = new StubBankClient((_, _) => throw failure);
        var logger = new FakeLogger<PaymentService>();
        var repository = new RecordingRepository();
        var service = new PaymentService(bank, repository, logger);

        await Assert.ThrowsAsync<BankAuthorizationException>(() =>
            service.ProcessAsync(TestPayments.Create(), CancellationToken.None));

        var log = Assert.Single(logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Warning, log.Level);
        Assert.Same(failure, log.Exception);
        Assert.Equal(0, repository.AddCount);
    }

    // review: not sure, feels like skirting the line between integration and unit test.
    private sealed class RecordingRepository : IPaymentsRepository
    {
        public int AddCount { get; private set; }
        public void Add(PaymentResponse payment) => AddCount++;
        public PaymentResponse? Get(Guid id) => throw new NotSupportedException();
    }

    private sealed class StubBankClient(Func<ValidatedPayment, CancellationToken, Task<bool>> authorize) : IBankClient
    {
        public Task<bool> AuthorizeAsync(ValidatedPayment payment, CancellationToken cancellationToken)
            => authorize(payment, cancellationToken);
    }
}
