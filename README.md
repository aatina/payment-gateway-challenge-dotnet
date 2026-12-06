# Payment Gateway

An ASP.NET Core (.NET 8) API that lets merchants process card payments through an acquiring bank and retrieve them later. The bank is simulated with Mountebank. Built for the [Checkout.com payment gateway challenge](https://github.com/cko-recruitment/).

See [design_decisions.md](design_decisions.md) for decisions and assumptions.

## Running

Start the gateway and the bank simulator together:

```powershell
docker compose up --build
```

| Service | URL |
|---|---|
| Payment gateway | `http://localhost:5000` |
| Bank simulator | `http://localhost:8080` |

Process a payment (a card number ending in an odd digit is authorized, an even digit is declined, `0` makes the bank unavailable):

```powershell
curl.exe -X POST http://localhost:5000/api/payments -H "Content-Type: application/json" `
  -d '{\"cardNumber\":\"2222405343248877\",\"expiryMonth\":4,\"expiryYear\":2030,\"currency\":\"GBP\",\"amount\":100,\"cvv\":\"123\"}'
```

Retrieve it with the `id` from the response:

```powershell
curl.exe http://localhost:5000/api/payments/<id>
```

Stop everything with `docker compose down`.

### Running the API locally

To run the API from your IDE or with `dotnet run` (Swagger UI is available in this mode), start only the simulator:

```powershell
docker compose up -d bank_simulator
dotnet run --project src/PaymentGateway.Api
```

### Tests

```powershell
dotnet test
```

The E2E tests start the bank simulator in a container with Testcontainers, so Docker must be running. To run everything except them:

```powershell
dotnet test --filter "Category!=E2E"
```

## API

| Endpoint | Description |
|---|---|
| `POST /api/payments` | Validates the payment, sends it to the bank, and returns the result |
| `GET /api/payments/{id}` | Returns a previously processed payment |

| Status | When |
|---|---|
| 200 | Authorized or Declined (POST); payment found (GET) |
| 400 | Rejected: invalid request |
| 404 | Payment not found |
| 502 | The bank failed or couldn't be reached |

## Components

In the order a request passes through them:

| Component | Role |
|---|---|
| `PaymentsController` | HTTP layer: validates the request, calls the service, returns the response |
| `PaymentRequestValidator` | Checks the request and turns it into a `ValidatedPayment` |
| `PaymentService` | Calls the bank, saves the payment, logs the outcome |
| `BankClient` | Calls the simulator; wraps failures in `BankAuthorizationException` |
| `PaymentsRepository` | In-memory storage (a singleton) |
| `bank_simulator` (Docker) | Mountebank stand-in for the acquiring bank |
