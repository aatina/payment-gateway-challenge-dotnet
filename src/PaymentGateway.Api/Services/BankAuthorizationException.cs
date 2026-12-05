namespace PaymentGateway.Api.Services;

public sealed class BankAuthorizationException(Exception innerException)
    : Exception("Bank authorization failed.", innerException);
