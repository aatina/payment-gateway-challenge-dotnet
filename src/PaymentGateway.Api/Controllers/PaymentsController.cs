using Microsoft.AspNetCore.Mvc;

using System.Diagnostics;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController(
    IPaymentService paymentService,
    IPaymentRequestValidator paymentRequestValidator,
    ILogger<PaymentsController> logger) : Controller
{
    private string TraceId => Activity.Current?.Id ?? HttpContext.TraceIdentifier;

    [HttpPost]
    public async Task<ActionResult<PostPaymentResponse>> PostPayment(
        [FromBody] PostPaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = paymentRequestValidator.Parse(request, out var errors);
        if (payment is null)
        {
            logger.LogInformation(
                "Payment rejected by validation. TraceId={TraceId} ErrorCount={ErrorCount}", TraceId, errors.Count);

            foreach (var (field, message) in errors)
                ModelState.AddModelError(field, message);

            return ValidationProblem(ModelState);
        }

        try
        {
            return Ok(await paymentService.ProcessAsync(payment, cancellationToken));
        }
        catch (BankAuthorizationException exception)
        {
            return exception.Reason switch
            {
                BankFailure.Unavailable => Problem(statusCode: 503, title: "Bank authorization failed."),
                BankFailure.Timeout => Problem(statusCode: 503, title: "Bank authorization timed out."),
                BankFailure.InvalidResponse => Problem(statusCode: 502, title: "Invalid bank response."),
                BankFailure.UnsuccessfulResponse => Problem(statusCode: 502, title: "Bank authorization failed."),
                _ => throw new ArgumentOutOfRangeException(nameof(exception.Reason))
            };
        }
    }

    [HttpGet("{id:guid}")]
    public ActionResult<PostPaymentResponse> GetPayment(Guid id)
    {
        var payment = paymentService.Get(id);

        if (payment is null)
        {
            logger.LogDebug("Payment not found. TraceId={TraceId} PaymentId={PaymentId}", TraceId, id);
            return NotFound();
        }

        return Ok(payment);
    }
}
