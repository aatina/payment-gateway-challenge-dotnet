# Payment Gateway

An ASP.NET Core (.NET 8) API that lets merchants process card payments through an acquiring bank and retrieve them later. The bank is simulated with Mountebank. Built for the [Checkout.com payment gateway challenge](https://github.com/cko-recruitment/).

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

## Bank authorization failures

If the gateway cannot obtain a valid authorization decision from the bank, `POST /api/payments` returns `502 Bad Gateway` with the title “The payment could not be processed by the bank.” The gateway logs the duration of the bank call and the original exception inside `BankAuthorizationException`.

JSON console logs include the framework's request scope. To find logs for a merchant's problem response, search the scope's `TraceId` for the 32-character trace ID in the response's `traceId` (`00-<trace ID>-<span ID>-<flags>`).

A bank decline is a valid authorization decision. The gateway stores the payment and returns `200 OK` with payment status `Declined`.

## Bank simulator test

The default test run skips the end-to-end test. To run it from PowerShell, start the repository's Mountebank simulator on port 8080 and enable the test for this shell.

```powershell
docker compose up -d bank_simulator
$env:RUN_MOUNTEBANK_E2E = '1'
dotnet test PaymentGateway.sln --filter "Category=E2E"
```

After the run, use `Remove-Item Env:RUN_MOUNTEBANK_E2E` to clear the opt-in and `docker compose stop bank_simulator` to stop the simulator.
