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