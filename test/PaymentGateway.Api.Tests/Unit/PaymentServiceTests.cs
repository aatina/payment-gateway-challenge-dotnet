using Microsoft.Extensions.Logging.Abstractions;
using PaymentGateway.Api.Models;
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

    private sealed class StubBankClient(Func<ValidatedPayment, CancellationToken, Task<bool>> authorize) : IBankClient
    {
        public Task<bool> AuthorizeAsync(ValidatedPayment payment, CancellationToken cancellationToken)
            => authorize(payment, cancellationToken);
    }
}
