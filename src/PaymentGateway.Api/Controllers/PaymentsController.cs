using Microsoft.AspNetCore.Mvc;

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController(
    PaymentsRepository paymentsRepository,
    PaymentRequestValidator paymentRequestValidator,
    IBankClient bankClient,
    ILogger<PaymentsController> logger) : Controller
{
    private string TraceId => Activity.Current?.Id ?? HttpContext.TraceIdentifier;

    [HttpPost]
    public async Task<ActionResult<PostPaymentResponse>> PostPayment(
        [FromBody] PostPaymentRequest request, CancellationToken cancellationToken)
    {
        var errors = paymentRequestValidator.Validate(request);
        if (errors.Count > 0)
        {
            logger.LogInformation(
                "Payment rejected by validation. TraceId={TraceId} ErrorCount={ErrorCount}", TraceId, errors.Count);

            foreach (var (field, message) in errors)
                ModelState.AddModelError(field, message);

            return ValidationProblem(ModelState);
        }

        var cardNumber = request.CardNumber!;
        var expiryMonth = request.ExpiryMonth!.Value;
        var expiryYear = request.ExpiryYear!.Value;
        var currency = request.Currency!;
        var amount = request.Amount!.Value;

        bool authorized;
        var bankCallStart = Stopwatch.GetTimestamp();
        double bankDurationMs;
        try
        {
            authorized = await bankClient.AuthorizeAsync(
                cardNumber, expiryMonth, expiryYear, currency, amount, request.Cvv!, cancellationToken);
            bankDurationMs = Stopwatch.GetElapsedTime(bankCallStart).TotalMilliseconds;
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(
                "Bank authorization request failed. TraceId={TraceId} UpstreamStatus={UpstreamStatus} BankDurationMs={BankDurationMs}",
                TraceId, (int?)exception.StatusCode, Stopwatch.GetElapsedTime(bankCallStart).TotalMilliseconds);
            var status = exception.StatusCode is null or HttpStatusCode.ServiceUnavailable
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status502BadGateway;
            return Problem(statusCode: status, title: "Bank authorization failed.");
        }
        catch (JsonException)
        {
            logger.LogWarning(
                "Bank returned an invalid authorization response. TraceId={TraceId} BankDurationMs={BankDurationMs}",
                TraceId, Stopwatch.GetElapsedTime(bankCallStart).TotalMilliseconds);
            return Problem(statusCode: StatusCodes.Status502BadGateway, title: "Invalid bank response.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Bank authorization timed out. TraceId={TraceId} BankDurationMs={BankDurationMs}",
                TraceId, Stopwatch.GetElapsedTime(bankCallStart).TotalMilliseconds);
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Bank authorization timed out.");
        }

        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            Status = authorized ? PaymentStatus.Authorized : PaymentStatus.Declined,
            CardNumberLastFour = cardNumber[^4..],
            ExpiryMonth = expiryMonth,
            ExpiryYear = expiryYear,
            Currency = currency,
            Amount = amount
        };

        paymentsRepository.Add(payment);
        logger.LogInformation(
            "Payment processed. TraceId={TraceId} PaymentId={PaymentId} Outcome={Outcome} BankDurationMs={BankDurationMs}",
            TraceId, payment.Id, payment.Status, bankDurationMs);
        return Ok(payment);
    }

    [HttpGet("{id:guid}")]
    public ActionResult<PostPaymentResponse> GetPayment(Guid id)
    {
        var payment = paymentsRepository.Get(id);

        if (payment is null)
        {
            logger.LogDebug("Payment not found. TraceId={TraceId} PaymentId={PaymentId}", TraceId, id);
            return NotFound();
        }

        return Ok(payment);
    }
}
