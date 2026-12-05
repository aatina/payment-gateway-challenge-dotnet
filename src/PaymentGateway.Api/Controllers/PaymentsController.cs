using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : Controller
{
    private readonly PaymentsRepository _paymentsRepository;

    private readonly PaymentRequestValidator _paymentRequestValidator;

    public PaymentsController(
        PaymentsRepository paymentsRepository,
        PaymentRequestValidator paymentRequestValidator)
    {
        _paymentsRepository = paymentsRepository;
        _paymentRequestValidator = paymentRequestValidator;
    }

    [HttpPost]
    public IActionResult PostPayment([FromBody] PostPaymentRequest request)
    {
        var errors = _paymentRequestValidator.Validate(request);
        if (errors.Count > 0)
        {
            foreach (var (field, message) in errors)
                ModelState.AddModelError(field, message);

            return ValidationProblem(ModelState);
        }

        return Ok(new object());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PostPaymentResponse?>> GetPaymentAsync(Guid id)
    {
        var payment = _paymentsRepository.Get(id);

        return new OkObjectResult(payment);
    }
}
