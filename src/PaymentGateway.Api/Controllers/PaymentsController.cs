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
    // review: i dont like there being two values for this
    private string TraceId => Activity.Current?.Id ?? HttpContext.TraceIdentifier;

    [HttpPost]
    public async Task<ActionResult<PaymentResponse>> PostPayment(
        [FromBody] PostPaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = paymentRequestValidator.Parse(request, out var errors);
        if (payment is null)
        {
            // Rejected
            logger.LogInformation(
                "Payment rejected by validation. TraceId={TraceId} ErrorCount={ErrorCount}", TraceId, errors.Count);

            foreach (var (field, message) in errors)
                ModelState.AddModelError(field, message);

            return ValidationProblem(
                title: "Payment rejected.",
                detail: "The request contained invalid payment details, so no payment was created.",
                modelStateDictionary: ModelState);
        }

        try
        {
            return Ok(await paymentService.ProcessAsync(payment, cancellationToken));
        }
        catch (BankAuthorizationException)
        {
            return Problem(statusCode: StatusCodes.Status502BadGateway,
                title: "The payment could not be processed by the bank.");
        }
    }

    [HttpGet("{id:guid}")]
    public ActionResult<PaymentResponse> GetPayment(Guid id)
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
