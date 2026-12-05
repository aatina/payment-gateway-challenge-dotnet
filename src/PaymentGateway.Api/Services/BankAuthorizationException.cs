namespace PaymentGateway.Api.Services;

public enum BankFailure
{
    Unavailable,
    UnsuccessfulResponse,
    InvalidResponse,
    Timeout
}

// review: is this needed or overengineering?
public sealed class BankAuthorizationException(BankFailure reason, Exception innerException)
    : Exception($"Bank authorization failed ({reason}).", innerException)
{
    public BankFailure Reason { get; } = reason;
}
