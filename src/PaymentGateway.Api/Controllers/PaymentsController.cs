using Microsoft.AspNetCore.Mvc;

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
    IBankClient bankClient) : Controller
{
    [HttpPost]
    public async Task<ActionResult<PostPaymentResponse>> PostPayment(
        [FromBody] PostPaymentRequest request, CancellationToken cancellationToken)
    {
        var errors = paymentRequestValidator.Validate(request);
        if (errors.Count > 0)
        {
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
        try
        {
            authorized = await bankClient.AuthorizeAsync(
                cardNumber, expiryMonth, expiryYear, currency, amount, request.Cvv!, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            var status = exception.StatusCode is null or HttpStatusCode.ServiceUnavailable
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status502BadGateway;
            return Problem(statusCode: status, title: "Bank authorization failed.");
        }
        catch (JsonException)
        {
            return Problem(statusCode: StatusCodes.Status502BadGateway, title: "Invalid bank response.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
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
        return Ok(payment);
    }

    [HttpGet("{id:guid}")]
    public ActionResult<PostPaymentResponse> GetPayment(Guid id)
    {
        var payment = paymentsRepository.Get(id);

        return payment is null ? NotFound() : Ok(payment);
    }
}
